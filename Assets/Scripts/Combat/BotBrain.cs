using ProjectFantasy.Characters;
using UnityEngine;
using UnityEngine.AI;

namespace ProjectFantasy.Combat
{
    // Bot behaviour on top of the same movement and weapons the player uses: it "presses" the
    // scripted inputs of PlayerCharacter and PlayerCombat. Paths come from the baked NavMesh.
    //   Fight  - a visible enemy: pick a weapon for the distance, keep range or close in, strafe, shoot.
    //   Loot   - unarmed, out of ammo or hurt: walk to useful loot and take it.
    //   Hunt   - lost sight of an enemy: check where it was last seen.
    //   Wander - otherwise roam to random reachable points.
    [RequireComponent(typeof(PlayerCharacter), typeof(PlayerCombat), typeof(Combatant))]
    public class BotBrain : MonoBehaviour
    {
        public enum State { Wander, Loot, Fight, Hunt, Rotate }

        [Header("Senses")]
        public float sightRange = 24f;
        public float reactionTime = 0.35f;
        public float memoryTime = 3f;

        [Header("Fighting")]
        public float preferredRange = 10f;
        [Tooltip("Aim error in metres at 15 m, scales with distance.")]
        public float aimError = 0.7f;

        [Header("Looting and roaming")]
        public float lootSearchRadius = 220f; // whole map: late in a match loot is scarce
        public float wanderRadius = 35f;

        public State Current { get; private set; } = State.Wander;
        public Combatant Target { get; private set; }

        PlayerCharacter body;
        PlayerCombat combat;
        Combatant self;
        Health health;
        NavMeshPath path;
        int corner;
        Vector3 destination;
        bool hasDestination;
        float nextThink, nextRepath, targetSince, lastSeenTime = -100f;
        Vector3 lastSeenPos;
        Pickup lootTarget;
        float strafeSide = 1f, strafeFlipAt;
        Vector3 stuckCheckPos;
        float stuckCheckTime;
        bool jumpThisFrame, wasJumping;
        float noise;

        static readonly RaycastHit[] Hits = new RaycastHit[8];

        void Awake()
        {
            body = GetComponent<PlayerCharacter>();
            combat = GetComponent<PlayerCombat>();
            self = GetComponent<Combatant>();
            health = GetComponent<Health>();
            path = new NavMeshPath();
            noise = Random.value * 100f;
            nextThink = Time.time + Random.value * 0.3f;
            // Take over the inputs before the first frame so devices never drive a bot.
            body.SetScriptedInput(Vector2.zero);
            combat.SetScriptedInput(transform.position + Vector3.back, false);
        }

        void OnDisable()
        {
            if (body != null) body.ClearScriptedInput();
        }

        void Update()
        {
            if (!self.IsAlive) return;
            if (Time.time >= nextThink)
            {
                nextThink = Time.time + 0.25f;
                Think();
            }
            Vector2 move = Steer();
            Act(move);
        }

        // ---------- Decisions ----------

        void Think()
        {
            var seen = FindVisibleEnemy();
            if (seen != null)
            {
                if (seen != Target) targetSince = Time.time;
                Target = seen;
                lastSeenTime = Time.time;
                lastSeenPos = seen.transform.position;
            }
            else if (Target != null && (!Target.IsAlive || Time.time - lastSeenTime > memoryTime))
            {
                Target = null;
            }

            bool armed = BestSlotFor(sightRange) >= 0;

            // The fog comes first: outside the zone, or outside the next circle when it is about to
            // close, walk in (and keep shooting at whoever is in sight on the way).
            if (MustRotate())
            {
                Current = State.Rotate;
                if (seen != null && armed) ChooseWeapon(Vector3.Distance(transform.position, seen.transform.position));
                SetDestination(ZoneController.Instance.SafePointFor(transform.position));
                return;
            }

            if (Target != null && seen != null && armed)
            {
                Current = State.Fight;
                ChooseWeapon(Vector3.Distance(transform.position, Target.transform.position));
                SetDestination(FightPosition());
                return;
            }

            lootTarget = NeedsLoot() ? FindLoot() : null;
            if (lootTarget != null)
            {
                Current = State.Loot;
                SetDestination(lootTarget.transform.position);
                return;
            }

            if (Target != null && armed)
            {
                Current = State.Hunt;
                SetDestination(lastSeenPos);
                return;
            }

            Current = State.Wander;
            if (!hasDestination || Arrived(2f)) SetDestination(RandomPoint());
        }

        bool MustRotate()
        {
            var zone = ZoneController.Instance;
            if (zone == null) return false;
            Vector3 pos = transform.position;
            if (!zone.IsInside(pos)) return true;
            if (zone.IsInsideNext(pos)) return false;
            // Outside the next circle: leave early enough to make it at sprint speed.
            float dist = Vector2.Distance(new Vector2(pos.x, pos.z), zone.NextCenter) - zone.NextRadius;
            float travel = dist / Mathf.Max(1f, body.sprintSpeed) + 8f;
            float timeLeft = zone.State == ZoneController.PhaseState.Shrinking ? 0f : zone.TimeLeft / Mathf.Max(0.01f, zone.timeScale);
            return timeLeft <= travel;
        }

        Combatant FindVisibleEnemy()
        {
            Combatant best = null;
            float bestDist = sightRange;
            Vector3 eye = transform.position + Vector3.up * 1.4f;
            foreach (var c in Combatant.All)
            {
                if (c == self || !c.IsAlive) continue;
                Vector3 to = c.transform.position + Vector3.up * 1.0f - eye;
                float d = to.magnitude;
                if (d > bestDist) continue;
                if (!LineOfSight(eye, to, d, c)) continue;
                best = c;
                bestDist = d;
            }
            return best;
        }

        bool LineOfSight(Vector3 eye, Vector3 to, float dist, Combatant target)
        {
            int n = Physics.RaycastNonAlloc(eye, to / dist, Hits, dist, ~0, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            Transform nearestRoot = null;
            for (int i = 0; i < n; i++)
            {
                var root = Hits[i].collider.transform.root;
                if (root == transform.root) continue;
                if (Hits[i].distance < nearest) { nearest = Hits[i].distance; nearestRoot = root; }
            }
            return nearestRoot == null || nearestRoot == target.transform.root;
        }

        // ---------- Weapons ----------

        // Best slot for a distance: melee up close, otherwise the strongest ranged weapon with ammo.
        int BestSlotFor(float distance)
        {
            int melee = -1, ranged = -1;
            float rangedScore = -1f;
            for (int i = 0; i < PlayerCombat.SlotCount; i++)
            {
                var w = combat.slots[i];
                if (w == null) continue;
                if (w.kind == WeaponKind.Melee) { melee = i; continue; }
                if (!combat.HasAnyAmmo(i) || distance > w.range) continue;
                float score = w.damage / Mathf.Max(0.2f, w.cooldown + w.reloadTime);
                if (score > rangedScore) { rangedScore = score; ranged = i; }
            }
            if (melee >= 0 && (distance < 3f || ranged < 0)) return melee;
            return ranged >= 0 ? ranged : melee;
        }

        void ChooseWeapon(float distance)
        {
            int slot = BestSlotFor(distance);
            if (slot >= 0 && slot != combat.selected) combat.Select(slot);
        }

        Vector3 FightPosition()
        {
            var w = combat.Current;
            Vector3 me = transform.position, them = Target.transform.position;
            Vector3 away = me - them;
            away.y = 0f;
            float d = away.magnitude;
            Vector3 dir = d > 0.01f ? away / d : Vector3.forward;

            if (w == null || w.kind == WeaponKind.Melee) return them + dir * 1.2f;
            if (Time.time > strafeFlipAt)
            {
                strafeSide = Random.value < 0.5f ? -1f : 1f;
                strafeFlipAt = Time.time + Random.Range(1.2f, 2.5f);
            }
            Vector3 side = Vector3.Cross(Vector3.up, dir) * strafeSide;
            float want = Mathf.Min(preferredRange, w.range * 0.7f);
            if (d > want + 3f) return them + dir * want;
            if (d < want - 3f) return me + dir * 4f + side * 2f;
            return me + side * 3f;
        }

        // ---------- Loot ----------

        bool NeedsLoot()
        {
            if (combat.slots[0] == null && combat.slots[1] == null && combat.slots[2] == null) return true;
            if (System.Array.IndexOf(combat.slots, null) >= 0) return true;
            if (health.Current < health.maxHealth * 0.5f) return true;
            for (int i = 0; i < PlayerCombat.SlotCount; i++)
                if (combat.slots[i] != null && combat.slots[i].kind != WeaponKind.Melee && !combat.HasAnyAmmo(i)) return true;
            return false;
        }

        Pickup FindLoot()
        {
            Pickup best = null;
            float bestScore = float.MaxValue;
            bool freeSlot = System.Array.IndexOf(combat.slots, null) >= 0;
            var zone = ZoneController.Instance;
            foreach (var p in Pickup.All)
            {
                if (p == null) continue;
                if (zone != null && !zone.IsInside(p.transform.position)) continue; // not worth the fog
                float d = Vector3.Distance(transform.position, p.transform.position);
                if (d > lootSearchRadius) continue;
                float value = Value(p, freeSlot);
                if (value <= 0f) continue;
                float score = d / value;
                if (score < bestScore) { bestScore = score; best = p; }
            }
            return best;
        }

        float Value(Pickup p, bool freeSlot)
        {
            switch (p.kind)
            {
                case PickupKind.Weapon:
                    if (!freeSlot || p.weapon == null) return 0f;
                    foreach (var w in combat.slots) if (w == p.weapon) return 0f;
                    return combat.slots[0] == null && combat.slots[1] == null && combat.slots[2] == null ? 4f : 2f;
                case PickupKind.Arrows: return HasWeapon(AmmoType.Arrows) && combat.arrows < 10 ? 1.5f : 0f;
                case PickupKind.Bullets: return HasWeapon(AmmoType.Bullets) && combat.bullets < 3 ? 1.5f : 0f;
                case PickupKind.Armor: return health.Armor < health.maxArmor - 25f ? 1f : 0f;
                default: return health.Current < health.maxHealth * 0.5f ? 3f : 0f;
            }
        }

        bool HasWeapon(AmmoType ammo)
        {
            foreach (var w in combat.slots) if (w != null && w.ammo == ammo) return true;
            return false;
        }

        // ---------- Movement ----------

        void SetDestination(Vector3 target)
        {
            if (hasDestination && (target - destination).sqrMagnitude < 1f && Time.time < nextRepath) return;
            if (!NavMesh.SamplePosition(target, out var hit, 3f, NavMesh.AllAreas)) return;
            if (!NavMesh.SamplePosition(transform.position, out var from, 2f, NavMesh.AllAreas)) return;
            if (!NavMesh.CalculatePath(from.position, hit.position, NavMesh.AllAreas, path) || path.corners.Length == 0) return;
            destination = hit.position;
            hasDestination = true;
            corner = 0;
            nextRepath = Time.time + 0.6f;
        }

        bool Arrived(float radius)
        {
            Vector3 d = destination - transform.position;
            d.y = 0f;
            return d.magnitude < radius;
        }

        Vector3 RandomPoint()
        {
            var zone = ZoneController.Instance;
            for (int i = 0; i < 8; i++)
            {
                var c = Random.insideUnitCircle * wanderRadius;
                var p = transform.position + new Vector3(c.x, 0f, c.y);
                if (zone != null && !zone.IsInsideNext(p)) continue; // roam toward where the fight will be
                if (NavMesh.SamplePosition(p, out var hit, 4f, NavMesh.AllAreas)) return hit.position;
            }
            return zone != null ? zone.SafePointFor(transform.position) : transform.position;
        }

        Vector2 Steer()
        {
            jumpThisFrame = false;
            if (!hasDestination || path.corners.Length == 0) return Vector2.zero;

            // Advance past corners we already reached.
            while (corner < path.corners.Length)
            {
                Vector3 d = path.corners[corner] - transform.position;
                float dy = Mathf.Abs(d.y);
                d.y = 0f;
                if (d.magnitude > 0.6f || dy > 1.2f) break;
                corner++;
            }
            if (corner >= path.corners.Length || Arrived(Current == State.Loot ? 0.4f : 1f))
            {
                if (Current != State.Fight) hasDestination = false;
                return Vector2.zero;
            }

            Vector3 to = path.corners[corner] - transform.position;
            to.y = 0f;
            Vector2 move = new Vector2(to.x, to.z).normalized;

            // Stuck: barely moved for a second while trying to → jump and repath.
            if (Time.time - stuckCheckTime > 1f)
            {
                if ((transform.position - stuckCheckPos).sqrMagnitude < 0.09f)
                {
                    jumpThisFrame = true;
                    nextRepath = 0f;
                    SetDestination(destination);
                }
                stuckCheckPos = transform.position;
                stuckCheckTime = Time.time;
            }
            return move;
        }

        // ---------- Acting ----------

        void Act(Vector2 move)
        {
            bool sprint = (Current == State.Loot || Current == State.Hunt || Current == State.Rotate) && move.sqrMagnitude > 0.1f;
            bool jump = jumpThisFrame && !wasJumping;
            wasJumping = jumpThisFrame;
            body.SetScriptedInput(move, sprint, jump);

            Vector3 aim = transform.position + Vector3.up + new Vector3(move.x, 0f, move.y) * 5f;
            bool fire = false;
            bool shootOnTheWay = Current == State.Rotate && Target != null && Time.time - lastSeenTime < 0.5f;
            if ((Current == State.Fight || shootOnTheWay) && Target != null)
            {
                Vector3 targetPos = Target.transform.position + Vector3.up * 1.0f;
                float dist = Vector3.Distance(transform.position, targetPos);
                float err = aimError * dist / 15f;
                float t = Time.time * 0.8f + noise;
                aim = targetPos + new Vector3(Mathf.PerlinNoise(t, 0f) - 0.5f, 0f, Mathf.PerlinNoise(0f, t) - 0.5f) * 2f * err;

                var w = combat.Current;
                if (w != null && Time.time - targetSince >= reactionTime && combat.HasAmmoFor(combat.selected))
                    fire = w.kind == WeaponKind.Melee ? dist <= w.range + 0.6f : dist <= w.range;
            }
            else if (combat.Current != null && combat.Current.magazineSize > 0 && !combat.HasAmmoFor(combat.selected))
            {
                combat.TryReload();
            }
            combat.SetScriptedInput(aim, fire);

            if (Current == State.Loot && lootTarget != null && lootTarget.IsWeapon &&
                (lootTarget.transform.position - transform.position).sqrMagnitude < 3f &&
                combat.NearestWeaponPickup == lootTarget)
            {
                combat.TakeNearestWeapon();
                lootTarget = null;
                hasDestination = false;
            }
        }
    }
}

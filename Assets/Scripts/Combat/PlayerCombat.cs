using System;
using System.Collections.Generic;
using ProjectFantasy.Characters;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectFantasy.Combat
{
    // The local player's weapons: 3 slots, mouse/right-stick aiming, ammo and mana, reloading,
    // picking up loot. Input: LMB / RT attack, 1-3 / mouse wheel / Q / Y switch, R / X reload, E / B take.
    [RequireComponent(typeof(PlayerCharacter), typeof(Health))]
    public class PlayerCombat : MonoBehaviour
    {
        public const int SlotCount = 3;

        [Header("Slots")]
        public WeaponData[] slots = new WeaponData[SlotCount];
        public int selected;

        [Header("Ammo")]
        public int arrows;
        public int maxArrows = 60;
        public int bullets;
        public int maxBullets = 30;
        public float mana = 100f;
        public float maxMana = 100f;
        public float manaRegenPerSecond = 14f;
        public float manaRegenDelay = 1f;

        [Header("Loot")]
        public float interactRadius = 2.2f;
        public float autoCollectRadius = 1.3f;
        public float aimHeight = 1.0f;

        public event Action<WeaponData> Fired;
        public event Action Changed;

        public WeaponData Current => slots[selected];
        public Vector3 AimPoint { get; private set; }
        public Vector3 AimDirection { get; private set; } = Vector3.back;
        public bool IsReloading => Time.time < reloadEnd;
        public float ReloadProgress => IsReloading ? 1f - (reloadEnd - Time.time) / Mathf.Max(0.01f, reloadDuration) : 1f;
        public Pickup NearestWeaponPickup { get; private set; }
        public int ShotsFired { get; private set; }

        readonly int[] loaded = new int[SlotCount];
        PlayerCharacter character;
        Health health;
        float nextAttackTime, reloadEnd = -1f, reloadDuration, lastManaUse = -10f;
        int reloadSlot = -1;

        // Scripted input for automated tests.
        bool scripted, scriptedFire;
        Vector3 scriptedAim;

        static readonly RaycastHit[] Hits = new RaycastHit[16];
        static readonly Collider[] Overlaps = new Collider[32];

        void Awake()
        {
            character = GetComponent<PlayerCharacter>();
            health = GetComponent<Health>();
            for (int i = 0; i < SlotCount; i++) loaded[i] = slots[i] != null ? slots[i].magazineSize : 0;
        }

        void Update()
        {
            UpdateAim();
            ReadSwitchInput();
            UpdateReload();
            RegenMana();
            CollectNearby();

            bool firePressed, fireHeld, reloadPressed, takePressed;
            ReadActionInput(out firePressed, out fireHeld, out reloadPressed, out takePressed);
            if (takePressed) TakeNearestWeapon();
            if (reloadPressed) TryReload();

            var w = Current;
            if (w != null && (firePressed || (fireHeld && w.automatic))) TryAttack(w);
        }

        // ---------- Aim ----------

        void UpdateAim()
        {
            Vector3 origin = transform.position + Vector3.up * aimHeight;
            Vector3 dir = AimDirection;
            Vector3 point = AimPoint;

            if (scripted)
            {
                point = scriptedAim;
                dir = point - origin;
            }
            else
            {
                var pad = Gamepad.current;
                Vector2 stick = pad != null ? pad.rightStick.ReadValue() : Vector2.zero;
                if (stick.sqrMagnitude > 0.09f)
                {
                    dir = new Vector3(stick.x, 0f, stick.y);
                    point = origin + dir.normalized * 8f;
                }
                else if (Mouse.current != null && Camera.main != null)
                {
                    var ray = Camera.main.ScreenPointToRay(Mouse.current.position.ReadValue());
                    var plane = new Plane(Vector3.up, origin);
                    if (plane.Raycast(ray, out float enter))
                    {
                        point = ray.GetPoint(enter);
                        dir = point - origin;
                    }
                }
            }

            dir.y = 0f;
            if (dir.sqrMagnitude > 0.0001f) AimDirection = dir.normalized;
            AimPoint = point;
            character.SetAimFacing(new Vector2(AimDirection.x, AimDirection.z));
        }

        // ---------- Input ----------

        void ReadSwitchInput()
        {
            if (scripted) return;
            var k = Keyboard.current;
            if (k != null)
            {
                if (k.digit1Key.wasPressedThisFrame) Select(0);
                if (k.digit2Key.wasPressedThisFrame) Select(1);
                if (k.digit3Key.wasPressedThisFrame) Select(2);
                if (k.qKey.wasPressedThisFrame) Cycle(1);
            }
            var m = Mouse.current;
            if (m != null)
            {
                float scroll = m.scroll.ReadValue().y;
                if (scroll > 0.1f) Cycle(-1);
                else if (scroll < -0.1f) Cycle(1);
            }
            var pad = Gamepad.current;
            if (pad != null && pad.buttonNorth.wasPressedThisFrame) Cycle(1);
        }

        void ReadActionInput(out bool firePressed, out bool fireHeld, out bool reload, out bool take)
        {
            if (scripted)
            {
                firePressed = fireHeld = scriptedFire;
                reload = take = false;
                return;
            }
            firePressed = fireHeld = reload = take = false;
            var m = Mouse.current;
            if (m != null)
            {
                firePressed |= m.leftButton.wasPressedThisFrame;
                fireHeld |= m.leftButton.isPressed;
            }
            var k = Keyboard.current;
            if (k != null)
            {
                reload |= k.rKey.wasPressedThisFrame;
                take |= k.eKey.wasPressedThisFrame;
            }
            var pad = Gamepad.current;
            if (pad != null)
            {
                firePressed |= pad.rightTrigger.wasPressedThisFrame;
                fireHeld |= pad.rightTrigger.isPressed;
                reload |= pad.buttonWest.wasPressedThisFrame;
                take |= pad.buttonEast.wasPressedThisFrame;
            }
        }

        public void Select(int slot)
        {
            if (slot < 0 || slot >= SlotCount || slot == selected) return;
            CancelReload();
            selected = slot;
            nextAttackTime = Mathf.Max(nextAttackTime, Time.time + 0.15f);
            Changed?.Invoke();
        }

        void Cycle(int step)
        {
            for (int i = 1; i <= SlotCount; i++)
            {
                int s = ((selected + step * i) % SlotCount + SlotCount) % SlotCount;
                if (slots[s] != null) { Select(s); return; }
            }
        }

        // ---------- Ammo ----------

        public int Loaded(int slot) => loaded[slot];

        public int Reserve(WeaponData w)
        {
            if (w == null) return 0;
            switch (w.ammo)
            {
                case AmmoType.Arrows: return arrows;
                case AmmoType.Bullets: return bullets;
                case AmmoType.Mana: return Mathf.FloorToInt(mana);
                default: return 0;
            }
        }

        public bool HasAmmoFor(int slot) => slots[slot] != null && HasAmmo(slots[slot], slot);

        // Anything left to shoot with this weapon, loaded or in reserve.
        public bool HasAnyAmmo(int slot)
        {
            var w = slots[slot];
            if (w == null) return false;
            if (w.ammo == AmmoType.None || w.ammo == AmmoType.Mana) return true;
            return loaded[slot] > 0 || Reserve(w) > 0;
        }

        // Empty hands and pockets (respawn).
        public void ResetLoadout()
        {
            for (int i = 0; i < SlotCount; i++) { slots[i] = null; loaded[i] = 0; }
            selected = 0;
            arrows = bullets = 0;
            mana = maxMana;
            CancelReload();
            Changed?.Invoke();
        }

        // Spills weapons and ammo on the ground (on defeat).
        public void DropAll(Vector3 at)
        {
            for (int i = 0; i < SlotCount; i++)
            {
                if (slots[i] == null) continue;
                var offset = Quaternion.Euler(0f, i * 120f, 0f) * Vector3.forward * 0.9f;
                Pickup.Drop(slots[i], loaded[i], at + offset);
            }
            if (arrows > 0) Pickup.DropItem(PickupKind.Arrows, arrows, at + new Vector3(0.5f, 0f, -0.5f));
            if (bullets > 0) Pickup.DropItem(PickupKind.Bullets, bullets, at + new Vector3(-0.5f, 0f, -0.5f));
            ResetLoadout();
        }

        bool HasAmmo(WeaponData w, int slot)
        {
            if (w.magazineSize > 0) return loaded[slot] >= w.ammoPerShot;
            switch (w.ammo)
            {
                case AmmoType.Arrows: return arrows >= w.ammoPerShot;
                case AmmoType.Bullets: return bullets >= w.ammoPerShot;
                case AmmoType.Mana: return mana >= w.ammoPerShot;
                default: return true;
            }
        }

        void Consume(WeaponData w, int slot)
        {
            if (w.magazineSize > 0) { loaded[slot] -= w.ammoPerShot; return; }
            switch (w.ammo)
            {
                case AmmoType.Arrows: arrows -= w.ammoPerShot; break;
                case AmmoType.Bullets: bullets -= w.ammoPerShot; break;
                case AmmoType.Mana: mana -= w.ammoPerShot; lastManaUse = Time.time; break;
            }
        }

        void RegenMana()
        {
            if (mana < maxMana && Time.time - lastManaUse > manaRegenDelay)
                mana = Mathf.Min(maxMana, mana + manaRegenPerSecond * Time.deltaTime);
        }

        public bool TryReload()
        {
            var w = Current;
            if (w == null || w.magazineSize <= 0 || IsReloading) return false;
            if (loaded[selected] >= w.magazineSize || Reserve(w) <= 0) return false;
            reloadDuration = w.reloadTime;
            reloadEnd = Time.time + w.reloadTime;
            reloadSlot = selected;
            Changed?.Invoke();
            return true;
        }

        void UpdateReload()
        {
            if (reloadSlot < 0 || IsReloading) return;
            var w = slots[reloadSlot];
            if (w != null)
            {
                int need = w.magazineSize - loaded[reloadSlot];
                int take = Mathf.Min(need, Reserve(w));
                loaded[reloadSlot] += take;
                if (w.ammo == AmmoType.Bullets) bullets -= take;
                else if (w.ammo == AmmoType.Arrows) arrows -= take;
            }
            reloadSlot = -1;
            Changed?.Invoke();
        }

        void CancelReload()
        {
            reloadEnd = -1f;
            reloadSlot = -1;
        }

        // ---------- Attacks ----------

        void TryAttack(WeaponData w)
        {
            if (Time.time < nextAttackTime || IsReloading || health.IsDead) return;
            if (!HasAmmo(w, selected))
            {
                if (w.magazineSize > 0) TryReload();
                nextAttackTime = Time.time + 0.25f;
                return;
            }

            Vector3 origin = transform.position + Vector3.up * aimHeight + AimDirection * 0.55f;
            switch (w.kind)
            {
                case WeaponKind.Melee: Melee(w); break;
                case WeaponKind.Projectile: Shoot(w, origin); break;
                case WeaponKind.Hitscan: Hitscan(w, origin); break;
            }

            Consume(w, selected);
            nextAttackTime = Time.time + w.cooldown;
            ShotsFired++;
            CombatFx.Shake(w.cameraShake);
            Fired?.Invoke(w);
            Changed?.Invoke();
            if (w.magazineSize > 0 && loaded[selected] <= 0) TryReload();
        }

        void Melee(WeaponData w)
        {
            Vector3 pivot = transform.position + Vector3.up * aimHeight;
            CombatFx.Swing(pivot, AimDirection, w.range, w.arcDegrees, Palette.Steel);
            int n = Physics.OverlapSphereNonAlloc(pivot + AimDirection * (w.range * 0.5f), w.range * 0.75f, Overlaps, ~0, QueryTriggerInteraction.Ignore);
            var hitSet = new HashSet<Health>();
            for (int i = 0; i < n; i++)
            {
                if (CombatUtil.IsOwner(Overlaps[i], gameObject)) continue;
                var h = Overlaps[i].GetComponentInParent<Health>();
                if (h == null || h.IsDead || !hitSet.Add(h)) continue;
                Vector3 to = h.transform.position - transform.position;
                to.y = 0f;
                if (to.magnitude > w.range + 0.6f) continue;
                if (to.sqrMagnitude > 0.01f && Vector3.Angle(AimDirection, to) > w.arcDegrees * 0.5f) continue;
                h.TakeDamage(new DamageInfo
                {
                    amount = w.damage, source = gameObject, point = Overlaps[i].ClosestPoint(pivot),
                    direction = to.normalized, knockback = w.knockback, weaponName = w.displayName
                });
            }
        }

        void Shoot(WeaponData w, Vector3 origin)
        {
            Vector3 vel = AimDirection * w.projectileSpeed;
            if (w.projectileGravity > 0f)
            {
                // Arc so the arrow comes down on the aim point (within range).
                Vector3 flat = AimPoint - origin;
                flat.y = 0f;
                float d = Mathf.Clamp(flat.magnitude, 2f, w.range);
                float t = d / w.projectileSpeed;
                vel += Vector3.up * (0.5f * w.projectileGravity * t);
            }
            CombatFx.SpawnProjectile(w, gameObject, origin, vel);
        }

        void Hitscan(WeaponData w, Vector3 origin)
        {
            int n = Physics.RaycastNonAlloc(origin, AimDirection, Hits, w.range, ~0, QueryTriggerInteraction.Ignore);
            float best = w.range;
            int bestIndex = -1;
            for (int i = 0; i < n; i++)
            {
                if (CombatUtil.IsOwner(Hits[i].collider, gameObject)) continue;
                if (Hits[i].distance < best) { best = Hits[i].distance; bestIndex = i; }
            }
            Vector3 end = origin + AimDirection * best;
            if (bestIndex >= 0)
            {
                var h = Hits[bestIndex].collider.GetComponentInParent<Health>();
                if (h != null)
                    h.TakeDamage(new DamageInfo
                    {
                        amount = w.damage, source = gameObject, point = Hits[bestIndex].point,
                        direction = AimDirection, knockback = w.knockback, weaponName = w.displayName
                    });
            }
            CombatFx.Tracer(origin, end, Palette.Accent);
        }

        // ---------- Loot ----------

        void CollectNearby()
        {
            NearestWeaponPickup = null;
            float best = interactRadius;
            var all = Pickup.All;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                var p = all[i];
                Vector3 d = p.transform.position - transform.position;
                if (Mathf.Abs(d.y) > 1.6f) continue;
                d.y = 0f;
                float dist = d.magnitude;
                if (p.AutoCollect)
                {
                    if (dist <= autoCollectRadius && TryCollect(p)) Destroy(p.gameObject);
                }
                else if (dist < best)
                {
                    best = dist;
                    NearestWeaponPickup = p;
                }
            }
        }

        bool TryCollect(Pickup p)
        {
            bool used = false;
            switch (p.kind)
            {
                case PickupKind.Arrows:
                    if (arrows < maxArrows) { arrows = Mathf.Min(maxArrows, arrows + p.amount); used = true; }
                    break;
                case PickupKind.Bullets:
                    if (bullets < maxBullets) { bullets = Mathf.Min(maxBullets, bullets + p.amount); used = true; }
                    break;
                case PickupKind.Armor: used = health.AddArmor(p.amount); break;
                case PickupKind.HealthPotion: used = health.Heal(p.amount); break;
            }
            if (used)
            {
                p.enabled = false;
                Changed?.Invoke();
            }
            return used;
        }

        public bool TakeNearestWeapon()
        {
            var p = NearestWeaponPickup;
            if (p == null || p.weapon == null) return false;

            int slot = Array.IndexOf(slots, null);
            if (slot < 0)
            {
                // All slots full: swap with the selected weapon and drop it here.
                slot = selected;
                Pickup.Drop(slots[slot], loaded[slot], transform.position + AimDirection * 0.8f);
            }
            CancelReload();
            slots[slot] = p.weapon;
            loaded[slot] = p.loaded >= 0 ? p.loaded : p.weapon.magazineSize;
            selected = slot;
            p.enabled = false;
            Destroy(p.gameObject);
            NearestWeaponPickup = null;
            Changed?.Invoke();
            return true;
        }

        // ---------- Test hooks ----------

        public void SetScriptedInput(Vector3 aimPoint, bool fire)
        {
            scripted = true;
            scriptedAim = aimPoint;
            scriptedFire = fire;
        }

        public void ClearScriptedInput() => scripted = false;
    }
}

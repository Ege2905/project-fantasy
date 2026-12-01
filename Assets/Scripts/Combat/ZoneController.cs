using System;
using UnityEngine;
using UnityEngine.AI;

namespace ProjectFantasy.Combat
{
    // The shrinking zone ("magic fog"). Each phase first announces the next safe circle (Waiting),
    // then moves and shrinks the current circle onto it (Shrinking). Everyone outside the current
    // circle takes damage each second, ignoring armor, rising per phase. After the last phase the
    // circle has radius 0 and the match ends with the last one standing.
    public class ZoneController : MonoBehaviour
    {
        public enum PhaseState { Waiting, Shrinking, Closed }

        [Serializable]
        public struct Phase
        {
            public float radius;       // safe radius at the end of this phase
            public float waitTime;     // seconds the next circle is shown before it shrinks
            public float shrinkTime;   // seconds the shrink takes
            public float damagePerSecond;
        }

        public static ZoneController Instance { get; private set; }

        public float startRadius = 215f;
        public Vector2 mapHalfExtents = new Vector2(150f, 150f);
        public Phase[] phases =
        {
            new Phase { radius = 120f, waitTime = 40f, shrinkTime = 30f, damagePerSecond = 1f },
            new Phase { radius = 65f,  waitTime = 35f, shrinkTime = 25f, damagePerSecond = 2f },
            new Phase { radius = 35f,  waitTime = 30f, shrinkTime = 20f, damagePerSecond = 4f },
            new Phase { radius = 16f,  waitTime = 25f, shrinkTime = 18f, damagePerSecond = 6f },
            new Phase { radius = 6f,   waitTime = 20f, shrinkTime = 15f, damagePerSecond = 9f },
            new Phase { radius = 0f,   waitTime = 15f, shrinkTime = 12f, damagePerSecond = 12f },
        };
        [Tooltip("Speeds the whole schedule up or down (tests, short rounds).")]
        public float timeScale = 1f;
        public int seed = -1;

        [Header("Visuals")]
        public Material wallMaterial;
        public float wallHeight = 70f;

        public Vector2 Center { get; private set; }
        public float Radius { get; private set; }
        public Vector2 NextCenter { get; private set; }
        public float NextRadius { get; private set; }
        public int PhaseIndex { get; private set; }
        public PhaseState State { get; private set; }
        public float TimeLeft { get; private set; }
        public float DamagePerSecond => phases[Mathf.Clamp(PhaseIndex, 0, phases.Length - 1)].damagePerSecond;

        Vector2 fromCenter;
        float fromRadius, stateTime, damageTimer;
        System.Random rng;
        Transform wall;
        LineRenderer nextRing;

        void Awake()
        {
            Instance = this;
            rng = new System.Random(seed >= 0 ? seed : Environment.TickCount);
            Center = NextCenter = Vector2.zero;
            Radius = NextRadius = startRadius;
            PhaseIndex = 0;
            BeginWaiting();
            BuildVisuals();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // ---------- Queries ----------

        public bool IsInside(Vector3 pos) => Distance2D(pos, Center) <= Radius;
        public bool IsInsideNext(Vector3 pos) => Distance2D(pos, NextCenter) <= NextRadius;

        // A reachable point well inside the next circle, on the side facing `from`.
        public Vector3 SafePointFor(Vector3 from)
        {
            Vector2 c = NextCenter;
            Vector2 dir = new Vector2(from.x, from.z) - c;
            float r = NextRadius * 0.6f;
            Vector2 p = dir.sqrMagnitude > 0.01f ? c + dir.normalized * Mathf.Min(r, dir.magnitude) : c;
            var world = new Vector3(p.x, from.y, p.y);
            return NavMesh.SamplePosition(world, out var hit, 30f, NavMesh.AllAreas) ? hit.position : new Vector3(c.x, 0f, c.y);
        }

        static float Distance2D(Vector3 a, Vector2 b) => Vector2.Distance(new Vector2(a.x, a.z), b);

        // Test hook: jump to the end of the current waiting time.
        public void SkipWait()
        {
            if (State == PhaseState.Waiting) TimeLeft = 0.01f;
        }

        // ---------- Schedule ----------

        void BeginWaiting()
        {
            State = PhaseState.Waiting;
            var p = phases[PhaseIndex];
            NextRadius = p.radius;
            float maxShift = Mathf.Max(0f, Radius - NextRadius);
            NextCenter = PickCenter(Center, maxShift, NextRadius);
            TimeLeft = p.waitTime;
        }

        Vector2 PickCenter(Vector2 around, float maxShift, float radius)
        {
            for (int i = 0; i < 20; i++)
            {
                double a = rng.NextDouble() * Math.PI * 2.0, d = Math.Sqrt(rng.NextDouble()) * maxShift;
                var c = around + new Vector2((float)(Math.Cos(a) * d), (float)(Math.Sin(a) * d));
                // Keep the circle centre on the island (with a margin) so the end is reachable.
                float mx = Mathf.Max(0f, mapHalfExtents.x - Mathf.Max(radius, 10f));
                float mz = Mathf.Max(0f, mapHalfExtents.y - Mathf.Max(radius, 10f));
                c = new Vector2(Mathf.Clamp(c.x, -mx, mx), Mathf.Clamp(c.y, -mz, mz));
                // Large radius: the ground may be up on the plateau or down in the canyon.
                if (NavMesh.SamplePosition(new Vector3(c.x, 0f, c.y), out _, 25f, NavMesh.AllAreas)) return c;
            }
            return around;
        }

        void Update()
        {
            float dt = Time.deltaTime * Mathf.Max(0.01f, timeScale);
            if (State != PhaseState.Closed)
            {
                TimeLeft -= dt;
                if (State == PhaseState.Shrinking)
                {
                    var p = phases[PhaseIndex];
                    float k = 1f - Mathf.Clamp01(TimeLeft / Mathf.Max(0.01f, p.shrinkTime));
                    Center = Vector2.Lerp(fromCenter, NextCenter, k);
                    Radius = Mathf.Lerp(fromRadius, NextRadius, k);
                }
                if (TimeLeft <= 0f) Advance();
            }

            damageTimer += Time.deltaTime;
            if (damageTimer >= 1f)
            {
                damageTimer -= 1f;
                DamageOutside();
            }
            UpdateVisuals();
        }

        void Advance()
        {
            if (State == PhaseState.Waiting)
            {
                State = PhaseState.Shrinking;
                fromCenter = Center;
                fromRadius = Radius;
                TimeLeft = phases[PhaseIndex].shrinkTime;
                return;
            }
            Center = NextCenter;
            Radius = NextRadius;
            if (PhaseIndex >= phases.Length - 1)
            {
                State = PhaseState.Closed;
                TimeLeft = 0f;
                return;
            }
            PhaseIndex++;
            BeginWaiting();
        }

        void DamageOutside()
        {
            float dps = DamagePerSecond;
            var all = Combatant.All;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                var c = all[i];
                if (c == null || !c.IsAlive || IsInside(c.transform.position)) continue;
                c.Health.TakeDamage(new DamageInfo
                {
                    amount = dps, source = null, point = c.transform.position + Vector3.up,
                    direction = Vector3.zero, knockback = 0f, weaponName = "Nebel", ignoreArmor = true
                });
            }
        }

        // ---------- Visuals ----------

        void BuildVisuals()
        {
            var go = new GameObject("ZoneWall", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = CylinderMesh(96);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = wallMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            wall = go.transform;

            var ringGo = new GameObject("NextZoneRing");
            ringGo.transform.SetParent(transform, false);
            nextRing = ringGo.AddComponent<LineRenderer>();
            nextRing.loop = true;
            nextRing.positionCount = 96;
            nextRing.useWorldSpace = true;
            nextRing.startWidth = nextRing.endWidth = 0.35f;
            nextRing.sharedMaterial = CombatFx.Mat(Palette.Plaster);
            nextRing.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void UpdateVisuals()
        {
            if (wall != null)
            {
                float r = Mathf.Max(0.01f, Radius);
                wall.position = new Vector3(Center.x, -22f, Center.y); // from below the canyon floor to above the castle
                wall.localScale = new Vector3(r, wallHeight, r);
                wall.gameObject.SetActive(Radius > 0.05f);
            }
            if (nextRing != null)
            {
                bool show = State == PhaseState.Waiting && NextRadius > 0.05f;
                nextRing.enabled = show;
                if (show)
                    for (int i = 0; i < nextRing.positionCount; i++)
                    {
                        float a = i / (float)nextRing.positionCount * Mathf.PI * 2f;
                        nextRing.SetPosition(i, new Vector3(NextCenter.x + Mathf.Cos(a) * NextRadius, 0.15f, NextCenter.y + Mathf.Sin(a) * NextRadius));
                    }
            }
        }

        // Open unit cylinder (radius 1, height 1, base at y = 0), faces on both sides via the material.
        static Mesh CylinderMesh(int segments)
        {
            var verts = new Vector3[(segments + 1) * 2];
            var uvs = new Vector2[verts.Length];
            var tris = new int[segments * 6];
            for (int i = 0; i <= segments; i++)
            {
                float a = i / (float)segments * Mathf.PI * 2f;
                var p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                verts[i * 2] = p;
                verts[i * 2 + 1] = p + Vector3.up;
                uvs[i * 2] = new Vector2(i / (float)segments, 0f);
                uvs[i * 2 + 1] = new Vector2(i / (float)segments, 1f);
            }
            for (int i = 0; i < segments; i++)
            {
                int b = i * 2, t = i * 6;
                tris[t] = b; tris[t + 1] = b + 1; tris[t + 2] = b + 2;
                tris[t + 3] = b + 1; tris[t + 4] = b + 3; tris[t + 5] = b + 2;
            }
            var mesh = new Mesh { name = "ZoneCylinder", vertices = verts, uv = uvs, triangles = tris };
            mesh.RecalculateNormals();
            mesh.bounds = new Bounds(new Vector3(0f, 0.5f, 0f), new Vector3(2f, 1f, 2f) * 1.01f);
            return mesh;
        }
    }
}

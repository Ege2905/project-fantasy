using System.Collections.Generic;
using ProjectFantasy.World;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectFantasy.Combat
{
    // Placeholder combat visuals built from primitives and palette colors:
    // projectiles, sword swings, musket tracers, explosions, damage numbers.
    public static class CombatFx
    {
        static readonly Dictionary<Color, Material> Mats = new Dictionary<Color, Material>();

        public static Material Mat(Color c)
        {
            if (Mats.TryGetValue(c, out var m) && m != null) return m;
            m = new Material(GraphicsSettings.currentRenderPipeline.defaultMaterial) { color = c };
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.2f);
            Mats[c] = m;
            return m;
        }

        public static GameObject Part(PrimitiveType type, Transform parent, Vector3 localPos, Vector3 scale, Color c, Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            if (rot.HasValue) go.transform.localRotation = rot.Value;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = Mat(c);
            return go;
        }

        // ---------- Projectiles ----------

        public static Projectile SpawnProjectile(WeaponData w, GameObject owner, Vector3 origin, Vector3 velocity)
        {
            var go = new GameObject(w.displayName + "_Projectile");
            go.transform.position = origin;
            if (w.splashRadius > 0f)
            {
                Part(PrimitiveType.Sphere, go.transform, Vector3.zero, Vector3.one * 0.55f, w.color);
                Part(PrimitiveType.Sphere, go.transform, new Vector3(0, 0, -0.35f), Vector3.one * 0.35f, Palette.Accent);
                var light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = w.color;
                light.range = 5f;
                light.intensity = 3f;
                light.shadows = LightShadows.None;
            }
            else
            {
                Part(PrimitiveType.Cube, go.transform, Vector3.zero, new Vector3(0.05f, 0.05f, 0.9f), Palette.Timber);
                Part(PrimitiveType.Cube, go.transform, new Vector3(0, 0, 0.47f), new Vector3(0.1f, 0.1f, 0.12f), Palette.Steel);
                Part(PrimitiveType.Cube, go.transform, new Vector3(0, 0, -0.42f), new Vector3(0.16f, 0.02f, 0.14f), Palette.Plaster);
            }
            var p = go.AddComponent<Projectile>();
            p.Launch(w, owner, velocity);
            return p;
        }

        // ---------- Melee ----------

        public static void Swing(Vector3 pivot, Vector3 dir, float range, float arc, Color c)
        {
            var go = new GameObject("SwordSwing");
            go.transform.position = pivot;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            var blade = Part(PrimitiveType.Cube, go.transform, new Vector3(0, 0, range * 0.55f), new Vector3(0.12f, 0.04f, range * 0.8f), c);
            blade.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            var fx = go.AddComponent<SwingFx>();
            fx.from = yaw - arc / 2f;
            fx.to = yaw + arc / 2f;
            fx.duration = 0.14f;
        }

        // ---------- Hitscan ----------

        public static void Tracer(Vector3 from, Vector3 to, Color c)
        {
            var go = new GameObject("Tracer");
            var line = go.AddComponent<LineRenderer>();
            line.positionCount = 2;
            line.SetPosition(0, from);
            line.SetPosition(1, to);
            line.startWidth = 0.09f;
            line.endWidth = 0.04f;
            line.sharedMaterial = Mat(c);
            line.shadowCastingMode = ShadowCastingMode.Off;
            go.AddComponent<FadeAndDie>().duration = 0.09f;
            // Muzzle smoke puff.
            var puff = new GameObject("MuzzleSmoke");
            puff.transform.position = from;
            Part(PrimitiveType.Sphere, puff.transform, Vector3.zero, Vector3.one * 0.5f, Palette.Haze);
            puff.AddComponent<ShrinkAndDie>().duration = 0.35f;
        }

        // ---------- Explosion ----------

        public static void Explosion(Vector3 at, float radius, Color c)
        {
            var go = new GameObject("Explosion");
            go.transform.position = at;
            Part(PrimitiveType.Sphere, go.transform, Vector3.zero, Vector3.one * radius * 2f, c).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Part(PrimitiveType.Sphere, go.transform, Vector3.zero, Vector3.one * radius * 1.2f, Palette.Accent).GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = c;
            light.range = radius * 4f;
            light.intensity = 6f;
            go.AddComponent<ShrinkAndDie>().duration = 0.3f;
        }

        // ---------- Damage numbers ----------

        public static void DamageNumber(Vector3 at, float healthLost, float armorLost)
        {
            if (healthLost + armorLost < 0.5f) return;
            var go = new GameObject("DamageNumber");
            go.transform.position = at + Vector3.up * 0.2f + Random.insideUnitSphere * 0.25f;
            var text = go.AddComponent<TextMeshPro>();
            text.text = Mathf.RoundToInt(healthLost + armorLost).ToString();
            text.fontSize = 5f;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.color = armorLost > healthLost ? Palette.Steel : Palette.Accent;
            text.outlineWidth = 0.22f;
            text.outlineColor = Palette.Outline;
            text.rectTransform.sizeDelta = new Vector2(4f, 1.5f);
            go.AddComponent<FloatUpFx>();
        }

        public static void Shake(float amount)
        {
            if (amount <= 0f) return;
            var cam = Object.FindAnyObjectByType<HD2DCameraFollow>();
            if (cam != null) cam.Shake(amount, 0.18f);
        }
    }

    // ---------- Tiny FX behaviours ----------

    public class SwingFx : MonoBehaviour
    {
        public float from, to, duration = 0.15f;
        float t;
        void Update()
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / duration);
            float eased = 1f - (1f - k) * (1f - k);
            transform.rotation = Quaternion.Euler(0f, Mathf.Lerp(from, to, eased), 0f);
            if (k >= 1f) Destroy(gameObject);
        }
    }

    public class ShrinkAndDie : MonoBehaviour
    {
        public float duration = 0.3f;
        float t;
        Vector3 start;
        Light flash;
        float startIntensity;
        void Start()
        {
            start = transform.localScale;
            flash = GetComponent<Light>();
            if (flash) startIntensity = flash.intensity;
        }
        void Update()
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / duration);
            transform.localScale = start * (1f + 0.4f * k) * (1f - k * k);
            if (flash) flash.intensity = startIntensity * (1f - k);
            if (k >= 1f) Destroy(gameObject);
        }
    }

    public class FadeAndDie : MonoBehaviour
    {
        public float duration = 0.1f;
        void Start() => Destroy(gameObject, duration);
    }

    public class FloatUpFx : MonoBehaviour
    {
        const float Duration = 0.8f;
        float t;
        TextMeshPro text;
        void Start() => text = GetComponent<TextMeshPro>();
        void LateUpdate()
        {
            t += Time.deltaTime;
            float k = t / Duration;
            transform.position += Vector3.up * (1.6f * (1f - k)) * Time.deltaTime;
            var cam = Camera.main;
            if (cam != null) transform.rotation = cam.transform.rotation;
            float pop = k < 0.15f ? Mathf.Lerp(1.4f, 1f, k / 0.15f) : 1f;
            transform.localScale = Vector3.one * pop;
            if (text != null) text.alpha = 1f - Mathf.Clamp01((k - 0.6f) / 0.4f);
            if (k >= 1f) Destroy(gameObject);
        }
    }
}

using UnityEngine;

namespace ProjectFantasy.Combat
{
    // Damage numbers, a short white flash and a knockback nudge whenever the Health takes a hit.
    [RequireComponent(typeof(Health))]
    public class HitFeedback : MonoBehaviour
    {
        public float flashDuration = 0.1f;
        public float numberHeight = 2.1f;
        [Tooltip("Shake the camera when this is the local player.")]
        public float cameraShakeOnHit = 0f;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        Health health;
        Renderer[] renderers;
        MaterialPropertyBlock block;
        float flashUntil = -1f;
        bool flashing;

        void Awake()
        {
            health = GetComponent<Health>();
            renderers = GetComponentsInChildren<Renderer>();
            block = new MaterialPropertyBlock();
        }

        void OnEnable() => health.Damaged += OnDamaged;
        void OnDisable() => health.Damaged -= OnDamaged;

        void OnDamaged(DamageInfo info, float healthLost, float armorLost)
        {
            CombatFx.DamageNumber(transform.position + Vector3.up * numberHeight, healthLost, armorLost);
            flashUntil = Time.time + flashDuration;
            CombatFx.Shake(cameraShakeOnHit);
        }

        void LateUpdate()
        {
            bool on = Time.time < flashUntil;
            if (on == flashing) return;
            flashing = on;
            // Only _BaseColor is touched, so other per-renderer overrides (sprite frame) survive.
            foreach (var r in renderers)
            {
                if (r == null || r.sharedMaterial == null) continue;
                r.GetPropertyBlock(block);
                block.SetColor(BaseColorId, on ? Palette.Plaster * 1.6f : r.sharedMaterial.color);
                r.SetPropertyBlock(block);
            }
        }
    }
}

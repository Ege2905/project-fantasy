using UnityEngine;

namespace ProjectFantasy.Combat
{
    // Straw target for testing weapons: tips over when defeated, stands back up after a few seconds,
    // and heals to full when left alone.
    [RequireComponent(typeof(Health))]
    public class TrainingDummy : MonoBehaviour
    {
        public float respawnDelay = 3f;
        public float healDelay = 4f;
        public Transform body;

        Health health;
        float lastHit = -100f, diedAt = -1f;
        public int TimesDefeated { get; private set; }
        public float TotalDamageTaken { get; private set; }

        void Awake() => health = GetComponent<Health>();

        void OnEnable()
        {
            health.Damaged += OnDamaged;
            health.Died += OnDied;
        }

        void OnDisable()
        {
            health.Damaged -= OnDamaged;
            health.Died -= OnDied;
        }

        void OnDamaged(DamageInfo info, float healthLost, float armorLost)
        {
            lastHit = Time.time;
            TotalDamageTaken += healthLost + armorLost;
            // Wobble away from the hit.
            if (body != null && info.direction.sqrMagnitude > 0.01f)
            {
                var axis = Vector3.Cross(Vector3.up, info.direction.normalized);
                body.localRotation = Quaternion.AngleAxis(Mathf.Clamp(info.knockback * 4f, 4f, 20f), axis);
            }
        }

        void OnDied(DamageInfo info)
        {
            diedAt = Time.time;
            TimesDefeated++;
            if (body != null)
            {
                var axis = Vector3.Cross(Vector3.up, info.direction.sqrMagnitude > 0.01f ? info.direction.normalized : Vector3.forward);
                body.localRotation = Quaternion.AngleAxis(80f, axis);
            }
        }

        void Update()
        {
            if (health.IsDead)
            {
                if (Time.time - diedAt > respawnDelay)
                {
                    health.ResetFull();
                    if (body != null) body.localRotation = Quaternion.identity;
                }
                return;
            }
            if (body != null) body.localRotation = Quaternion.Slerp(body.localRotation, Quaternion.identity, Time.deltaTime * 8f);
            if (Time.time - lastHit > healDelay && health.Current < health.maxHealth) health.ResetFull();
        }
    }
}

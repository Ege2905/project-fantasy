using System.Collections.Generic;
using UnityEngine;

namespace ProjectFantasy.Combat
{
    // Arrow or fireball: moves each frame, sphere-casts its path, damages the first Health it hits.
    // Fireballs explode with splash damage; arrows stick into walls and the ground for a while.
    public class Projectile : MonoBehaviour
    {
        WeaponData weapon;
        GameObject owner;
        Vector3 velocity;
        float age, maxAge;
        bool done;

        static readonly RaycastHit[] Hits = new RaycastHit[16];

        public void Launch(WeaponData data, GameObject shooter, Vector3 startVelocity)
        {
            weapon = data;
            owner = shooter;
            velocity = startVelocity;
            maxAge = data.range / Mathf.Max(1f, data.projectileSpeed) * 1.6f + 0.5f;
            if (velocity.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(velocity);
        }

        void Update()
        {
            if (done || weapon == null) return;
            float dt = Time.deltaTime;
            age += dt;
            velocity += Vector3.down * weapon.projectileGravity * dt;
            Vector3 step = velocity * dt;
            float dist = step.magnitude;

            if (dist > 0f)
            {
                int n = Physics.SphereCastNonAlloc(transform.position, weapon.projectileRadius, step / dist, Hits, dist, ~0, QueryTriggerInteraction.Ignore);
                float best = float.MaxValue;
                int bestIndex = -1;
                for (int i = 0; i < n; i++)
                {
                    if (CombatUtil.IsOwner(Hits[i].collider, owner)) continue;
                    float d = Hits[i].distance;
                    if (d < best) { best = d; bestIndex = i; }
                }
                if (bestIndex >= 0)
                {
                    var hit = Hits[bestIndex];
                    Vector3 point = hit.distance > 0f ? hit.point : transform.position;
                    Impact(point, hit.collider, step / dist);
                    return;
                }
            }

            transform.position += step;
            if (velocity.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(velocity);
            if (age > maxAge) Finish(transform.position, null, velocity.normalized);
        }

        void Impact(Vector3 point, Collider collider, Vector3 dir)
        {
            var target = collider != null ? collider.GetComponentInParent<Health>() : null;
            if (target != null)
            {
                target.TakeDamage(new DamageInfo
                {
                    amount = weapon.damage, source = owner, point = point,
                    direction = dir, knockback = weapon.knockback, weaponName = weapon.displayName
                });
            }
            Finish(point, target, dir);
        }

        void Finish(Vector3 point, Health direct, Vector3 dir)
        {
            done = true;
            if (weapon.splashRadius > 0f)
            {
                CombatUtil.Splash(point, weapon.splashRadius, weapon.splashDamage, owner, direct, weapon.displayName);
                CombatFx.Explosion(point, weapon.splashRadius, weapon.color);
                Destroy(gameObject);
                return;
            }
            if (direct == null && age < maxAge)
            {
                // Arrow sticks where it landed.
                transform.position = point - dir * 0.3f;
                Destroy(gameObject, 6f);
                return;
            }
            Destroy(gameObject);
        }
    }

    public static class CombatUtil
    {
        static readonly Collider[] Overlaps = new Collider[64];

        public static bool IsOwner(Collider c, GameObject owner) =>
            owner != null && c != null && c.transform.root == owner.transform.root;

        // Splash damage with linear falloff; skips the owner and the directly hit target.
        public static void Splash(Vector3 center, float radius, float damage, GameObject owner, Health skip, string weaponName)
        {
            int n = Physics.OverlapSphereNonAlloc(center, radius, Overlaps, ~0, QueryTriggerInteraction.Ignore);
            var done = new HashSet<Health>();
            if (skip != null) done.Add(skip);
            for (int i = 0; i < n; i++)
            {
                var h = Overlaps[i].GetComponentInParent<Health>();
                if (h == null || done.Contains(h) || (owner != null && h.transform.root == owner.transform.root)) continue;
                done.Add(h);
                float d = Vector3.Distance(center, Overlaps[i].ClosestPoint(center));
                float amount = damage * Mathf.Lerp(1f, 0.4f, d / radius);
                h.TakeDamage(new DamageInfo
                {
                    amount = amount, source = owner, point = Overlaps[i].ClosestPoint(center),
                    direction = (h.transform.position - center).normalized, knockback = 3f, weaponName = weaponName
                });
            }
        }
    }
}

using System;
using UnityEngine;

namespace ProjectFantasy.Combat
{
    public struct DamageInfo
    {
        public float amount;
        public GameObject source;
        public Vector3 point;
        public Vector3 direction;
        public float knockback;
        public string weaponName;
        public bool ignoreArmor; // the zone's fog goes straight to health
    }

    // Health with armor on top: armor absorbs damage first, then health takes the rest.
    public class Health : MonoBehaviour
    {
        public float maxHealth = 100f;
        public float maxArmor = 100f;
        public float startArmor = 0f;

        public float Current { get; private set; }
        public float Armor { get; private set; }
        public bool IsDead => Current <= 0f;

        // damage info, health lost, armor lost
        public event Action<DamageInfo, float, float> Damaged;
        public event Action<DamageInfo> Died;
        public event Action Changed;

        void Awake() => ResetFull();

        public void ResetFull()
        {
            Current = maxHealth;
            Armor = Mathf.Min(startArmor, maxArmor);
            Changed?.Invoke();
        }

        public void TakeDamage(DamageInfo info)
        {
            if (IsDead || info.amount <= 0f) return;
            float armorLost = info.ignoreArmor ? 0f : Mathf.Min(Armor, info.amount);
            Armor -= armorLost;
            float healthLost = Mathf.Min(Current, info.amount - armorLost);
            Current -= healthLost;
            Damaged?.Invoke(info, healthLost, armorLost);
            Changed?.Invoke();
            if (Current <= 0f) Died?.Invoke(info);
        }

        public bool Heal(float amount)
        {
            if (IsDead || Current >= maxHealth) return false;
            Current = Mathf.Min(maxHealth, Current + amount);
            Changed?.Invoke();
            return true;
        }

        public bool AddArmor(float amount)
        {
            if (IsDead || Armor >= maxArmor) return false;
            Armor = Mathf.Min(maxArmor, Armor + amount);
            Changed?.Invoke();
            return true;
        }
    }
}

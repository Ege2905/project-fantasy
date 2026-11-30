using UnityEngine;

namespace ProjectFantasy.Combat
{
    public enum WeaponKind { Melee, Projectile, Hitscan }
    public enum AmmoType { None, Arrows, Mana, Bullets }

    // Tuning for one weapon. Assets live in Assets/Data/Weapons and are created by the map generator.
    [CreateAssetMenu(menuName = "Project Fantasy/Weapon")]
    public class WeaponData : ScriptableObject
    {
        public string displayName = "Weapon";
        public WeaponKind kind;
        public AmmoType ammo;
        public Color color = Color.white;

        [Header("Hit")]
        public float damage = 20f;
        [Tooltip("Seconds between attacks.")]
        public float cooldown = 0.5f;
        public float range = 30f;
        public float knockback = 2f;
        [Tooltip("Hold the button to keep attacking.")]
        public bool automatic = true;

        [Header("Melee")]
        public float arcDegrees = 110f;

        [Header("Projectile")]
        public float projectileSpeed = 30f;
        [Tooltip("Downward acceleration; > 0 gives an arc that lands on the aim point.")]
        public float projectileGravity = 0f;
        public float projectileRadius = 0.15f;
        public float splashRadius = 0f;
        public float splashDamage = 0f;

        [Header("Ammo")]
        public int ammoPerShot = 1;
        [Tooltip("0 = fires straight from the reserve; > 0 = loaded rounds, reload with R.")]
        public int magazineSize = 0;
        public float reloadTime = 0f;

        [Header("Feel")]
        public float cameraShake = 0f;
    }
}

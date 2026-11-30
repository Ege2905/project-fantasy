using System.Collections.Generic;
using UnityEngine;

namespace ProjectFantasy.Combat
{
    public enum PickupKind { Weapon, Arrows, Bullets, Armor, HealthPotion }

    // Loot lying in the world. Weapons are taken with the interact key; ammo, armor and potions
    // are collected by walking over them (only when they would help). Builds its own placeholder visual.
    public class Pickup : MonoBehaviour
    {
        public static readonly List<Pickup> All = new List<Pickup>();

        public PickupKind kind;
        public WeaponData weapon;
        public int amount = 1;
        [Tooltip("Rounds already loaded (weapons with a magazine).")]
        public int loaded = -1;

        public bool IsWeapon => kind == PickupKind.Weapon;
        public bool AutoCollect => kind != PickupKind.Weapon;

        Transform visual;
        float phase;

        public string Label
        {
            get
            {
                switch (kind)
                {
                    case PickupKind.Weapon: return weapon != null ? weapon.displayName : "Waffe";
                    case PickupKind.Arrows: return amount + " Pfeile";
                    case PickupKind.Bullets: return amount + " Kugeln";
                    case PickupKind.Armor: return "Rüstung +" + amount;
                    default: return "Heiltrank +" + amount;
                }
            }
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        void Start()
        {
            phase = Random.value * 10f;
            BuildVisual();
        }

        void Update()
        {
            if (visual == null) return;
            float t = Time.time + phase;
            visual.localPosition = new Vector3(0f, 0.55f + Mathf.Sin(t * 2.2f) * 0.12f, 0f);
            visual.localRotation = Quaternion.Euler(0f, t * 70f, 0f);
        }

        void BuildVisual()
        {
            // Gold ring on the ground marks loot from afar.
            CombatFx.Part(PrimitiveType.Cylinder, transform, new Vector3(0f, 0.04f, 0f), new Vector3(1.1f, 0.02f, 1.1f), Palette.Accent);
            visual = new GameObject("Visual").transform;
            visual.SetParent(transform, false);

            switch (kind)
            {
                case PickupKind.Weapon:
                    BuildWeapon(visual, weapon);
                    break;
                case PickupKind.Arrows:
                    for (int i = 0; i < 5; i++)
                        CombatFx.Part(PrimitiveType.Cube, visual, new Vector3((i - 2) * 0.09f, 0.1f, 0f), new Vector3(0.05f, 0.05f, 0.8f), Palette.Timber);
                    CombatFx.Part(PrimitiveType.Cube, visual, new Vector3(0f, 0.1f, 0f), new Vector3(0.5f, 0.1f, 0.12f), Palette.Leather);
                    break;
                case PickupKind.Bullets:
                    CombatFx.Part(PrimitiveType.Cube, visual, Vector3.zero, new Vector3(0.45f, 0.35f, 0.3f), Palette.Leather);
                    CombatFx.Part(PrimitiveType.Sphere, visual, new Vector3(0f, 0.22f, 0f), Vector3.one * 0.18f, Palette.CastleStoneDark);
                    break;
                case PickupKind.Armor:
                    CombatFx.Part(PrimitiveType.Cube, visual, Vector3.zero, new Vector3(0.6f, 0.65f, 0.25f), Palette.Steel);
                    CombatFx.Part(PrimitiveType.Cube, visual, new Vector3(0f, 0.36f, 0f), new Vector3(0.75f, 0.12f, 0.3f), Palette.Steel);
                    CombatFx.Part(PrimitiveType.Cube, visual, new Vector3(0f, 0f, 0.13f), new Vector3(0.12f, 0.5f, 0.02f), Palette.Accent);
                    break;
                default:
                    CombatFx.Part(PrimitiveType.Sphere, visual, Vector3.zero, Vector3.one * 0.42f, Palette.Life);
                    CombatFx.Part(PrimitiveType.Cylinder, visual, new Vector3(0f, 0.27f, 0f), new Vector3(0.14f, 0.1f, 0.14f), Palette.Plaster);
                    CombatFx.Part(PrimitiveType.Cylinder, visual, new Vector3(0f, 0.38f, 0f), new Vector3(0.1f, 0.03f, 0.1f), Palette.Timber);
                    break;
            }
        }

        // Rough silhouettes per weapon type so loot reads at a glance.
        public static void BuildWeapon(Transform parent, WeaponData w)
        {
            if (w == null) return;
            switch (w.kind)
            {
                case WeaponKind.Melee: // sword
                    CombatFx.Part(PrimitiveType.Cube, parent, new Vector3(0f, 0.15f, 0f), new Vector3(0.1f, 0.03f, 1.0f), Palette.Steel);
                    CombatFx.Part(PrimitiveType.Cube, parent, new Vector3(0f, 0.15f, -0.52f), new Vector3(0.4f, 0.06f, 0.07f), Palette.Accent);
                    CombatFx.Part(PrimitiveType.Cube, parent, new Vector3(0f, 0.15f, -0.68f), new Vector3(0.07f, 0.07f, 0.28f), Palette.Leather);
                    break;
                case WeaponKind.Hitscan: // musket
                    CombatFx.Part(PrimitiveType.Cube, parent, new Vector3(0f, 0.15f, -0.35f), new Vector3(0.16f, 0.12f, 0.7f), Palette.Timber);
                    CombatFx.Part(PrimitiveType.Cube, parent, new Vector3(0f, 0.19f, 0.35f), new Vector3(0.07f, 0.07f, 1.0f), Palette.CastleStoneDark);
                    CombatFx.Part(PrimitiveType.Cube, parent, new Vector3(0f, 0.22f, -0.05f), new Vector3(0.08f, 0.06f, 0.12f), Palette.Accent);
                    break;
                default:
                    if (w.splashRadius > 0f) // spell tome with a fire orb
                    {
                        CombatFx.Part(PrimitiveType.Cube, parent, Vector3.zero, new Vector3(0.5f, 0.12f, 0.62f), Palette.Magic);
                        CombatFx.Part(PrimitiveType.Cube, parent, new Vector3(0f, 0.0f, 0f), new Vector3(0.44f, 0.13f, 0.56f), Palette.Plaster);
                        CombatFx.Part(PrimitiveType.Sphere, parent, new Vector3(0f, 0.35f, 0f), Vector3.one * 0.28f, w.color);
                    }
                    else // bow
                    {
                        CombatFx.Part(PrimitiveType.Cube, parent, new Vector3(0f, 0.15f, 0f), new Vector3(0.08f, 0.08f, 0.5f), Palette.Timber, Quaternion.Euler(0f, 0f, 0f));
                        CombatFx.Part(PrimitiveType.Cube, parent, new Vector3(-0.14f, 0.15f, 0.42f), new Vector3(0.07f, 0.07f, 0.45f), Palette.Timber, Quaternion.Euler(0f, -35f, 0f));
                        CombatFx.Part(PrimitiveType.Cube, parent, new Vector3(-0.14f, 0.15f, -0.42f), new Vector3(0.07f, 0.07f, 0.45f), Palette.Timber, Quaternion.Euler(0f, 35f, 0f));
                        CombatFx.Part(PrimitiveType.Cube, parent, new Vector3(-0.3f, 0.15f, 0f), new Vector3(0.015f, 0.015f, 1.25f), Palette.Plaster);
                    }
                    break;
            }
        }

        public static Pickup DropItem(PickupKind kind, int amount, Vector3 position)
        {
            var go = new GameObject("Pickup_" + kind);
            go.transform.position = position;
            var p = go.AddComponent<Pickup>();
            p.kind = kind;
            p.amount = amount;
            return p;
        }

        // Runtime drop (swapping a weapon out, a defeated fighter's loot).
        public static Pickup Drop(WeaponData weapon, int loaded, Vector3 position)
        {
            var go = new GameObject("Pickup_" + weapon.displayName);
            go.transform.position = position;
            var p = go.AddComponent<Pickup>();
            p.kind = PickupKind.Weapon;
            p.weapon = weapon;
            p.loaded = loaded;
            return p;
        }
    }
}

using ProjectFantasy.Combat;
using ProjectFantasy.UI;
using UnityEditor;
using UnityEngine;

namespace ProjectFantasy.EditorTools
{
    // Combat content for the prototype map: weapon assets, loot placement, training dummies, HUD.
    // Called by FantasyMapGenerator.
    public static class CombatSetup
    {
        const string WeaponDir = "Assets/Data/Weapons";
        const string TmpEssentials = "Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage";

        public static WeaponData Sword, Bow, FireSpell, Musket;

        // TextMeshPro needs its default font and settings before the first text is created.
        public static void EnsureTextMeshProEssentials()
        {
            if (AssetDatabase.FindAssets("t:TMP_Settings").Length > 0) return;
            // Kept on the long-standing API so the tool works across Editor versions.
#pragma warning disable CS0618
            AssetDatabase.ImportPackage(TmpEssentials, false);
#pragma warning restore CS0618
            AssetDatabase.Refresh();
        }

        public static void CreateWeapons()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Data")) AssetDatabase.CreateFolder("Assets", "Data");
            if (!AssetDatabase.IsValidFolder(WeaponDir)) AssetDatabase.CreateFolder("Assets/Data", "Weapons");

            Sword = Weapon("W_Sword", w =>
            {
                w.displayName = "Schwert"; w.kind = WeaponKind.Melee; w.ammo = AmmoType.None; w.color = Palette.Steel;
                w.damage = 34f; w.cooldown = 0.42f; w.range = 2.0f; w.knockback = 4f; w.arcDegrees = 120f; w.automatic = true;
                w.cameraShake = 0.05f;
            });
            Bow = Weapon("W_Bow", w =>
            {
                w.displayName = "Bogen"; w.kind = WeaponKind.Projectile; w.ammo = AmmoType.Arrows; w.color = Palette.Timber;
                w.damage = 28f; w.cooldown = 0.65f; w.range = 40f; w.knockback = 2f; w.automatic = true;
                w.projectileSpeed = 34f; w.projectileGravity = 9f; w.projectileRadius = 0.12f;
                w.splashRadius = 0f; w.splashDamage = 0f; w.ammoPerShot = 1;
            });
            FireSpell = Weapon("W_FireSpell", w =>
            {
                w.displayName = "Feuerzauber"; w.kind = WeaponKind.Projectile; w.ammo = AmmoType.Mana; w.color = Palette.Fire;
                w.damage = 26f; w.cooldown = 0.55f; w.range = 30f; w.knockback = 3f; w.automatic = true;
                w.projectileSpeed = 17f; w.projectileGravity = 0f; w.projectileRadius = 0.3f;
                w.splashRadius = 2.6f; w.splashDamage = 18f; w.ammoPerShot = 22;
                w.cameraShake = 0.08f;
            });
            Musket = Weapon("W_Musket", w =>
            {
                w.displayName = "Muskete"; w.kind = WeaponKind.Hitscan; w.ammo = AmmoType.Bullets; w.color = Palette.CastleStoneDark;
                w.damage = 65f; w.cooldown = 0.3f; w.range = 60f; w.knockback = 8f; w.automatic = false;
                w.ammoPerShot = 1; w.magazineSize = 1; w.reloadTime = 2.2f;
                w.cameraShake = 0.35f;
            });
            AssetDatabase.SaveAssets();
        }

        static WeaponData Weapon(string file, System.Action<WeaponData> setup)
        {
            string path = $"{WeaponDir}/{file}.asset";
            var w = AssetDatabase.LoadAssetAtPath<WeaponData>(path);
            if (w == null)
            {
                w = ScriptableObject.CreateInstance<WeaponData>();
                AssetDatabase.CreateAsset(w, path);
            }
            setup(w);
            EditorUtility.SetDirty(w);
            return w;
        }

        public static void PlaceLoot(Transform parent)
        {
            var loot = new GameObject("Loot").transform;
            loot.SetParent(parent, false);

            // Weapons: one near the spawn, the rest spread so each building is worth entering.
            Item(loot, PickupKind.Weapon, 0, new Vector3(2.5f, 0.05f, -32f), Sword);
            Item(loot, PickupKind.Weapon, 0, new Vector3(-9f, 0.05f, -30f), Bow);
            Item(loot, PickupKind.Weapon, 0, new Vector3(-38f, 0.1f, -60f), FireSpell);   // tavern ground floor
            float c = FantasyMapGenerator.CastleY; // the castle stands on the mountain plateau
            Item(loot, PickupKind.Weapon, 0, new Vector3(4f, c + 3.55f, 82f), Musket);    // keep upper floor

            Item(loot, PickupKind.Arrows, 15, new Vector3(-11f, 0.05f, -30f));
            Item(loot, PickupKind.Arrows, 15, new Vector3(23.2f, 0.05f, -35.5f));
            Item(loot, PickupKind.Arrows, 20, new Vector3(-44f, -3.45f, -60f));            // tavern cellar
            Item(loot, PickupKind.Arrows, 15, new Vector3(-20f, c + 0.05f, 55f));

            Item(loot, PickupKind.Bullets, 5, new Vector3(-4f, c + 0.05f, 82f));         // keep ground floor
            Item(loot, PickupKind.Bullets, 5, new Vector3(12f, c + 0.05f, 60f));
            Item(loot, PickupKind.Bullets, 5, new Vector3(22f, 3.55f, -57f));            // house upper floor

            Item(loot, PickupKind.Armor, 50, new Vector3(6f, 0.05f, -46f));
            Item(loot, PickupKind.Armor, 50, new Vector3(-5f, c - 3.45f, 82f));          // keep cellar
            Item(loot, PickupKind.Armor, 50, new Vector3(-14f, 3.55f, -71f));            // house upper floor

            Item(loot, PickupKind.HealthPotion, 50, new Vector3(-6f, 0.05f, -46f));
            Item(loot, PickupKind.HealthPotion, 50, new Vector3(-12f, c + 0.05f, 62f));
            Item(loot, PickupKind.HealthPotion, 50, new Vector3(-40f, 3.55f, -60f));     // tavern upper floor
        }

        static void Item(Transform parent, PickupKind kind, int amount, Vector3 pos, WeaponData weapon = null)
        {
            var go = new GameObject("Pickup_" + (weapon != null ? weapon.displayName : kind.ToString()));
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var p = go.AddComponent<Pickup>();
            p.kind = kind;
            p.amount = amount;
            p.weapon = weapon;
            p.loaded = weapon != null ? weapon.magazineSize : -1;
        }

        public static void PlaceDummies(Transform parent, System.Func<string, Material> mat)
        {
            var root = new GameObject("TrainingDummies").transform;
            root.SetParent(parent, false);
            var spots = new[]
            {
                new Vector3(18f, 0f, -33f), new Vector3(21.5f, 0f, -33f), new Vector3(25f, 0f, -33f),
                new Vector3(28.5f, 0f, -33f), new Vector3(32f, 0f, -33f),
                new Vector3(-15f, FantasyMapGenerator.CastleY, 60f), new Vector3(-18.5f, FantasyMapGenerator.CastleY, 60f),
                new Vector3(-22f, FantasyMapGenerator.CastleY, 60f),
            };
            int i = 0;
            foreach (var s in spots) Dummy(root, "Dummy_" + i++, s, mat);
        }

        // The colosseum's prize: strong weapons and supplies on the arena floor.
        public static void PlaceArenaLoot(Transform parent, Vector3 center)
        {
            var loot = new GameObject("ArenaLoot").transform;
            loot.SetParent(parent, false);
            Vector3 g = center + Vector3.up * 0.1f;
            Item(loot, PickupKind.Weapon, 0, g + new Vector3(-5f, 0f, 0f), Musket);
            Item(loot, PickupKind.Weapon, 0, g + new Vector3(5f, 0f, 0f), FireSpell);
            Item(loot, PickupKind.Weapon, 0, g + new Vector3(0f, 0f, 5f), Bow);
            Item(loot, PickupKind.Bullets, 8, g + new Vector3(-6.5f, 0f, -2f));
            Item(loot, PickupKind.Arrows, 25, g + new Vector3(1.5f, 0f, 6.5f));
            Item(loot, PickupKind.Armor, 50, g + new Vector3(0f, 0f, -5f));
            Item(loot, PickupKind.HealthPotion, 50, g + new Vector3(3f, 0f, -6f));
        }

        static void Dummy(Transform parent, string name, Vector3 pos, System.Func<string, Material> mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var col = go.AddComponent<CapsuleCollider>();
            col.height = 1.9f;
            col.radius = 0.4f;
            col.center = new Vector3(0f, 0.95f, 0f);
            go.AddComponent<Health>().maxHealth = 100f;
            var body = new GameObject("Body").transform;
            body.SetParent(go.transform, false);
            Part(go.transform, PrimitiveType.Cylinder, new Vector3(0f, 0.03f, 0f), new Vector3(0.9f, 0.03f, 0.9f), mat("Timber"));
            Part(body, PrimitiveType.Cylinder, new Vector3(0f, 0.5f, 0f), new Vector3(0.14f, 0.5f, 0.14f), mat("Timber"));
            Part(body, PrimitiveType.Cylinder, new Vector3(0f, 1.25f, 0f), new Vector3(0.62f, 0.42f, 0.62f), mat("Straw"));
            Part(body, PrimitiveType.Cube, new Vector3(0f, 1.4f, 0f), new Vector3(1.2f, 0.16f, 0.16f), mat("Straw"));
            Part(body, PrimitiveType.Sphere, new Vector3(0f, 1.88f, 0f), Vector3.one * 0.46f, mat("Straw"));
            Part(body, PrimitiveType.Cube, new Vector3(0f, 1.25f, -0.31f), new Vector3(0.3f, 0.3f, 0.02f), mat("Life"));   // target patch
            var dummy = go.AddComponent<TrainingDummy>();
            dummy.body = body;
            go.AddComponent<HitFeedback>();
        }

        static void Part(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Material m)
        {
            var p = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(p.GetComponent<Collider>());
            p.transform.SetParent(parent, false);
            p.transform.localPosition = pos;
            p.transform.localScale = scale;
            p.GetComponent<Renderer>().sharedMaterial = m;
        }

        // One random weapon with matching ammo on every ground floor, a potion or armor upstairs,
        // so 16 fighters find enough to arm themselves.
        public static void PlaceBuildingLoot(Transform parent, System.Collections.Generic.List<(Vector3 ground, Vector3? upper)> buildings)
        {
            var loot = new GameObject("BuildingLoot").transform;
            loot.SetParent(parent, false);
            var rng = new System.Random(42);
            var weapons = new[] { Sword, Bow, FireSpell, Musket };
            foreach (var b in buildings)
            {
                var w = weapons[rng.Next(weapons.Length)];
                Item(loot, PickupKind.Weapon, 0, b.ground + new Vector3(-0.8f, 0f, 0f), w);
                if (w.ammo == AmmoType.Arrows) Item(loot, PickupKind.Arrows, 15, b.ground + new Vector3(0.8f, 0f, 0f));
                else if (w.ammo == AmmoType.Bullets) Item(loot, PickupKind.Bullets, 5, b.ground + new Vector3(0.8f, 0f, 0f));
                if (b.upper.HasValue)
                    Item(loot, rng.Next(2) == 0 ? PickupKind.HealthPotion : PickupKind.Armor, 50, b.upper.Value);
            }
        }

        public static void CreateBotSpawner(int count)
        {
            var go = new GameObject("BotSpawner");
            var spawner = go.AddComponent<BotSpawner>();
            spawner.botCount = count;
            spawner.characterTemplate = AssetDatabase.LoadAssetAtPath<Material>(HeroSpriteGenerator.MaterialPath);
        }

        // The shrinking magic fog, with a translucent violet wall material authored as an asset
        // (so the transparent shader variant ships in builds).
        public static void CreateZone()
        {
            const string path = "Assets/Materials/Palette/Faded/M_ZoneWall.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline.defaultMaterial);
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f); // seen from inside and outside
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            m.SetFloat("_Smoothness", 0f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", Palette.Magic * 0.6f);
            var c = Palette.Magic;
            c.a = 0.32f;
            m.color = c;
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();

            var go = new GameObject("Zone");
            var zone = go.AddComponent<ZoneController>();
            zone.wallMaterial = m;
        }

        public static void CreateHud()
        {
            new GameObject("HUD").AddComponent<GameHud>();
        }
    }
}

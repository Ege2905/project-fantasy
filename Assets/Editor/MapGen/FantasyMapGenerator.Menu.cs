using System.Linq;
using ProjectFantasy.Characters;
using ProjectFantasy.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;

namespace ProjectFantasy.EditorTools
{
    // The main menu scene: a small HD-2D diorama (terraced meadow, cliff edge, trees, flowers,
    // a cottage and a lantern) with the player's character standing in it, the character editor
    // on the left and match search on the right. Menu: Project Fantasy > Generate Main Menu.
    public static partial class FantasyMapGenerator
    {
        public const string MenuScenePath = "Assets/Scenes/MainMenu.unity";
        const string MenuProfilePath = "Assets/Settings/HD2D_Menu_PostProcess.asset";

        [MenuItem("Project Fantasy/Generate Main Menu")]
        static void GenerateMainMenuMenu() => Debug.Log(GenerateMainMenu());

        public static string GenerateMainMenu()
        {
            boxCount = 0;
            CombatSetup.EnsureTextMeshProEssentials();
            PixelTextureGenerator.GenerateAll();
            LoadMaterials();
            HeroSpriteGenerator.Generate();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SetupEnvironment();

            // Camera framing: the character stands right of centre, the editor panel covers the left.
            var charPos = new Vector3(2.6f, 0f, 0.6f);
            var focus = new Vector3(charPos.x - 2.6f, 0.9f, charPos.z);
            const float dist = 8f, pitch = 28f;
            var cam = Object.FindAnyObjectByType<Camera>();
            cam.transform.rotation = Quaternion.Euler(pitch, 0f, 0f);
            cam.transform.position = focus - cam.transform.rotation * Vector3.forward * dist;
            float focusDistance = Vector3.Distance(cam.transform.position, charPos + Vector3.up * 0.9f);
            AtmosphereSetup.ApplyPostProcessing(MenuProfilePath, focusDistance);
            Object.FindAnyObjectByType<Volume>().sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(MenuProfilePath);
            RenderSettings.fogStartDistance = 20f;
            RenderSettings.fogEndDistance = 70f;

            // Diorama terrain.
            var dio = new GameObject("Diorama").transform;
            TerrainColumn(dio, "Meadow", new Rect2(-12f, -4f, 12f, 7f), 0f, -6f, M("Meadow"), M("Cliff"));
            TerrainColumn(dio, "LowerStep", new Rect2(-14f, -9f, 14f, -4f), -1.4f, -6f, M("Meadow"), M("Cliff"));
            TerrainColumn(dio, "BackTerrace", new Rect2(-16f, 7f, 16f, 18f), 2.5f, -6f, M("Meadow"), M("Cliff"));
            TerrainColumn(dio, "FarTerrace", new Rect2(-30f, 18f, 30f, 40f), 7f, -6f, M("Meadow"), M("Cliff"));
            Box(dio, "Plaza", new Vector3(charPos.x, 0.03f, charPos.z), new Vector3(5f, 0.06f, 4f), M("Cobble"));
            Stairs(dio, "Steps", true, 3.5f, 7f, -3f, 3f, 0f, 2.5f);

            // A cottage on the back terrace.
            var cottage = new Spec { name = "Cottage", x = -5f, z = 11.5f, w = 8f, d = 6f };
            BuildBuilding(dio, cottage);
            dio.Find("Cottage").localPosition = new Vector3(cottage.x, 2.5f, cottage.z);

            // Trees, flowers, props.
            var rng = new System.Random(5);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var treeSpots = new[] { new Vector3(6f, 2.5f, 10f), new Vector3(9.5f, 2.5f, 13f), new Vector3(-11f, 2.5f, 9f),
                                    new Vector3(12f, 0f, 3f), new Vector3(-9f, 0f, -1f), new Vector3(3f, 7f, 22f),
                                    new Vector3(-8f, 7f, 24f), new Vector3(14f, 7f, 21f), new Vector3(-18f, 7f, 20f) };
            int t = 0;
            foreach (var p in treeSpots)
            {
                var tree = Child(dio, "Tree_" + t);
                tree.localPosition = p;
                float s = R(0.8f, 1.2f);
                if (t++ % 2 == 0)
                {
                    Cylinder(tree, "Trunk", new Vector3(0, 0.8f * s, 0), new Vector3(0.45f * s, 0.8f * s, 0.45f * s), M("Bark"));
                    Sphere(tree, "Canopy", new Vector3(0, 3.6f * s, 0), new Vector3(2.4f * s, 5.2f * s, 2.4f * s), M("Foliage"));
                    Sphere(tree, "Canopy_Top", new Vector3(0, 6.2f * s, 0), new Vector3(1.4f * s, 2.6f * s, 1.4f * s), M("Foliage"));
                }
                else
                {
                    Cylinder(tree, "Trunk", new Vector3(0, 1.6f * s, 0), new Vector3(0.55f * s, 1.6f * s, 0.55f * s), M("Bark"));
                    Sphere(tree, "Canopy", new Vector3(0, 4.2f * s, 0), new Vector3(3.4f * s, 3.0f * s, 3.4f * s), M("Foliage"));
                }
            }
            var flowerMats = new[] { M("Accent"), M("Life"), M("Plaster"), M("Banner") };
            for (int i = 0; i < 70; i++)
            {
                // Behind the character only: flowers in front of the focus plane blur into blobs.
                var p = new Vector3(R(-11f, 11f), 0f, R(charPos.z + 1.2f, 6.5f));
                if (Vector2.Distance(new Vector2(p.x, p.z), new Vector2(charPos.x, charPos.z)) < 3f) continue;
                Sphere(dio, "Flower", p + Vector3.up * 0.12f, Vector3.one * R(0.16f, 0.3f), flowerMats[rng.Next(flowerMats.Length)]);
            }
            Cylinder(dio, "Barrel", new Vector3(charPos.x + 3.2f, 0.55f, charPos.z + 1.5f), new Vector3(0.9f, 0.55f, 0.9f), M("Timber"));
            Box(dio, "Crate", new Vector3(charPos.x + 4.3f, 0.45f, charPos.z + 0.4f), new Vector3(0.9f, 0.9f, 0.9f), M("Timber"));
            Box(dio, "Lantern_Post", new Vector3(charPos.x + 2.3f, 1.3f, charPos.z + 2.6f), new Vector3(0.15f, 2.6f, 0.15f), M("Timber"));
            var lamp = Sphere(dio, "Lantern", new Vector3(charPos.x + 2.3f, 2.7f, charPos.z + 2.6f), Vector3.one * 0.35f, M("Accent"));
            var lampLight = lamp.AddComponent<Light>();
            lampLight.type = LightType.Point;
            lampLight.color = Palette.Fire;
            lampLight.range = 6f;
            lampLight.intensity = 2f;

            // The character preview.
            var preview = new GameObject("CharacterPreview");
            preview.transform.position = charPos;
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Sprite";
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.SetParent(preview.transform, false);
            var r = quad.GetComponent<MeshRenderer>();
            var template = AssetDatabase.LoadAssetAtPath<Material>(HeroSpriteGenerator.MaterialPath);
            r.sharedMaterial = template;
            r.shadowCastingMode = ShadowCastingMode.TwoSided;
            var look = preview.AddComponent<CharacterLook>();
            look.template = template;
            look.target = r;
            look.useSavedAppearance = true;
            var motion = preview.AddComponent<MenuCharacterPreview>();
            motion.quad = r;

            AtmosphereSetup.CreateAmbientMotes();
            Object.FindAnyObjectByType<ProjectFantasy.World.AmbientMotes>().transform.position = charPos + new Vector3(0f, 2f, 3f);

            // UI.
            var menu = new GameObject("MainMenu").AddComponent<MainMenu>();
            menu.preview = look;
            menu.previewMotion = motion;
            menu.mapScene = System.IO.Path.GetFileNameWithoutExtension(ScenePath);
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            EditorSceneManager.SaveScene(scene, MenuScenePath);
            AddToBuildSettings();
            AssetDatabase.SaveAssets();
            return $"Main menu generated: {MenuScenePath} | boxes {boxCount}";
        }
    }
}

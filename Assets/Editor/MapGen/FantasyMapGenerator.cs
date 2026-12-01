using System.Collections.Generic;
using System.Linq;
using ProjectFantasy.Characters;
using ProjectFantasy.World;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ProjectFantasy.EditorTools
{
    // Builds the greybox prototype of the first fantasy map (village + castle) into its own scene.
    // Menu: Project Fantasy > Generate Fantasy Map (Prototype). Re-running replaces the scene.
    public static partial class FantasyMapGenerator
    {
        public const string ScenePath = "Assets/Scenes/Map_Fantasy_Prototype.unity";
        const string MatDir = "Assets/Materials/Palette";
        const string ProfilePath = "Assets/Settings/HD2D_PostProcess.asset";
        const string LightingPath = "Assets/Settings/LS_Map_Fantasy.lighting";

        const float MapHalf = 150f;
        const float StoreyH = 3.5f, WallT = 0.3f, SlabT = 0.3f;
        const float DoorW = 1.8f, DoorH = 2.6f;
        const float StairW = 1.6f, StepRise = 0.25f, StepRun = 0.35f;

        struct Rect2
        {
            public float x0, z0, x1, z1;
            public Rect2(float x0, float z0, float x1, float z1) { this.x0 = x0; this.z0 = z0; this.x1 = x1; this.z1 = z1; }
            public static Rect2 Centered(float cx, float cz, float w, float d) => new Rect2(cx - w / 2, cz - d / 2, cx + w / 2, cz + d / 2);
            public Rect2 Expanded(float m) => new Rect2(x0 - m, z0 - m, x1 + m, z1 + m);
            public bool Contains(float x, float z) => x >= x0 && x <= x1 && z >= z0 && z <= z1;
        }

        struct Opening
        {
            public float pos, width, bottom, top;
            public Opening(float pos, float width, float bottom, float top) { this.pos = pos; this.width = width; this.bottom = bottom; this.top = top; }
        }

        enum RoofKind { Gable, Battlements }

        class Spec
        {
            public string name;
            public float x, z, w, d;
            public int floors = 1;
            public bool cellar;
            public bool stone;
            public RoofKind roof = RoofKind.Gable;
            public Rect2 Footprint => Rect2.Centered(x, z, w, d);
            // Ground in front of a cellar building that is cut away while the target is in the cellar,
            // so the tilted camera can look down into it.
            public Rect2 CellarFrontStrip => new Rect2(x - w / 2f, z - d / 2f - CellarStripDepth, x + w / 2f, z - d / 2f);
        }

        // Deep enough that the camera's view ray through the strip lands on the cellar floor.
        static readonly float CellarStripDepth = StoreyH / Mathf.Tan(38f * Mathf.Deg2Rad) + 0.1f;

        static Dictionary<string, Material> mats;
        static int boxCount;

        [MenuItem("Project Fantasy/Generate Fantasy Map (Prototype)")]
        static void GenerateMenu() => Debug.Log(Generate());

        public static string Generate()
        {
            boxCount = 0;
            CombatSetup.EnsureTextMeshProEssentials();
            PixelTextureGenerator.GenerateAll();
            LoadMaterials();
            AtmosphereSetup.ApplyPostProcessing(ProfilePath);
            CombatSetup.CreateWeapons();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SetupEnvironment();

            var map = new GameObject("Map").transform;
            var specs = BuildingSpecs();
            var footprints = specs.Select(s => s.Footprint).ToList();
            var cellarSpecs = specs.Where(s => s.cellar).ToList();
            var cellarHoles = cellarSpecs.Select(s => s.Footprint).Concat(cellarSpecs.Select(s => s.CellarFrontStrip)).ToList();
            var overlayHoles = footprints.Concat(cellarSpecs.Select(s => s.CellarFrontStrip)).ToList();

            // Terrain with tiers: mountain in the north, canyon in the south-east, a hill in the
            // village; cellars dig into whatever level their building stands on.
            terrainHoles.Clear();
            foreach (var s in cellarSpecs)
            {
                float hy = (s.stone ? CastleY : TerrainHeight(s.x, s.z)) - StoreyH - 0.6f;
                terrainHoles.Add((s.Footprint, hy));
                terrainHoles.Add((s.CellarFrontStrip, hy));
            }
            BuildTerrain(Child(map, "Terrain"));

            // Roads and the market square on the village level (thin overlays, cut around buildings).
            var castleRect = new Rect2(-35f, 45f, 35f, 105f);
            var roads = new List<Rect2>
            {
                new Rect2(-15f, -52f, 15f, -28f),        // market square
                new Rect2(-3f, -28f, 3f, 4f),            // square -> foot of the mountain stairs
                new Rect2(-MapHalf, -43f, -15f, -37f),   // west road
                new Rect2(15f, -43f, 52f, -37f),         // east road to the canyon rim
                new Rect2(44f, -53f, 52f, -28f),         // down to the west canyon stairs
                new Rect2(52f, -33f, 103f, -28f),        // along the rim to the north canyon stairs
                new Rect2(-3f, -MapHalf, 3f, -52f),      // south road
            };
            var roadRoot = Child(map, "Roads");
            int ri = 0;
            foreach (var r in roads)
                SlabWithHoles(roadRoot, "Cobble_" + ri++, r, 0.03f, 0.06f, overlayHoles, M("Cobble"));
            var blockedForNature = BuildPathsAndStairs(Child(map, "Stairs"), roadRoot);

            // Buildings. The castle stands on the mountain plateau.
            var village = Child(map, "Village");
            var castle = Child(map, "Castle");
            castle.localPosition = new Vector3(0f, CastleY, 0f);
            foreach (var s in specs)
                BuildBuilding(s.stone ? castle : village, s);

            var keep = specs.First(s => s.stone);
            SlabWithHoles(castle, "Courtyard", new Rect2(-33f, 47f, 33f, 103f), 0.03f, 0.06f,
                          new List<Rect2> { keep.Footprint, keep.CellarFrontStrip }, M("Cobble"));
            BuildCastleWalls(castle, castleRect);
            BuildMarketProps(village);

            // The colosseum on the canyon floor, and distant peaks for the view from the plateau.
            BuildColosseum(Child(map, "Colosseum"), ColosseumCenter);
            BuildBackdrop(Child(map, "Backdrop"));

            // Nature.
            var blocked = overlayHoles.Select(f => f.Expanded(3f)).ToList();
            blocked.AddRange(roads.Select(r => r.Expanded(2f)));
            blocked.AddRange(blockedForNature);
            blocked.Add(castleRect.Expanded(6f));
            blocked.Add(Rect2.Centered(ColosseumCenter.x, ColosseumCenter.z, 56f, 56f));
            int trees = BuildNature(Child(map, "Nature"), blocked);

            // Invisible map bounds, tall enough for the canyon floor and the plateau.
            var bounds = Child(map, "MapBounds");
            BoundsWall(bounds, "Bound_N", new Vector3(0, 10, MapHalf + 1), new Vector3(MapHalf * 2 + 4, 80, 2));
            BoundsWall(bounds, "Bound_S", new Vector3(0, 10, -MapHalf - 1), new Vector3(MapHalf * 2 + 4, 80, 2));
            BoundsWall(bounds, "Bound_E", new Vector3(MapHalf + 1, 10, 0), new Vector3(2, 80, MapHalf * 2 + 4));
            BoundsWall(bounds, "Bound_W", new Vector3(-MapHalf - 1, 10, 0), new Vector3(2, 80, MapHalf * 2 + 4));

            // NavMesh surface for bots (baked separately).
            var surface = map.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;

            SpawnPlayer(new Vector3(0f, 0.1f, -34f));

            // Combat: loot, training dummies, bots, HUD (outside the NavMesh root).
            var gameplay = new GameObject("Gameplay").transform;
            CombatSetup.PlaceLoot(gameplay);
            float Ground(Spec s) => s.stone ? CastleY : TerrainHeight(s.x, s.z);
            CombatSetup.PlaceBuildingLoot(gameplay, specs.Select(s => (
                new Vector3(s.x, Ground(s) + BaseY(s, 0) + 0.05f, s.z - s.d * 0.2f),
                s.floors > 1 ? new Vector3(s.x, Ground(s) + StoreyH + 0.05f, s.z - s.d * 0.2f) : (Vector3?)null)).ToList());
            CombatSetup.PlaceArenaLoot(gameplay, ColosseumCenter);
            CombatSetup.PlaceDummies(gameplay, key => mats[key]);
            CombatSetup.CreateBotSpawner(15);
            CombatSetup.CreateZone();
            AtmosphereSetup.CreateAmbientMotes();
            CombatSetup.CreateHud();

            EditorSceneManager.SaveScene(scene, ScenePath);
            int navTriangles = BakeNavMesh(surface);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings();
            AssetDatabase.SaveAssets();

            return $"Map generated: {ScenePath} | buildings {specs.Count} | trees {trees} | boxes {boxCount} | navmesh triangles {navTriangles}";
        }

        // Bakes the surface and stores the result next to the scene so it survives reloads.
        static int BakeNavMesh(NavMeshSurface surface)
        {
            const string navPath = "Assets/Scenes/Map_Fantasy_Prototype_NavMesh.asset";
            surface.RemoveData();
            surface.BuildNavMesh();
            if (surface.navMeshData == null) return 0;
            AssetDatabase.DeleteAsset(navPath);
            AssetDatabase.CreateAsset(surface.navMeshData, navPath);
            surface.navMeshData = AssetDatabase.LoadAssetAtPath<NavMeshData>(navPath);
            surface.AddData();
            EditorUtility.SetDirty(surface);
            return NavMesh.CalculateTriangulation().indices.Length / 3;
        }

        // ---------- Layout ----------

        static List<Spec> BuildingSpecs() => new List<Spec>
        {
            // Village around the market square.
            new Spec { name = "House_01", x = -22, z = -25, w = 9, d = 8 },
            new Spec { name = "House_02", x = -22, z = -56, w = 9, d = 8 },
            new Spec { name = "House_03", x = 22, z = -25, w = 10, d = 8 },
            new Spec { name = "House_04_TwoStorey", x = 22, z = -56, w = 12, d = 9, floors = 2 },
            new Spec { name = "House_05_TwoStorey", x = -14, z = -70, w = 12, d = 8, floors = 2 },
            new Spec { name = "Tavern", x = -42, z = -58, w = 15, d = 11, floors = 2, cellar = true },
            new Spec { name = "House_06", x = 40, z = -25, w = 9, d = 8 },
            new Spec { name = "House_07", x = -8, z = -12, w = 8, d = 7 },
            // Outlying farms and hamlets.
            new Spec { name = "Farm_01_TwoStorey", x = 75, z = -20, w = 12, d = 9, floors = 2 },
            new Spec { name = "Farm_02", x = 95, z = 30, w = 9, d = 8 },
            new Spec { name = "Hamlet_01", x = -80, z = -5, w = 10, d = 8 },
            new Spec { name = "Hamlet_02_TwoStorey", x = -95, z = -30, w = 12, d = 9, floors = 2 },
            new Spec { name = "Hamlet_03", x = -70, z = -80, w = 9, d = 8 },
            new Spec { name = "South_01", x = 30, z = -110, w = 10, d = 8 },
            new Spec { name = "South_02_TwoStorey", x = -30, z = -115, w = 12, d = 10, floors = 2 },
            // Castle keep: cellar, ground, upper floor, battlement terrace.
            new Spec { name = "Castle_Keep", x = 0, z = 85, w = 20, d = 16, floors = 2, cellar = true, stone = true, roof = RoofKind.Battlements },
        };

        // ---------- Buildings ----------

        static float BaseY(Spec s, int level) => (level == 0 && !s.cellar) ? 0.05f : level * StoreyH;

        static int StepsBetween(float a, float b) => Mathf.Max(1, Mathf.RoundToInt((b - a) / StepRise));

        // Stairs run along the inside of the north wall, alternating west/east so holes never overlap.
        static Rect2 StairRect(Rect2 inner, int stairIndex, int steps)
        {
            float run = steps * StepRun;
            bool west = stairIndex % 2 == 0;
            float x0 = west ? inner.x0 + 0.4f : inner.x1 - 0.4f - run;
            return new Rect2(x0, inner.z1 - StairW, x0 + run, inner.z1);
        }

        static void BuildBuilding(Transform parent, Spec s)
        {
            var root = new GameObject(s.name);
            root.transform.SetParent(parent, false);
            // Castle buildings sit in the castle's own (raised) parent; everything else stands on the terrain.
            root.transform.localPosition = new Vector3(s.x, s.stone ? 0f : TerrainHeight(s.x, s.z), s.z);
            var building = root.AddComponent<Building>();
            root.AddComponent<Occluder>();

            Material wallM = s.stone ? M("CastleStone") : M("Plaster");
            Material floorM = s.stone ? M("CastleStoneDark") : M("Timber");
            Material trimM = s.stone ? M("CastleStoneDark") : M("Timber");

            float hw = s.w / 2f, hd = s.d / 2f;
            var inner = new Rect2(-hw + WallT, -hd + WallT, hw - WallT, hd - WallT);

            var levels = new List<int>();
            if (s.cellar) levels.Add(-1);
            for (int i = 0; i < s.floors; i++) levels.Add(i);
            if (s.roof == RoofKind.Battlements) levels.Add(s.floors);
            bool hasStairs = levels.Count > 1;

            for (int k = 0; k < levels.Count; k++)
            {
                int level = levels[k];
                float y = BaseY(s, level);
                bool terrace = s.roof == RoofKind.Battlements && level == s.floors;

                var storey = Child(root.transform, level < 0 ? "Storey_Cellar" : terrace ? "Storey_Terrace" : "Storey_" + level);
                var body = Child(storey, "Body");
                var front = Child(storey, "Front");

                // Floor, with a hole above the stair coming up from the storey below.
                var holes = new List<Rect2>();
                if (k > 0) holes.Add(StairRect(inner, k - 1, StepsBetween(BaseY(s, levels[k - 1]), y)));
                SlabWithHoles(body, "Floor", inner, y, SlabT, holes, floorM);

                if (level < 0)
                {
                    // Ground strip in front of the cellar, cut away with the cellar's front walls.
                    float zc = -hd - CellarStripDepth / 2f;
                    Box(front, "FrontGround", new Vector3(0f, -0.5f, zc), new Vector3(s.w, 1f, CellarStripDepth), M("Meadow"));
                    if (s.stone)
                        Box(front, "FrontGround_Cobble", new Vector3(0f, 0f, zc), new Vector3(s.w, 0.06f, CellarStripDepth), M("Cobble"));
                    // Soil at cellar-floor depth under the strip: the steeper view rays at the bottom of
                    // the frame land here instead of in the void once the strip is cut away.
                    Box(body, "Earth", new Vector3(0f, -StoreyH - 0.26f, zc + 0.5f), new Vector3(s.w + 3f, 0.5f, CellarStripDepth + 1f), M("Earth"), false);
                }

                if (!terrace)
                {
                    float wallBase = level * StoreyH;
                    var south = new List<Opening>();
                    var north = new List<Opening>();
                    var west = new List<Opening>();
                    var east = new List<Opening>();

                    if (level == 0)
                    {
                        south.Add(new Opening(s.w / 2f, DoorW, 0f, DoorH));
                        if (!hasStairs && s.w >= 9f) north.Add(new Opening(s.w / 2f, DoorW, 0f, DoorH));
                    }
                    if (level >= 0)
                    {
                        // Ground floor: small windows (stone keep: arrow slits). Upper floors: jumpable.
                        float ww = level == 0 ? (s.stone ? 0.8f : 1.2f) : 1.4f;
                        float wb = level == 0 ? (s.stone ? 1.4f : 1.0f) : 0.6f;
                        float wt = level == 0 ? 2.4f : 2.7f;
                        AddWindows(south, s.w, ww, wb, wt, level == 0);
                        AddWindows(north, s.w, ww, wb, wt, north.Count > 0);
                        AddWindows(west, s.d - 2 * WallT, ww, wb, wt, false);
                        AddWindows(east, s.d - 2 * WallT, ww, wb, wt, false);
                    }

                    WallWithOpenings(front, "Wall_S", new Vector3(-hw, 0, -hd + WallT / 2), Vector3.right, s.w, wallBase, StoreyH, WallT, south, wallM);
                    WallWithOpenings(body, "Wall_N", new Vector3(-hw, 0, hd - WallT / 2), Vector3.right, s.w, wallBase, StoreyH, WallT, north, wallM);
                    WallWithOpenings(body, "Wall_W", new Vector3(-hw + WallT / 2, 0, -hd + WallT), Vector3.forward, s.d - 2 * WallT, wallBase, StoreyH, WallT, west, wallM);
                    WallWithOpenings(body, "Wall_E", new Vector3(hw - WallT / 2, 0, -hd + WallT), Vector3.forward, s.d - 2 * WallT, wallBase, StoreyH, WallT, east, wallM);

                    // Corner posts: front pair cut away with the front wall.
                    float postH = StoreyH;
                    float postY = wallBase + postH / 2f;
                    var postSize = new Vector3(0.45f, postH, 0.45f);
                    Box(front, "Post_SW", new Vector3(-hw, postY, -hd), postSize, trimM);
                    Box(front, "Post_SE", new Vector3(hw, postY, -hd), postSize, trimM);
                    Box(body, "Post_NW", new Vector3(-hw, postY, hd), postSize, trimM);
                    Box(body, "Post_NE", new Vector3(hw, postY, hd), postSize, trimM);

                    // Props so rooms read at character scale.
                    if (level >= 0 && inner.x1 - inner.x0 > 5f)
                    {
                        Box(body, "Prop_Table", new Vector3(inner.x0 + 1.4f, y + 0.4f, inner.z0 + 1.4f), new Vector3(1.6f, 0.8f, 1.0f), M("Timber"));
                        Cylinder(body, "Prop_Barrel", new Vector3(inner.x1 - 0.9f, y + 0.55f, inner.z0 + 0.9f), new Vector3(0.9f, 0.55f, 0.9f), M("Timber"));
                    }
                }
                else
                {
                    // Battlement terrace: parapet with merlons, the south side cut away with the front.
                    BuildParapet(front, body, s, y);
                }

                if (k < levels.Count - 1)
                {
                    float y2 = BaseY(s, levels[k + 1]);
                    int steps = StepsBetween(y, y2);
                    BuildStair(body, StairRect(inner, k, steps), k % 2 == 0, y, y2, steps, floorM);
                }

                building.storeys.Add(new BuildingStorey { baseY = y, root = body.gameObject, frontWalls = front.gameObject });
            }

            if (s.roof == RoofKind.Gable)
                building.roof = BuildGableRoof(root.transform, s, inner, wallM).gameObject;

            float minY = s.cellar ? -StoreyH : 0f;
            float maxY = s.floors * StoreyH + (s.roof == RoofKind.Battlements ? 3f : 0.5f);
            building.boundsCenter = new Vector3(0f, (minY + maxY) / 2f, 0f);
            building.boundsSize = new Vector3(s.w, maxY - minY, s.d);
        }

        static void AddWindows(List<Opening> list, float length, float width, float bottom, float top, bool keepCenterFree)
        {
            int count = Mathf.FloorToInt(length / 4.5f);
            for (int i = 0; i < count; i++)
            {
                float pos = length * (i + 1) / (count + 1);
                if (keepCenterFree && Mathf.Abs(pos - length / 2f) < DoorW / 2f + width / 2f + 0.6f) continue;
                bool clash = list.Any(o => Mathf.Abs(o.pos - pos) < (o.width + width) / 2f + 0.4f);
                if (!clash) list.Add(new Opening(pos, width, bottom, top));
            }
        }

        static void BuildStair(Transform parent, Rect2 r, bool ascendEast, float y0, float y1, int steps, Material m)
        {
            float rise = (y1 - y0) / steps;
            float run = (r.x1 - r.x0) / steps;
            float zc = (r.z0 + r.z1) / 2f;
            for (int i = 0; i < steps; i++)
            {
                float top = y0 + (i + 1) * rise;
                float bottom = y0 - 0.02f;
                float xc = ascendEast ? r.x0 + (i + 0.5f) * run : r.x1 - (i + 0.5f) * run;
                Box(parent, "Step_" + i, new Vector3(xc, (top + bottom) / 2f, zc), new Vector3(run, top - bottom, StairW), m);
            }
        }

        static Transform BuildGableRoof(Transform building, Spec s, Rect2 inner, Material wallM)
        {
            var roof = Child(building, "Roof");
            float top = s.floors * StoreyH;
            float hd = s.d / 2f;
            float angle = 32f;
            float tan = Mathf.Tan(angle * Mathf.Deg2Rad);
            float half = hd + 0.6f;
            float ridge = top + hd * tan;
            float slabLen = half / Mathf.Cos(angle * Mathf.Deg2Rad);
            float centerY = ridge - (half / 2f) * tan;

            // Attic floor closes the top storey.
            SlabWithHoles(roof, "Attic", inner, top + SlabT, SlabT, new List<Rect2>(), M("Timber"));

            var south = Box(roof, "Roof_S", new Vector3(0, centerY, -half / 2f), new Vector3(s.w + 0.8f, 0.25f, slabLen), M("RoofTerracotta"));
            south.transform.localRotation = Quaternion.Euler(-angle, 0, 0);
            var north = Box(roof, "Roof_N", new Vector3(0, centerY, half / 2f), new Vector3(s.w + 0.8f, 0.25f, slabLen), M("RoofTerracotta"));
            north.transform.localRotation = Quaternion.Euler(angle, 0, 0);

            // Stepped gable ends; each tier is as wide as the roof at its top, so none pokes through.
            const int tiers = 4;
            float gableH = hd * tan;
            for (int i = 0; i < tiers - 1; i++)
            {
                float h = gableH / tiers;
                float y = top + h * (i + 0.5f);
                float width = s.d * (1f - (i + 1f) / tiers);
                Box(roof, "Gable_W_" + i, new Vector3(-s.w / 2f + WallT / 2f, y, 0), new Vector3(WallT, h, width), wallM);
                Box(roof, "Gable_E_" + i, new Vector3(s.w / 2f - WallT / 2f, y, 0), new Vector3(WallT, h, width), wallM);
            }
            return roof;
        }

        static void BuildParapet(Transform front, Transform body, Spec s, float y)
        {
            float hw = s.w / 2f, hd = s.d / 2f;
            float h = 1.0f;
            var stone = M("CastleStone");
            Box(front, "Parapet_S", new Vector3(0, y + h / 2f, -hd + WallT / 2f), new Vector3(s.w, h, WallT), stone);
            Box(body, "Parapet_N", new Vector3(0, y + h / 2f, hd - WallT / 2f), new Vector3(s.w, h, WallT), stone);
            Box(body, "Parapet_W", new Vector3(-hw + WallT / 2f, y + h / 2f, 0), new Vector3(WallT, h, s.d - 2 * WallT), stone);
            Box(body, "Parapet_E", new Vector3(hw - WallT / 2f, y + h / 2f, 0), new Vector3(WallT, h, s.d - 2 * WallT), stone);
            Merlons(front, new Vector3(-hw, y + h, -hd + WallT / 2f), Vector3.right, s.w, WallT + 0.1f, stone);
            Merlons(body, new Vector3(-hw, y + h, hd - WallT / 2f), Vector3.right, s.w, WallT + 0.1f, stone);
            Merlons(body, new Vector3(-hw + WallT / 2f, y + h, -hd), Vector3.forward, s.d, WallT + 0.1f, stone);
            Merlons(body, new Vector3(hw - WallT / 2f, y + h, -hd), Vector3.forward, s.d, WallT + 0.1f, stone);
        }

        static void Merlons(Transform parent, Vector3 start, Vector3 dir, float length, float thickness, Material m)
        {
            const float spacing = 1.6f, size = 0.7f, height = 0.7f;
            int count = Mathf.FloorToInt(length / spacing);
            float offset = (length - (count - 1) * spacing) / 2f;
            bool alongX = Mathf.Abs(dir.x) > 0.5f;
            for (int i = 0; i < count; i++)
            {
                var c = start + dir * (offset + i * spacing) + Vector3.up * (height / 2f);
                var sz = alongX ? new Vector3(size, height, thickness) : new Vector3(thickness, height, size);
                Box(parent, "Merlon_" + i, c, sz, m);
            }
        }

        // ---------- Castle ----------

        static void BuildCastleWalls(Transform castle, Rect2 r)
        {
            var walls = Child(castle, "CurtainWalls");
            var stone = M("CastleStone");
            const float t = 2f, h = 7f;
            float w = r.x1 - r.x0, d = r.z1 - r.z0;
            var gate = new List<Opening> { new Opening(w / 2f, 6f, 0f, 5f) };

            // Each side is its own occluder, so only the side between camera and player fades.
            Transform Side(string name) { var s = Child(walls, name); s.gameObject.AddComponent<Occluder>(); return s; }
            var south = Side("South");
            var north = Side("North");
            var west = Side("West");
            var east = Side("East");

            WallWithOpenings(south, "Wall_S", new Vector3(r.x0, 0, r.z0 + t / 2f), Vector3.right, w, 0f, h, t, gate, stone);
            WallWithOpenings(north, "Wall_N", new Vector3(r.x0, 0, r.z1 - t / 2f), Vector3.right, w, 0f, h, t, new List<Opening>(), stone);
            WallWithOpenings(west, "Wall_W", new Vector3(r.x0 + t / 2f, 0, r.z0 + t), Vector3.forward, d - 2 * t, 0f, h, t, new List<Opening>(), stone);
            WallWithOpenings(east, "Wall_E", new Vector3(r.x1 - t / 2f, 0, r.z0 + t), Vector3.forward, d - 2 * t, 0f, h, t, new List<Opening>(), stone);

            Merlons(south, new Vector3(r.x0, h, r.z0 + 0.3f), Vector3.right, w, 0.6f, stone);
            Merlons(north, new Vector3(r.x0, h, r.z1 - 0.3f), Vector3.right, w, 0.6f, stone);
            Merlons(west, new Vector3(r.x0 + 0.3f, h, r.z0), Vector3.forward, d, 0.6f, stone);
            Merlons(east, new Vector3(r.x1 - 0.3f, h, r.z0), Vector3.forward, d, 0.6f, stone);
            walls = south; // gate banners below belong to the south side

            var towers = Child(castle, "Towers");
            var corners = new[] { new Vector2(r.x0, r.z0), new Vector2(r.x1, r.z0), new Vector2(r.x0, r.z1), new Vector2(r.x1, r.z1) };
            int i = 0;
            foreach (var c in corners)
            {
                var tower = Child(towers, "Tower_" + i++);
                tower.gameObject.AddComponent<Occluder>();
                Box(tower, "Body", new Vector3(c.x, 5f, c.y), new Vector3(8f, 10f, 8f), stone);
                Merlons(tower, new Vector3(c.x - 4f, 10f, c.y - 3.7f), Vector3.right, 8f, 0.6f, stone);
                Merlons(tower, new Vector3(c.x - 4f, 10f, c.y + 3.7f), Vector3.right, 8f, 0.6f, stone);
            }

            // Gold banners either side of the gate (accent).
            Box(walls, "Banner_W", new Vector3(-4.2f, 4.2f, r.z0 - 0.1f), new Vector3(1.4f, 3.2f, 0.12f), M("Accent"), false);
            Box(walls, "Banner_E", new Vector3(4.2f, 4.2f, r.z0 - 0.1f), new Vector3(1.4f, 3.2f, 0.12f), M("Accent"), false);
        }

        static void BuildMarketProps(Transform village)
        {
            var market = Child(village, "Market");
            Cylinder(market, "Well", new Vector3(0, 0.5f, -40f), new Vector3(2.6f, 0.5f, 2.6f), M("CastleStone"));
            Box(market, "Well_Roof", new Vector3(0, 3.2f, -40f), new Vector3(3.2f, 0.25f, 3.2f), M("RoofTerracotta"), false);
            Box(market, "Well_Post_W", new Vector3(-1.1f, 1.8f, -40f), new Vector3(0.25f, 2.6f, 0.25f), M("Timber"));
            Box(market, "Well_Post_E", new Vector3(1.1f, 1.8f, -40f), new Vector3(0.25f, 2.6f, 0.25f), M("Timber"));
            var stalls = new[] { new Vector3(-9, 0, -32), new Vector3(9, 0, -32), new Vector3(-9, 0, -48), new Vector3(9, 0, -48) };
            int i = 0;
            foreach (var p in stalls)
            {
                var stall = Child(market, "Stall_" + i++);
                Box(stall, "Counter", p + new Vector3(0, 0.5f, 0), new Vector3(3f, 1f, 1.4f), M("Timber"));
                Box(stall, "Awning", p + new Vector3(0, 2.6f, 0), new Vector3(3.4f, 0.15f, 2f), i % 2 == 0 ? M("Accent") : M("RoofTerracotta"), false);
                Box(stall, "Pole_L", p + new Vector3(-1.5f, 1.3f, 0.6f), new Vector3(0.15f, 2.6f, 0.15f), M("Timber"));
                Box(stall, "Pole_R", p + new Vector3(1.5f, 1.3f, 0.6f), new Vector3(0.15f, 2.6f, 0.15f), M("Timber"));
            }
        }

        // ---------- Nature ----------

        static int BuildNature(Transform parent, List<Rect2> blocked)
        {
            var rng = new System.Random(1234);
            float Rand(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var trees = Child(parent, "Trees");
            var rocks = Child(parent, "Rocks");
            int placed = 0;
            for (int attempt = 0; attempt < 3000 && placed < 300; attempt++)
            {
                float x = Rand(-MapHalf + 4, MapHalf - 4), z = Rand(-MapHalf + 4, MapHalf - 4);
                if (blocked.Any(b => b.Contains(x, z))) continue;
                if (!FlatAround(x, z, 2.5f, out float y)) continue;   // not on a cliff edge
                bool canyon = InCanyon(x, z);
                bool forest = (z > 15f && Mathf.Abs(x) > 45f) || z < -125f || x < -125f || y >= 4f;
                if (rng.NextDouble() > (canyon ? 0.08 : forest ? 0.9 : 0.25)) continue;

                float s = Rand(0.8f, 1.3f);
                var tree = Child(trees, "Tree_" + placed);
                tree.localPosition = new Vector3(x, y, z);
                tree.gameObject.AddComponent<Occluder>();
                if (rng.NextDouble() < 0.45)
                {
                    // Slim cypress: a tall stack of foliage.
                    Cylinder(tree, "Trunk", new Vector3(0, 0.8f * s, 0), new Vector3(0.45f * s, 0.8f * s, 0.45f * s), M("Bark"));
                    Sphere(tree, "Canopy", new Vector3(0, 3.6f * s, 0), new Vector3(2.4f * s, 5.2f * s, 2.4f * s), M("Foliage"));
                    Sphere(tree, "Canopy_Top", new Vector3(0, 6.2f * s, 0), new Vector3(1.4f * s, 2.6f * s, 1.4f * s), M("Foliage"));
                }
                else
                {
                    Cylinder(tree, "Trunk", new Vector3(0, 1.6f * s, 0), new Vector3(0.55f * s, 1.6f * s, 0.55f * s), M("Bark"));
                    Sphere(tree, "Canopy", new Vector3(0, 4.2f * s, 0), new Vector3(3.4f * s, 3.0f * s, 3.4f * s), M("Foliage"));
                    Sphere(tree, "Canopy_Top", new Vector3(0.3f * s, 5.6f * s, -0.2f * s), new Vector3(2.2f * s, 2.0f * s, 2.2f * s), M("Foliage"));
                }
                placed++;
            }
            int rockCount = 0;
            for (int attempt = 0; attempt < 900 && rockCount < 80; attempt++)
            {
                float x = Rand(-MapHalf + 4, MapHalf - 4), z = Rand(-MapHalf + 4, MapHalf - 4);
                if (blocked.Any(b => b.Contains(x, z))) continue;
                if (!FlatAround(x, z, 1.5f, out float y)) continue;
                float s = Rand(0.6f, InCanyon(x, z) ? 2.6f : 1.8f);
                var rock = Box(rocks, "Rock_" + rockCount++, new Vector3(x, y + 0.35f * s, z), new Vector3(1.4f * s, 0.9f * s, 1.1f * s),
                               InCanyon(x, z) ? M("CanyonRock") : M("Cliff"));
                rock.transform.localRotation = Quaternion.Euler(Rand(-8, 8), Rand(0, 360), Rand(-8, 8));
            }
            return placed;
        }

        // ---------- Scene setup ----------

        static void SetupEnvironment()
        {
            var lighting = AssetDatabase.LoadAssetAtPath<LightingSettings>(LightingPath);
            if (lighting == null)
            {
                lighting = new LightingSettings { bakedGI = false, realtimeGI = false };
                AssetDatabase.CreateAsset(lighting, LightingPath);
            }
            Lightmapping.lightingSettings = lighting;

            var sunGo = new GameObject("Sun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = Palette.SunLight;
            sun.intensity = 1.6f;
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
            RenderSettings.sun = sun;
            RenderSettings.skybox = null;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Palette.Sky * 0.75f;
            RenderSettings.ambientEquatorColor = Palette.Haze * 0.55f;
            RenderSettings.ambientGroundColor = Palette.MeadowDark * 0.45f;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Palette.Haze;
            RenderSettings.fogStartDistance = 45f;
            RenderSettings.fogEndDistance = 170f;

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            camGo.AddComponent<AudioListener>();
            cam.fieldOfView = 30f;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 400f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Palette.Sky;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            camGo.AddComponent<HD2DCameraFollow>();
            camGo.AddComponent<OcclusionFader>();
            camGo.AddComponent<PixelFilter>();

            var volGo = new GameObject("HD2D Global Volume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 1f;
            vol.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
        }
        // The local player: same build as every bot (CombatantFactory), plus the camera target.
        static GameObject SpawnPlayer(Vector3 feet)
        {
            var heroMat = AssetDatabase.LoadAssetAtPath<Material>(HeroSpriteGenerator.MaterialPathFor(""));
            if (heroMat == null)
            {
                HeroSpriteGenerator.Generate();
                heroMat = AssetDatabase.LoadAssetAtPath<Material>(HeroSpriteGenerator.MaterialPathFor(""));
            }
            var player = ProjectFantasy.Combat.CombatantFactory.Create("Du", feet, heroMat, true);

            var cam = Object.FindAnyObjectByType<HD2DCameraFollow>();
            if (cam != null)
            {
                cam.transform.position = feet + Vector3.up * cam.focusHeight + cam.offset;
                cam.transform.rotation = Quaternion.Euler(cam.pitch, 0, 0);
            }
            return player;
        }

        static void AddToBuildSettings()
        {
            // Main menu first (the game starts there), then the map; keep any other scenes after them.
            var list = EditorBuildSettings.scenes.Where(x => x.path != ScenePath && x.path != MenuScenePath).ToList();
            if (System.IO.File.Exists(ScenePath)) list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            if (System.IO.File.Exists(MenuScenePath)) list.Insert(0, new EditorBuildSettingsScene(MenuScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        // ---------- Materials ----------

        static Material M(string key) => mats[key];

        static void LoadMaterials()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
            if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets/Materials", "Palette");
            mats = new Dictionary<string, Material>();
            Add("Meadow", Palette.Meadow);
            Add("Cobble", Palette.Cobble);
            Add("Earth", Palette.Earth);
            Add("Plaster", Palette.Plaster);
            Add("Timber", Palette.Timber);
            Add("CastleStone", Palette.CastleStone);
            Add("CastleStoneDark", Palette.CastleStoneDark);
            Add("RoofTerracotta", Palette.RoofTerracotta);
            Add("Foliage", Palette.Foliage);
            Add("Bark", Palette.Bark);
            Add("CharacterPrimary", Palette.CharacterPrimary, 0.3f);
            Add("Accent", Palette.Accent, 0.3f);
            Add("Straw", Palette.Straw);
            Add("Life", Palette.Life);
            Add("Cliff", Palette.Cliff);
            Add("CanyonRock", Palette.CanyonRock);
            Add("Sand", Palette.Sand);
            Add("Banner", Palette.TunicRed);
            Add("BannerGreen", Palette.TunicGreen);
            BuildFadeLibrary();
        }

        // Transparent twin of every palette material, collected in Resources/FadeMaterials.asset.
        static void BuildFadeLibrary()
        {
            const string fadedDir = MatDir + "/Faded";
            const string libPath = "Assets/Resources/" + FadeMaterialLibrary.ResourcePath + ".asset";
            if (!AssetDatabase.IsValidFolder(fadedDir)) AssetDatabase.CreateFolder(MatDir, "Faded");
            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");

            var lib = AssetDatabase.LoadAssetAtPath<FadeMaterialLibrary>(libPath);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<FadeMaterialLibrary>();
                AssetDatabase.CreateAsset(lib, libPath);
            }
            lib.opaque.Clear();
            lib.faded.Clear();

            foreach (var kv in mats)
            {
                if (kv.Key == "Meadow" || kv.Key == "Cobble" || kv.Key == "Earth") continue; // ground never fades
                string path = $"{fadedDir}/M_{kv.Key}_Faded.mat";
                var f = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (f == null)
                {
                    f = new Material(kv.Value);
                    AssetDatabase.CreateAsset(f, path);
                }
                f.CopyPropertiesFromMaterial(kv.Value);
                // URP Lit, transparent with alpha blending; depth write keeps each piece's own
                // faces sorted so a faded house reads as one ghosted shape.
                f.SetFloat("_Surface", 1f);
                f.SetFloat("_Blend", 0f);
                f.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                f.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                f.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
                f.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                f.SetFloat("_ZWrite", 1f);
                f.SetOverrideTag("RenderType", "Transparent");
                f.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                f.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                f.DisableKeyword("_ALPHATEST_ON");
                f.renderQueue = (int)RenderQueue.Transparent;
                var c = kv.Value.color;
                c.a = 0.28f;
                f.color = c;
                EditorUtility.SetDirty(f);
                lib.opaque.Add(kv.Value);
                lib.faded.Add(f);
            }
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
        }

        static void Add(string key, Color color, float smoothness = 0.1f)
        {
            string path = $"{MatDir}/M_{key}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(GraphicsSettings.currentRenderPipeline.defaultMaterial);
                AssetDatabase.CreateAsset(m, path);
            }
            // Pixel-art texture if one exists for this palette entry; the texture carries the color.
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(PixelTextureGenerator.PathFor(key));
            m.SetTexture("_BaseMap", tex);
            m.color = tex != null ? Color.white : color;
            // Spheres and cylinders keep their own UVs, so give the textures used on them a tiling.
            Vector2 tiling = key == "Foliage" ? new Vector2(3f, 2f) : key == "Bark" ? new Vector2(1f, 2f) : Vector2.one;
            m.SetTextureScale("_BaseMap", tiling);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(m);
            mats[key] = m;
        }

        // ---------- Geometry helpers ----------

        static Transform Child(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        static GameObject Box(Transform parent, string name, Vector3 localCenter, Vector3 size, Material m, bool collider = true)
            => Primitive(PrimitiveType.Cube, parent, name, localCenter, size, m, collider);

        static GameObject Cylinder(Transform parent, string name, Vector3 localCenter, Vector3 scale, Material m)
            => Primitive(PrimitiveType.Cylinder, parent, name, localCenter, scale, m, true);

        static GameObject Sphere(Transform parent, string name, Vector3 localCenter, Vector3 scale, Material m)
            => Primitive(PrimitiveType.Sphere, parent, name, localCenter, scale, m, false);

        static GameObject Primitive(PrimitiveType type, Transform parent, string name, Vector3 localCenter, Vector3 size, Material m, bool collider)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localCenter;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = m;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            if (type == PrimitiveType.Cube) go.GetComponent<MeshFilter>().sharedMesh = WorldUvBox(go.transform);
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            boxCount++;
            return go;
        }

        // Unit cube whose UVs come from world space (axis-aligned boxes) or from its scaled local
        // space (rotated boxes), so pixel textures keep the same density on every block and line
        // up across neighbouring wall, floor and road pieces instead of stretching per object.
        static Mesh WorldUvBox(Transform t)
        {
            var verts = new List<Vector3>(24);
            var normals = new List<Vector3>(24);
            var uvs = new List<Vector2>(24);
            var tris = new List<int>(36);
            bool aligned = Quaternion.Angle(t.rotation, Quaternion.identity) < 0.01f;
            Vector3 scale = t.lossyScale;
            float k = 1f / PixelTextureGenerator.MetersPerTile;

            void Face(Vector3 n, Vector3 u, Vector3 v)
            {
                int start = verts.Count;
                Vector3[] corners =
                {
                    (n - u - v) * 0.5f, (n + u - v) * 0.5f, (n + u + v) * 0.5f, (n - u + v) * 0.5f
                };
                foreach (var c in corners)
                {
                    verts.Add(c);
                    normals.Add(n);
                    Vector3 p = aligned ? t.TransformPoint(c) : Vector3.Scale(c, scale);
                    Vector3 wn = aligned ? n : n; // projection axis (world for aligned, local otherwise)
                    Vector2 uv = Mathf.Abs(wn.y) > 0.5f ? new Vector2(p.x, p.z)
                               : Mathf.Abs(wn.x) > 0.5f ? new Vector2(p.z * -Mathf.Sign(wn.x), p.y)
                               : new Vector2(p.x * Mathf.Sign(wn.z), p.y);
                    uvs.Add(uv * k);
                }
                tris.AddRange(new[] { start, start + 2, start + 1, start, start + 3, start + 2 });
            }

            Face(Vector3.right, Vector3.forward, Vector3.up);
            Face(Vector3.left, Vector3.back, Vector3.up);
            Face(Vector3.up, Vector3.right, Vector3.forward);
            Face(Vector3.down, Vector3.right, Vector3.back);
            Face(Vector3.forward, Vector3.left, Vector3.up);
            Face(Vector3.back, Vector3.right, Vector3.up);

            var mesh = new Mesh { name = "PixelBox" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        static void BoundsWall(Transform parent, string name, Vector3 center, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.AddComponent<BoxCollider>().size = size;
        }

        // Splits outer minus holes into axis-aligned rectangles (sweep over z bands).
        static List<Rect2> Subtract(Rect2 outer, List<Rect2> holes)
        {
            var zs = new List<float> { outer.z0, outer.z1 };
            foreach (var h in holes)
            {
                zs.Add(Mathf.Clamp(h.z0, outer.z0, outer.z1));
                zs.Add(Mathf.Clamp(h.z1, outer.z0, outer.z1));
            }
            zs = zs.Distinct().OrderBy(z => z).ToList();

            var result = new List<Rect2>();
            for (int i = 0; i < zs.Count - 1; i++)
            {
                float za = zs[i], zb = zs[i + 1];
                if (zb - za < 0.001f) continue;
                float zm = (za + zb) / 2f;
                var cuts = holes.Where(h => h.z0 < zm && h.z1 > zm && h.x1 > outer.x0 && h.x0 < outer.x1)
                                .OrderBy(h => h.x0).ToList();
                float x = outer.x0;
                foreach (var c in cuts)
                {
                    if (c.x0 > x) result.Add(new Rect2(x, za, Mathf.Min(c.x0, outer.x1), zb));
                    x = Mathf.Max(x, c.x1);
                }
                if (x < outer.x1) result.Add(new Rect2(x, za, outer.x1, zb));
            }
            return result;
        }

        static void SlabWithHoles(Transform parent, string name, Rect2 outer, float topY, float thickness, List<Rect2> holes, Material m)
        {
            int i = 0;
            foreach (var r in Subtract(outer, holes))
            {
                if (r.x1 - r.x0 < 0.02f || r.z1 - r.z0 < 0.02f) continue;
                Box(parent, name + "_" + i++,
                    new Vector3((r.x0 + r.x1) / 2f, topY - thickness / 2f, (r.z0 + r.z1) / 2f),
                    new Vector3(r.x1 - r.x0, thickness, r.z1 - r.z0), m);
            }
        }

        // A straight wall along +X or +Z from start (its centerline), with rectangular openings.
        static void WallWithOpenings(Transform parent, string name, Vector3 start, Vector3 dir, float length,
                                     float baseY, float height, float thickness, List<Opening> openings, Material m)
        {
            bool alongX = Mathf.Abs(dir.x) > 0.5f;
            int n = 0;
            void Piece(float u0, float u1, float v0, float v1)
            {
                if (u1 - u0 < 0.05f || v1 - v0 < 0.05f) return;
                var c = start + dir * ((u0 + u1) / 2f) + Vector3.up * (baseY + (v0 + v1) / 2f);
                var size = alongX ? new Vector3(u1 - u0, v1 - v0, thickness) : new Vector3(thickness, v1 - v0, u1 - u0);
                Box(parent, name + "_" + n++, c, size, m);
            }

            float cursor = 0f;
            foreach (var o in openings.OrderBy(o => o.pos))
            {
                float a = Mathf.Max(o.pos - o.width / 2f, cursor), b = Mathf.Min(o.pos + o.width / 2f, length);
                Piece(cursor, a, 0f, height);
                Piece(a, b, 0f, o.bottom);
                Piece(a, b, o.top, height);
                cursor = Mathf.Max(cursor, b);
            }
            Piece(cursor, length, 0f, height);
        }
    }
}

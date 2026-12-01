using System.Collections.Generic;
using System.Linq;
using ProjectFantasy.World;
using UnityEngine;

namespace ProjectFantasy.EditorTools
{
    // Terrain with height tiers (HD-2D dioramas are built from flat terraces and sheer cliffs),
    // the stair chains between them, the colosseum in the canyon and the distant backdrop.
    public static partial class FantasyMapGenerator
    {
        public const float CastleY = 16f;
        static readonly Vector3 ColosseumCenter = new Vector3(100f, -14f, -95f);
        const float TerrainExtent = 178f;   // a little past the map edge so the camera never sees a void
        const float TerrainBottom = -20f;
        const float StairRise = 0.29f;

        static readonly List<(Rect2 rect, float height)> terrainHoles = new List<(Rect2, float)>();

        // Plateaus in paint order: later entries win where they overlap.
        static readonly (Rect2 rect, float height)[] Plateaus =
        {
            // Mountain in the north, rising in 4 m terraces to the castle plateau.
            (new Rect2(-110f, 10f, 110f, 200f), 4f),
            (new Rect2(-85f, 22f, 85f, 200f), 8f),
            (new Rect2(-62f, 32f, 62f, 200f), 12f),
            (new Rect2(-45f, 40f, 45f, 200f), CastleY),
            // A low hill on the west side of the village.
            (new Rect2(-60f, -30f, -35f, -12f), 2f),
            // Canyon in the south-east, open to the map edges so the camera never looks into a wall.
            (new Rect2(52f, -200f, 200f, -34f), -4f),
            (new Rect2(58f, -200f, 200f, -40f), -8f),
            (new Rect2(64f, -200f, 200f, -46f), -14f),
        };

        static bool InCanyon(float x, float z) => x > 50f && z < -32f;

        // Walkable ground height at a point (terrain only, ignoring cellar holes).
        static float TerrainHeight(float x, float z)
        {
            float h = 0f;
            foreach (var p in Plateaus)
                if (x >= p.rect.x0 && x < p.rect.x1 && z >= p.rect.z0 && z < p.rect.z1) h = p.height;
            return h;
        }

        static float HeightWithHoles(float x, float z)
        {
            float h = TerrainHeight(x, z);
            foreach (var hole in terrainHoles)
                if (x >= hole.rect.x0 && x < hole.rect.x1 && z >= hole.rect.z0 && z < hole.rect.z1) h = hole.height;
            return h;
        }

        static bool FlatAround(float x, float z, float r, out float y)
        {
            y = TerrainHeight(x, z);
            return Mathf.Approximately(TerrainHeight(x - r, z - r), y) && Mathf.Approximately(TerrainHeight(x + r, z - r), y) &&
                   Mathf.Approximately(TerrainHeight(x - r, z + r), y) && Mathf.Approximately(TerrainHeight(x + r, z + r), y);
        }

        // ---------- Terrain columns ----------

        // Splits the terrain into an irregular grid along every plateau and hole edge, then merges
        // equal-height cells into as few columns as possible.
        static void BuildTerrain(Transform parent)
        {
            var xs = new List<float> { -TerrainExtent, TerrainExtent };
            var zs = new List<float> { -TerrainExtent, TerrainExtent };
            foreach (var r in Plateaus.Select(p => p.rect).Concat(terrainHoles.Select(h => h.rect)))
            {
                xs.Add(r.x0); xs.Add(r.x1); zs.Add(r.z0); zs.Add(r.z1);
            }
            xs = xs.Select(v => Mathf.Clamp(v, -TerrainExtent, TerrainExtent)).Distinct().OrderBy(v => v).ToList();
            zs = zs.Select(v => Mathf.Clamp(v, -TerrainExtent, TerrainExtent)).Distinct().OrderBy(v => v).ToList();

            // Row strips: (x0, x1, height) per z band.
            var open = new Dictionary<(float, float, float), (float z0, float z1)>();
            var result = new List<(Rect2 r, float h)>();
            for (int j = 0; j < zs.Count - 1; j++)
            {
                float za = zs[j], zb = zs[j + 1], zm = (za + zb) / 2f;
                var strips = new List<(float x0, float x1, float h)>();
                for (int i = 0; i < xs.Count - 1; i++)
                {
                    float h = HeightWithHoles((xs[i] + xs[i + 1]) / 2f, zm);
                    if (strips.Count > 0 && Mathf.Approximately(strips[strips.Count - 1].h, h))
                        strips[strips.Count - 1] = (strips[strips.Count - 1].x0, xs[i + 1], h);
                    else strips.Add((xs[i], xs[i + 1], h));
                }
                var keys = new HashSet<(float, float, float)>(strips.Select(s => (s.x0, s.x1, s.h)));
                foreach (var k in open.Keys.ToList())
                    if (!keys.Contains(k)) { result.Add((new Rect2(k.Item1, open[k].z0, k.Item2, open[k].z1), k.Item3)); open.Remove(k); }
                foreach (var s in strips)
                {
                    var k = (s.x0, s.x1, s.h);
                    open[k] = open.TryGetValue(k, out var span) ? (span.z0, zb) : (za, zb);
                }
            }
            foreach (var k in open) result.Add((new Rect2(k.Key.Item1, k.Value.z0, k.Key.Item2, k.Value.z1), k.Key.Item3));

            int n = 0;
            foreach (var (r, h) in result)
            {
                float cx = (r.x0 + r.x1) / 2f, cz = (r.z0 + r.z1) / 2f;
                bool hole = terrainHoles.Any(t => t.rect.Contains(cx, cz)) && h < TerrainHeight(cx, cz) - 0.01f;
                bool canyon = InCanyon(cx, cz);
                Material top = hole ? M("Earth") : canyon ? M("Sand") : M("Meadow");
                Material side = hole ? M("Earth") : canyon ? M("CanyonRock") : M("Cliff");
                TerrainColumn(parent, "Terrain_" + n++, r, h, TerrainBottom, top, side);
            }
        }

        // One box from `bottom` to `top`: top face in the top material, sides in the cliff material
        // with the texture anchored to the top edge so every cliff starts with its grassy lip.
        static GameObject TerrainColumn(Transform parent, string name, Rect2 r, float top, float bottom, Material topMat, Material sideMat)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var sideTris = new List<int>();
            var topTris = new List<int>();
            float k = 1f / PixelTextureGenerator.MetersPerTile;
            const float cliffTile = 4f; // cliff textures are 2 m wide, 4 m tall

            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nrm, bool isTop)
            {
                int s = verts.Count;
                foreach (var p in new[] { a, b, c, d })
                {
                    verts.Add(p);
                    normals.Add(nrm);
                    if (Mathf.Abs(nrm.y) > 0.5f) uvs.Add(new Vector2(p.x, p.z) * k);
                    else
                    {
                        float u = Mathf.Abs(nrm.x) > 0.5f ? p.z * -Mathf.Sign(nrm.x) : p.x * Mathf.Sign(nrm.z);
                        uvs.Add(new Vector2(u * k, (top - p.y) / cliffTile));
                    }
                }
                var list = isTop ? topTris : sideTris;
                list.AddRange(new[] { s, s + 2, s + 1, s, s + 3, s + 2 });
            }

            float x0 = r.x0, x1 = r.x1, z0 = r.z0, z1 = r.z1;
            // Corners ordered so each face winds clockwise seen from outside.
            Quad(new Vector3(x0, top, z0), new Vector3(x1, top, z0), new Vector3(x1, top, z1), new Vector3(x0, top, z1), Vector3.up, true);
            Quad(new Vector3(x0, bottom, z1), new Vector3(x1, bottom, z1), new Vector3(x1, bottom, z0), new Vector3(x0, bottom, z0), Vector3.down, false);
            Quad(new Vector3(x0, top, z0), new Vector3(x0, bottom, z0), new Vector3(x1, bottom, z0), new Vector3(x1, top, z0), Vector3.back, false);
            Quad(new Vector3(x1, top, z1), new Vector3(x1, bottom, z1), new Vector3(x0, bottom, z1), new Vector3(x0, top, z1), Vector3.forward, false);
            Quad(new Vector3(x0, top, z1), new Vector3(x0, bottom, z1), new Vector3(x0, bottom, z0), new Vector3(x0, top, z0), Vector3.left, false);
            Quad(new Vector3(x1, top, z0), new Vector3(x1, bottom, z0), new Vector3(x1, bottom, z1), new Vector3(x1, top, z1), Vector3.right, false);

            var mesh = new Mesh { name = "TerrainColumn" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(sideTris, 0);
            mesh.SetTriangles(topTris, 1);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            FixWinding(mesh);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterials = new[] { sideMat, topMat };
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3((x0 + x1) / 2f, (top + bottom) / 2f, (z0 + z1) / 2f);
            col.size = new Vector3(x1 - x0, top - bottom, z1 - z0);
            UnityEditor.GameObjectUtility.SetStaticEditorFlags(go, UnityEditor.StaticEditorFlags.BatchingStatic);
            boxCount++;
            return go;
        }

        // Flips any triangle whose winding disagrees with its vertex normals (keeps the quad
        // corner lists above readable instead of hand-tuned per face).
        static void FixWinding(Mesh mesh)
        {
            var v = mesh.vertices;
            var nrm = mesh.normals;
            for (int sm = 0; sm < mesh.subMeshCount; sm++)
            {
                var t = mesh.GetTriangles(sm);
                for (int i = 0; i < t.Length; i += 3)
                {
                    var face = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                    // Unity's front faces (clockwise seen from the front in its left-handed space) have
                    // cross(b - a, c - a) pointing along the normal, as in the built-in Quad mesh.
                    if (Vector3.Dot(face, nrm[t[i]]) < 0f) { (t[i + 1], t[i + 2]) = (t[i + 2], t[i + 1]); }
                }
                mesh.SetTriangles(t, sm);
            }
        }

        // ---------- Stairs ----------

        // Solid stone stairs along the x or z axis, rising from yLow at `from` to yHigh at `to`,
        // `width` across, with low curbs on both sides. Returns its footprint.
        static Rect2 Stairs(Transform parent, string name, bool alongZ, float from, float to, float cross, float width, float yLow, float yHigh)
        {
            var root = Child(parent, name);
            int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(yHigh - yLow) / StairRise));
            float rise = (yHigh - yLow) / steps, run = (to - from) / steps;
            float bottom = Mathf.Min(yLow, yHigh) - 0.5f;
            for (int i = 0; i < steps; i++)
            {
                float top = yLow + (i + 1) * rise;
                float a = from + (i + 0.5f) * run;
                var size = alongZ ? new Vector3(width, top - bottom, Mathf.Abs(run)) : new Vector3(Mathf.Abs(run), top - bottom, width);
                var pos = alongZ ? new Vector3(cross, (top + bottom) / 2f, a) : new Vector3(a, (top + bottom) / 2f, cross);
                Box(root, "Step_" + i, pos, size, M("CastleStone"));
                // Curbs.
                float curb = width / 2f + 0.25f;
                var csize = alongZ ? new Vector3(0.5f, top - bottom + 0.4f, Mathf.Abs(run)) : new Vector3(Mathf.Abs(run), top - bottom + 0.4f, 0.5f);
                foreach (float sd in new[] { -curb, curb })
                {
                    var cpos = alongZ ? new Vector3(cross + sd, (top + bottom + 0.4f) / 2f, a) : new Vector3(a, (top + bottom + 0.4f) / 2f, cross + sd);
                    Box(root, "Curb", cpos, csize, M("CastleStoneDark"));
                }
            }
            float lo = Mathf.Min(from, to), hi = Mathf.Max(from, to);
            return alongZ ? new Rect2(cross - width / 2f - 0.5f, lo, cross + width / 2f + 0.5f, hi)
                          : new Rect2(lo, cross - width / 2f - 0.5f, hi, cross + width / 2f + 0.5f);
        }

        static void PathOverlay(Transform parent, Rect2 r, float y)
        {
            Box(parent, "Path", new Vector3((r.x0 + r.x1) / 2f, y, (r.z0 + r.z1) / 2f), new Vector3(r.x1 - r.x0, 0.06f, r.z1 - r.z0), M("Cobble"));
        }

        // The grand stair to the castle, side stairs east and west, and two ways down into the canyon.
        static List<Rect2> BuildPathsAndStairs(Transform stairs, Transform roads)
        {
            var used = new List<Rect2>();
            // Main ascent along x = 0: village -> 4 -> 8 -> 12 -> castle plateau (16).
            used.Add(Stairs(stairs, "Main_0", true, 4f, 10f, 0f, 6f, 0f, 4f));
            PathOverlay(roads, new Rect2(-3f, 10f, 3f, 16f), 4.03f);
            used.Add(Stairs(stairs, "Main_1", true, 16f, 22f, 0f, 6f, 4f, 8f));
            PathOverlay(roads, new Rect2(-3f, 22f, 3f, 26f), 8.03f);
            used.Add(Stairs(stairs, "Main_2", true, 26f, 32f, 0f, 6f, 8f, 12f));
            PathOverlay(roads, new Rect2(-3f, 32f, 3f, 34f), 12.03f);
            used.Add(Stairs(stairs, "Main_3", true, 34f, 40f, 0f, 6f, 12f, CastleY));
            PathOverlay(roads, new Rect2(-3f, 40f, 3f, 47.5f), CastleY + 0.03f);

            // Side routes for flanking (and for bots to spread out).
            foreach (float sx in new[] { -60f, 60f })
            {
                used.Add(Stairs(stairs, "Side_0_" + sx, true, 4f, 10f, sx, 5f, 0f, 4f));
                used.Add(Stairs(stairs, "Side_1_" + sx, true, 16f, 22f, sx, 5f, 4f, 8f));
                used.Add(Stairs(stairs, "Side_2_" + sx, true, 26f, 32f, sx, 5f, 8f, 12f));
                // Onto the plateau from its east / west edge.
                float edge = Mathf.Sign(sx) * 45f, start = Mathf.Sign(sx) * 51f;
                used.Add(Stairs(stairs, "Side_3_" + sx, false, start, edge, 70f, 5f, 12f, CastleY));
            }

            // Village hill.
            used.Add(Stairs(stairs, "Hill", true, -33f, -30f, -48f, 5f, 0f, 2f));

            // Canyon, west side: down from the rim eastward to the canyon floor.
            used.Add(Stairs(stairs, "Canyon_W0", false, 52f, 58f, -50f, 6f, 0f, -4f));
            used.Add(Stairs(stairs, "Canyon_W1", false, 58f, 64f, -50f, 6f, -4f, -8f));
            used.Add(Stairs(stairs, "Canyon_W2", false, 64f, 73f, -50f, 6f, -8f, -14f));
            // Canyon, north side: down from the rim southward.
            used.Add(Stairs(stairs, "Canyon_N0", true, -34f, -40f, 100f, 6f, 0f, -4f));
            used.Add(Stairs(stairs, "Canyon_N1", true, -40f, -46f, 100f, 6f, -4f, -8f));
            used.Add(Stairs(stairs, "Canyon_N2", true, -46f, -55f, 100f, 6f, -8f, -14f));
            return used.Select(r => r.Expanded(2f)).ToList();
        }

        // ---------- Colosseum ----------

        // A ring of two-storey arcades on the canyon floor with banners, a gate facing the camera
        // (south) and one facing the north stairs, stepped seating inside and torches at the gates.
        static void BuildColosseum(Transform parent, Vector3 center)
        {
            parent.localPosition = center;
            const int segments = 28;
            const float radius = 21f, thick = 2f, height = 10f;
            float segLen = 2f * Mathf.PI * radius / segments + 0.12f;
            var stone = M("CastleStone");
            var dark = M("CastleStoneDark");

            for (int i = 0; i < segments; i++)
            {
                float yaw = i * 360f / segments;           // 0 = north (+z), 180 = south
                bool gate = i == 0 || i == segments / 2;
                var seg = Child(parent, "Arcade_" + i);
                seg.localRotation = Quaternion.Euler(0f, yaw, 0f);
                seg.localPosition = seg.localRotation * new Vector3(0f, 0f, radius);
                seg.gameObject.AddComponent<Occluder>();

                float half = segLen / 2f, pillar = 0.9f;
                float openW = segLen - 2f * pillar;
                Box(seg, "Pillar_L", new Vector3(-half + pillar / 2f, height / 2f, 0f), new Vector3(pillar, height, thick), stone);
                Box(seg, "Pillar_R", new Vector3(half - pillar / 2f, height / 2f, 0f), new Vector3(pillar, height, thick), stone);
                float lowTop = gate ? 5.2f : 3.6f;
                Box(seg, "Band_Low", new Vector3(0f, (lowTop + 5.6f) / 2f, 0f), new Vector3(openW, 5.6f - lowTop, thick), stone);
                Box(seg, "Cornice_Mid", new Vector3(0f, 5.0f, 0f), new Vector3(segLen, 0.25f, thick + 0.4f), dark);
                Box(seg, "Band_Top", new Vector3(0f, (8.0f + height) / 2f, 0f), new Vector3(openW, height - 8.0f, thick), stone);
                Box(seg, "Cornice_Top", new Vector3(0f, height + 0.15f, 0f), new Vector3(segLen, 0.3f, thick + 0.5f), dark);
                Box(seg, "Finial", new Vector3(0f, height + 0.8f, 0f), new Vector3(0.45f, 1.0f, 0.45f), dark);
                if (!gate && i % 4 == 2)
                    Box(seg, "Banner", new Vector3(0f, 6.6f, thick / 2f + 0.06f), new Vector3(1.5f, 2.6f, 0.08f), i % 8 == 2 ? M("Banner") : M("BannerGreen"), false);

                // Stepped seating inside (skipped at the gates so they stay open).
                if (!gate)
                {
                    float[] radii = { 19.0f, 17.8f, 16.6f };
                    float[] tops = { 3.0f, 2.0f, 1.0f };
                    for (int s = 0; s < radii.Length; s++)
                    {
                        float len = segLen * radii[s] / radius + 0.15f;
                        Box(seg, "Seat_" + s, new Vector3(0f, tops[s] / 2f, radii[s] - radius), new Vector3(len, tops[s], 1.2f), s % 2 == 0 ? stone : dark);
                    }
                }
            }

            // Arena centre emblem and torches at both gates.
            Box(parent, "Emblem", new Vector3(0f, 0.04f, 0f), new Vector3(7f, 0.08f, 7f), dark);
            Box(parent, "Emblem_Inlay", new Vector3(0f, 0.06f, 0f), new Vector3(3f, 0.08f, 3f), M("Accent"));
            foreach (float gz in new[] { -radius - 2.5f, radius + 2.5f })
                foreach (float gx in new[] { -2.6f, 2.6f })
                {
                    Cylinder(parent, "Torch", new Vector3(gx, 1.0f, gz), new Vector3(0.25f, 1.0f, 0.25f), dark);
                    var flame = Sphere(parent, "Flame", new Vector3(gx, 2.2f, gz), Vector3.one * 0.45f, M("Accent"));
                    var light = flame.AddComponent<Light>();
                    light.type = LightType.Point;
                    light.color = Palette.Fire;
                    light.range = 9f;
                    light.intensity = 2.5f;
                    light.shadows = LightShadows.None;
                }
        }

        // ---------- Backdrop ----------

        // Huge terraced peaks beyond the map edges: never reachable, softened by fog and depth of field,
        // they give the plateau and the canyon a sense of scale.
        static void BuildBackdrop(Transform parent)
        {
            var peaks = new (Rect2 r, float h, bool canyon)[]
            {
                (new Rect2(-140f, 185f, -60f, 240f), 34f, false),
                (new Rect2(-120f, 195f, -80f, 230f), 52f, false),
                (new Rect2(-30f, 190f, 50f, 250f), 40f, false),
                (new Rect2(-10f, 205f, 30f, 240f), 64f, false),
                (new Rect2(70f, 185f, 160f, 235f), 30f, false),
                (new Rect2(-250f, -60f, -190f, 60f), 26f, false),
                (new Rect2(190f, -160f, 240f, -90f), 4f, true),
                (new Rect2(200f, -140f, 230f, -110f), 14f, true),
            };
            int i = 0;
            foreach (var (r, h, canyon) in peaks)
                TerrainColumn(parent, "Peak_" + i++, r, h, TerrainBottom, canyon ? M("Sand") : M("Meadow"), canyon ? M("CanyonRock") : M("Cliff"));
        }
    }
}

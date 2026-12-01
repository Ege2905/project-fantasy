using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ProjectFantasy.EditorTools
{
    // Draws the HD-2D environment textures as tileable pixel art from palette colors.
    // Each texture is 64 x 64 px and covers 2 x 2 m in the world (32 px per metre, close to the
    // hero sprite's density), point-filtered so pixels stay crisp. Replace any PNG with hand-made
    // art of the same size at any time; the map generator only looks the files up by name.
    public static class PixelTextureGenerator
    {
        public const string Dir = "Assets/Art/Environment";
        public const int Size = 64;
        public const float MetersPerTile = 2f;

        static Color32[] px;
        static int texH = Size;

        public static string PathFor(string key) => $"{Dir}/T_{key}.png";

        [MenuItem("Project Fantasy/Generate Environment Textures")]
        static void Menu() => Debug.Log(GenerateAll());

        public static string GenerateAll()
        {
            Directory.CreateDirectory(Dir);
            var made = new List<string>();
            void Make(string key, System.Action draw, int height = Size)
            {
                texH = height;
                px = new Color32[Size * height];
                draw();
                Save(key);
                made.Add(key);
                texH = Size;
            }
            // Cliffs are 2 m wide and 4 m tall (64 x 128) so each 4 m terrace shows exactly one lip.
            Make("Cliff", () => CliffFace(Palette.Cliff, Palette.CliffDark, 31), Size * 2);
            Make("CanyonRock", () => CliffFace(Palette.CanyonRock, Palette.CanyonRockDark, 37), Size * 2);
            Make("Sand", SandGround);
            Make("Meadow", Grass);
            Make("Cobble", Cobble);
            Make("Plaster", Plaster);
            Make("Timber", Planks);
            Make("RoofTerracotta", RoofTiles);
            Make("CastleStone", () => Bricks(Palette.CastleStone, 11));
            Make("CastleStoneDark", () => Bricks(Palette.CastleStoneDark, 23));
            Make("Bark", Bark);
            Make("Foliage", Foliage);
            Make("Earth", Earth);
            Make("Straw", Straw);
            AssetDatabase.Refresh();
            return "Environment textures: " + string.Join(", ", made);
        }

        // ---------- Helpers ----------

        static uint Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 982451653);
                h = (h ^ (h >> 13)) * 1274126177u;
                return h ^ (h >> 16);
            }
        }

        static float Rand(int x, int y, int seed) => (Hash(x, y, seed) & 0xFFFF) / 65535f;

        static int Wrap(int v) => ((v % Size) + Size) % Size;
        static int WrapY(int v) => ((v % texH) + texH) % texH;

        static void Set(int x, int y, Color c) => px[WrapY(y) * Size + Wrap(x)] = c;
        static Color Get(int x, int y) => px[WrapY(y) * Size + Wrap(x)];

        static Color Dark(Color c, float k) => Color.Lerp(c, Palette.Outline, k);
        static Color Light(Color c, float k) => Color.Lerp(c, Palette.SunLight, k);

        // Tileable value noise on a grid of `cells` per tile.
        static float Noise(int x, int y, int cells, int seed)
        {
            float fx = x * cells / (float)Size, fy = y * cells / (float)Size;
            int x0 = Mathf.FloorToInt(fx), y0 = Mathf.FloorToInt(fy);
            float tx = fx - x0, ty = fy - y0;
            tx = tx * tx * (3f - 2f * tx);
            ty = ty * ty * (3f - 2f * ty);
            float a = Rand(x0 % cells, y0 % cells, seed), b = Rand((x0 + 1) % cells, y0 % cells, seed);
            float c = Rand(x0 % cells, (y0 + 1) % cells, seed), d = Rand((x0 + 1) % cells, (y0 + 1) % cells, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), ty);
        }

        // Tileable Voronoi: index of the nearest point and the gap to the second nearest.
        static (int cell, float f1, float gap, Vector2 toCenter) Voronoi(int x, int y, Vector2[] points)
        {
            float best = float.MaxValue, second = float.MaxValue;
            int cell = 0;
            Vector2 to = Vector2.zero;
            for (int i = 0; i < points.Length; i++)
                for (int oy = -1; oy <= 1; oy++)
                    for (int ox = -1; ox <= 1; ox++)
                    {
                        var p = points[i] + new Vector2(ox * Size, oy * Size);
                        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), p);
                        if (d < best) { second = best; best = d; cell = i; to = p - new Vector2(x + 0.5f, y + 0.5f); }
                        else if (d < second) second = d;
                    }
            return (cell, best, second - best, to);
        }

        static Vector2[] Points(int count, int seed)
        {
            var pts = new Vector2[count];
            for (int i = 0; i < count; i++) pts[i] = new Vector2(Rand(i, 1, seed) * Size, Rand(i, 2, seed) * Size);
            return pts;
        }

        static void Save(string key)
        {
            var tex = new Texture2D(Size, texH, TextureFormat.RGBA32, false);
            tex.SetPixels32(px);
            tex.Apply();
            string path = PathFor(key);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Default;
            imp.filterMode = FilterMode.Point;
            imp.mipmapEnabled = true;              // point-sampled mips keep distant tiles from shimmering
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.sRGBTexture = true;
            imp.SaveAndReimport();
        }

        // ---------- Textures ----------

        static void Grass()
        {
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float n = Noise(x, y, 8, 1) * 0.65f + Noise(x, y, 16, 2) * 0.35f;
                    Color c = n < 0.38f ? Palette.MeadowDark : n > 0.66f ? Light(Palette.Meadow, 0.18f) : Palette.Meadow;
                    if (Rand(x, y, 3) < 0.05f) c = Dark(c, 0.15f);
                    Set(x, y, c);
                }
            // Blades: short light strokes with a dark root.
            for (int i = 0; i < 70; i++)
            {
                int x = (int)(Rand(i, 0, 4) * Size), y = (int)(Rand(i, 1, 4) * Size);
                Set(x, y, Dark(Palette.MeadowDark, 0.2f));
                Set(x, y + 1, Light(Palette.Meadow, 0.3f));
                if (Rand(i, 2, 4) > 0.5f) Set(x, y + 2, Light(Palette.Meadow, 0.42f));
            }
            // A few flowers.
            for (int i = 0; i < 7; i++)
            {
                int x = (int)(Rand(i, 0, 5) * Size), y = (int)(Rand(i, 1, 5) * Size);
                Color f = i % 3 == 0 ? Palette.Accent : i % 3 == 1 ? Palette.Plaster : Palette.Magic;
                Set(x, y, f); Set(x + 1, y, Dark(f, 0.25f)); Set(x, y - 1, Palette.MeadowDark);
            }
        }

        static void Cobble()
        {
            var pts = Points(18, 6);
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    var v = Voronoi(x, y, pts);
                    Color stone = Color.Lerp(Dark(Palette.Cobble, 0.12f), Light(Palette.Cobble, 0.12f), Rand(v.cell, 0, 7));
                    Color c;
                    if (v.gap < 1.6f) c = Dark(Palette.Cobble, 0.55f);                       // mortar gap
                    else if (v.gap < 2.8f && v.toCenter.y < 0f && v.toCenter.x > 0f) c = Light(stone, 0.25f); // lit top-left rim
                    else if (v.gap < 2.8f && v.toCenter.y > 0f) c = Dark(stone, 0.2f);       // shaded bottom rim
                    else c = stone;
                    if (Rand(x, y, 8) < 0.04f) c = Dark(c, 0.12f);
                    Set(x, y, c);
                }
        }

        static void Plaster()
        {
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float n = Noise(x, y, 8, 9);
                    Color c = n < 0.3f ? Dark(Palette.Plaster, 0.07f) : n > 0.72f ? Light(Palette.Plaster, 0.1f) : Palette.Plaster;
                    if (Rand(x, y, 10) < 0.025f) c = Dark(Palette.Plaster, 0.12f);
                    Set(x, y, c);
                }
            // Hairline cracks.
            for (int i = 0; i < 3; i++)
            {
                int x = (int)(Rand(i, 0, 11) * Size), y = (int)(Rand(i, 1, 11) * Size);
                for (int s = 0; s < 6; s++)
                {
                    Set(x, y, Dark(Palette.Plaster, 0.3f));
                    x += Rand(i, s, 12) > 0.5f ? 1 : 0;
                    y -= 1;
                }
            }
        }

        static void Planks()
        {
            const int h = 8;
            for (int y = 0; y < Size; y++)
            {
                int row = y / h;
                float shade = Rand(row, 0, 13);
                int seam = (int)(Rand(row, 1, 13) * Size);
                for (int x = 0; x < Size; x++)
                {
                    Color c = Color.Lerp(Dark(Palette.Timber, 0.12f), Light(Palette.Timber, 0.14f), shade);
                    float grain = Noise(x, y, 4, 14 + row);
                    if (grain > 0.68f) c = Dark(c, 0.14f);
                    if (y % h == h - 1) c = Dark(Palette.Timber, 0.55f);            // gap between planks
                    else if (y % h == 0) c = Light(c, 0.12f);                         // lit edge
                    if (Wrap(x - seam) == 0) c = Dark(Palette.Timber, 0.5f);          // plank end
                    if (Wrap(x - seam) == 3 && y % h == 3) c = Dark(Palette.Timber, 0.6f); // nail
                    Set(x, y, c);
                }
            }
        }

        static void RoofTiles()
        {
            const int tw = 8, th = 8;
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    int row = y / th;
                    int ox = (row % 2) * (tw / 2);
                    int lx = Wrap(x + ox) % tw, ly = y % th;
                    float tile = Rand(Wrap(x + ox) / tw, row, 15);
                    Color c = Color.Lerp(Dark(Palette.RoofTerracotta, 0.1f), Light(Palette.RoofTerracotta, 0.1f), tile);
                    // Rounded lower edge of each tile, shading darker toward the bottom.
                    float cx = lx - (tw - 1) / 2f;
                    bool edge = ly == 0 || (ly == 1 && Mathf.Abs(cx) > 2.5f);
                    if (edge) c = Dark(Palette.RoofTerracotta, 0.5f);
                    else if (ly <= 2) c = Dark(c, 0.15f);
                    else if (ly == th - 1) c = Light(c, 0.15f);
                    if (lx == 0 && ly > 1) c = Dark(c, 0.2f);
                    Set(x, y, c);
                }
        }

        static void Bricks(Color baseColor, int seed)
        {
            const int bw = 16, bh = 8;
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    int row = y / bh;
                    int ox = (row % 2) * (bw / 2);
                    int lx = Wrap(x + ox) % bw, ly = y % bh;
                    float b = Rand(Wrap(x + ox) / bw, row, seed);
                    Color c = Color.Lerp(Dark(baseColor, 0.12f), Light(baseColor, 0.1f), b);
                    if (ly == 0 || lx == 0) c = Dark(baseColor, 0.45f);              // mortar
                    else if (ly == bh - 1 || lx == 1) c = Light(c, 0.14f);           // lit top / left
                    else if (ly == 1 || lx == bw - 1) c = Dark(c, 0.16f);            // shaded bottom / right
                    if (Rand(x, y, seed + 1) < 0.05f) c = Dark(c, 0.1f);
                    if (Noise(x, y, 8, seed + 2) > 0.8f && ly > 1) c = Color.Lerp(c, Palette.MeadowDark, 0.25f); // moss
                    Set(x, y, c);
                }
        }

        static void Bark()
        {
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float n = Noise(x * 3, y / 2, 16, 16);
                    Color c = n < 0.35f ? Dark(Palette.Bark, 0.3f) : n > 0.7f ? Light(Palette.Bark, 0.12f) : Palette.Bark;
                    Set(x, y, c);
                }
        }

        static void Foliage()
        {
            var pts = Points(22, 17);
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    var v = Voronoi(x, y, pts);
                    float lit = Mathf.Clamp01(0.5f - v.toCenter.y / 10f);
                    Color c = Color.Lerp(Dark(Palette.Foliage, 0.25f), Light(Palette.Foliage, 0.22f), lit * Rand(v.cell, 0, 18) + lit * 0.5f);
                    if (v.gap < 1.3f) c = Dark(Palette.Foliage, 0.4f);
                    if (Rand(x, y, 19) < 0.03f) c = Light(Palette.Foliage, 0.35f);
                    Set(x, y, c);
                }
        }

        static void Earth()
        {
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float n = Noise(x, y, 8, 20);
                    Color c = n < 0.4f ? Dark(Palette.Earth, 0.15f) : n > 0.7f ? Light(Palette.Earth, 0.1f) : Palette.Earth;
                    Set(x, y, c);
                }
            for (int i = 0; i < 22; i++)
            {
                int x = (int)(Rand(i, 0, 21) * Size), y = (int)(Rand(i, 1, 21) * Size);
                Set(x, y, Palette.CastleStoneDark); Set(x + 1, y, Palette.CastleStone); Set(x, y - 1, Dark(Palette.Earth, 0.4f));
            }
        }

        // Layered rock face. The terrain maps v = 0 to the top edge of every cliff, so the bottom rows
        // of the image (y = 0..) are the overhanging grass lip, and strata run down the face from there.
        static void CliffFace(Color rock, Color rockDark, int seed)
        {
            for (int y = 0; y < texH; y++)
            {
                int band = y / 10;
                float bandShade = Rand(band, 0, seed);
                for (int x = 0; x < Size; x++)
                {
                    Color c = Color.Lerp(rockDark, Light(rock, 0.08f), bandShade * 0.7f + Noise(x, y % Size, 8, seed + 1) * 0.3f);
                    if (y % 10 == 0 || (y % 10 == 1 && Rand(x, band, seed + 2) < 0.4f)) c = Dark(rockDark, 0.3f);   // strata seams
                    if (Wrap(x - (int)(Rand(band, 1, seed) * Size)) == 0 && y % 10 > 1) c = Dark(rockDark, 0.35f); // vertical crack
                    if (Rand(x, y, seed + 3) < 0.05f) c = Light(c, 0.15f);
                    if (y % 10 == 9) c = Light(c, 0.12f);
                    Set(x, y, c);
                }
            }
            // Grass lip with hanging tufts along the top of the cliff.
            for (int x = 0; x < Size; x++)
            {
                int hang = 3 + (int)(Rand(x / 2, 0, seed + 4) * 4f);
                for (int y = 0; y < hang; y++)
                {
                    Color g = y == 0 ? Light(Palette.Meadow, 0.2f) : y < 2 ? Palette.Meadow : Palette.MeadowDark;
                    if (y == hang - 1) g = Dark(Palette.MeadowDark, 0.25f);
                    Set(x, y, g);
                }
            }
        }

        static void SandGround()
        {
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float n = Noise(x, y, 8, 40) * 0.6f + Noise(x, y, 16, 41) * 0.4f;
                    Color c = n < 0.35f ? Dark(Palette.Sand, 0.12f) : n > 0.68f ? Light(Palette.Sand, 0.12f) : Palette.Sand;
                    if (Rand(x, y, 42) < 0.04f) c = Dark(Palette.Sand, 0.25f);
                    Set(x, y, c);
                }
            // Ripples and a few pebbles.
            for (int i = 0; i < 6; i++)
            {
                int y0 = (int)(Rand(i, 0, 43) * Size), x0 = (int)(Rand(i, 1, 43) * Size);
                for (int s = 0; s < 10; s++) Set(x0 + s, y0 + (s / 4) % 2, Dark(Palette.Sand, 0.18f));
            }
            for (int i = 0; i < 12; i++)
            {
                int x = (int)(Rand(i, 0, 44) * Size), y = (int)(Rand(i, 1, 44) * Size);
                Set(x, y, Palette.CanyonRockDark); Set(x + 1, y, Palette.CanyonRock);
            }
        }

        static void Straw()
        {
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float n = Noise(x * 4, y, 16, 22);
                    Color c = n < 0.35f ? Dark(Palette.Straw, 0.2f) : n > 0.7f ? Light(Palette.Straw, 0.2f) : Palette.Straw;
                    if (y % 12 == 0) c = Dark(Palette.Timber, 0.2f); // binding twine
                    Set(x, y, c);
                }
        }
    }
}

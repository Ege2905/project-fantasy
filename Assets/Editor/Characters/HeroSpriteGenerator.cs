using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectFantasy.EditorTools
{
    // Draws the placeholder pixel-art hero sheet from code (palette colors only) and builds its material.
    // Sheet layout: 8 columns x 4 rows of 32x48 px cells.
    //   Rows (top to bottom): Down, Up, Right, Left.
    //   Columns: Idle0, Idle1, Walk0..Walk3, Jump, Fall.
    // Replace Hero_Sheet.png with hand-made art of the same layout at any time.
    public static class HeroSpriteGenerator
    {
        public const string SheetPath = "Assets/Art/Characters/Hero_Sheet.png";
        public const string MaterialPath = "Assets/Art/Characters/M_Hero.mat";
        public const int CellW = 32, CellH = 48, Columns = 8, Rows = 4;

        enum Dir { Down, Up, Right, Left }

        struct Pose
        {
            public int bob;       // body offset in px
            public int legPhase;  // -1, 0, +1
            public bool jump, fall;
        }

        static readonly Pose[] Poses =
        {
            new Pose { bob = 0 },                    // Idle0
            new Pose { bob = -1 },                   // Idle1 (breath)
            new Pose { bob = 0, legPhase = 1 },      // Walk0
            new Pose { bob = 1, legPhase = 0 },      // Walk1
            new Pose { bob = 0, legPhase = -1 },     // Walk2
            new Pose { bob = 1, legPhase = 0 },      // Walk3
            new Pose { bob = 1, jump = true },       // Jump
            new Pose { bob = 0, fall = true },       // Fall
        };

        static Color32 cTunic, cTunicDark, cTrousers, cSkin, cHair, cBoots, cBelt, cOutline, cEye;
        static Color32[] px;
        static int sheetW, ox, oy;

        // Cosmetic outfits: same body and animation, different colors. "" is the player's hero.
        public static readonly string[] SkinSuffixes = { "", "_Red", "_Green", "_Purple" };

        public static string SheetPathFor(string suffix) => $"Assets/Art/Characters/Hero_Sheet{suffix}.png";
        public static string MaterialPathFor(string suffix) => $"Assets/Art/Characters/M_Hero{suffix}.mat";

        [MenuItem("Project Fantasy/Generate Hero Sprite")]
        static void Menu() => Debug.Log(Generate());

        public static string Generate()
        {
            var log = new System.Text.StringBuilder();
            foreach (var suffix in SkinSuffixes)
            {
                Color tunic, trousers, hair;
                switch (suffix)
                {
                    case "_Red": tunic = Palette.TunicRed; trousers = Palette.Leather; hair = Palette.HairBlack; break;
                    case "_Green": tunic = Palette.TunicGreen; trousers = Palette.CharacterSecondary; hair = Palette.HairBlond; break;
                    case "_Purple": tunic = Palette.TunicPurple; trousers = Palette.Outline; hair = Palette.Hair; break;
                    default: tunic = Palette.CharacterPrimary; trousers = Palette.CharacterSecondary; hair = Palette.Hair; break;
                }
                log.AppendLine(GenerateSkin(SheetPathFor(suffix), MaterialPathFor(suffix), tunic, trousers, hair));
            }
            return log.ToString();
        }

        static string GenerateSkin(string SheetPath, string MaterialPath, Color tunic, Color trousers, Color hair)
        {
            cTunic = tunic;
            cTunicDark = Color.Lerp(tunic, Palette.Outline, 0.3f);
            cTrousers = trousers;
            cSkin = Palette.Skin;
            cHair = hair;
            cBoots = Palette.Leather;
            cBelt = Palette.Accent;
            cOutline = Palette.Outline;
            cEye = Palette.Outline;

            sheetW = CellW * Columns;
            int sheetH = CellH * Rows;
            px = new Color32[sheetW * sheetH];

            for (int row = 0; row < Rows; row++)
            {
                var dir = (Dir)row;
                for (int col = 0; col < Columns; col++)
                {
                    ox = col * CellW;
                    oy = (Rows - 1 - row) * CellH; // row 0 at the top of the image
                    if (dir == Dir.Left) continue; // mirrored from Right below
                    DrawCharacter(dir, Poses[col]);
                    ShadeAndOutline();
                }
            }
            MirrorRow((int)Dir.Right, (int)Dir.Left);

            var tex = new Texture2D(sheetW, sheetH, TextureFormat.RGBA32, false);
            tex.SetPixels32(px);
            tex.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(SheetPath));
            File.WriteAllBytes(SheetPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(SheetPath, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(SheetPath);
            importer.textureType = TextureImporterType.Default;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.SaveAndReimport();

            var sheet = AssetDatabase.LoadAssetAtPath<Texture2D>(SheetPath);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (mat == null)
            {
                mat = new Material(GraphicsSettings.currentRenderPipeline.defaultMaterial);
                AssetDatabase.CreateAsset(mat, MaterialPath);
            }
            mat.SetTexture("_BaseMap", sheet);
            mat.color = Color.white;
            mat.SetFloat("_AlphaClip", 1f);
            mat.SetFloat("_Cutoff", 0.5f);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.SetFloat("_Cull", 0f); // both sides, so shadows and back views work
            mat.SetFloat("_Smoothness", 0f);
            mat.SetFloat("_SpecularHighlights", 0f);
            mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            mat.SetFloat("_EnvironmentReflections", 0f);
            mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            mat.renderQueue = (int)RenderQueue.AlphaTest;
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();

            return $"Hero sheet {sheetW}x{sheetH} -> {SheetPath}, material {MaterialPath}";
        }

        // ---------- Drawing ----------

        static void P(int x, int y, Color32 c)
        {
            if (x < 0 || x >= CellW || y < 0 || y >= CellH) return;
            px[(oy + y) * sheetW + ox + x] = c;
        }

        static void Rect(int x0, int y0, int x1, int y1, Color32 c)
        {
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    P(x, y, c);
        }

        static Color32 Get(int x, int y) => px[(oy + y) * sheetW + ox + x];

        static void DrawCharacter(Dir dir, Pose pose)
        {
            bool side = dir == Dir.Right;
            int b = pose.bob;

            // Legs and boots.
            if (side)
            {
                int front = pose.jump ? 1 : pose.legPhase * 2;
                int back = pose.jump ? -1 : -pose.legPhase * 2;
                int lift = pose.jump ? 3 : 0;
                Leg(15 + back, lift, Color.Lerp(cTrousers, cOutline, 0.25f), true);
                Leg(15 + front, lift, cTrousers, true);
            }
            else
            {
                int liftL = pose.jump ? 3 : pose.legPhase > 0 ? 2 : 0;
                int liftR = pose.jump ? 3 : pose.legPhase < 0 ? 2 : 0;
                int spread = pose.fall ? 1 : 0;
                Leg(12 - spread, liftL, cTrousers, false);
                Leg(17 + spread, liftR, cTrousers, false);
            }

            // Back arm (side view) sits behind the torso.
            if (side && !pose.fall)
                Arm(16 - (pose.jump ? 0 : pose.legPhase * 2), b, pose, Color.Lerp(cTunic, cOutline, 0.35f));

            // Torso / tunic.
            int t0 = side ? 13 : 11, t1 = side ? 19 : 20;
            Rect(t0 + 1, 22 + b, t1 - 1, 26 + b, cTunic);   // chest
            Rect(t0, 14 + b, t1, 21 + b, cTunic);           // belly
            Rect(t0 - 1, 12 + b, t1 + 1, 13 + b, cTunic);   // hem flare
            Rect(t0, 16 + b, t1, 17 + b, cBelt);            // belt
            if (dir == Dir.Down) Rect(15, 16 + b, 16, 17 + b, Palette.Plaster); // buckle
            if (dir == Dir.Up) Rect(t0 + 2, 18 + b, t1 - 2, 25 + b, cTunicDark); // back panel

            // Arms.
            if (side)
            {
                if (pose.fall) Rect(16, 23 + b, 23, 24 + b, cTunic);
                else Arm(16 + (pose.jump ? 0 : pose.legPhase * 2), b, pose, cTunic);
            }
            else if (pose.fall)
            {
                Rect(5, 23 + b, 10, 24 + b, cTunic); Rect(4, 23 + b, 4, 24 + b, cSkin);
                Rect(21, 23 + b, 26, 24 + b, cTunic); Rect(27, 23 + b, 27, 24 + b, cSkin);
            }
            else
            {
                int swing = pose.jump ? 0 : pose.legPhase;
                Arm(9, b - swing, pose, cTunic);
                Arm(21, b + swing, pose, cTunic);
            }

            // Head.
            float cx = side ? 16.5f : 15.5f, cy = 33 + b;
            for (int y = 26 + b; y <= 41 + b; y++)
                for (int x = 8; x <= 23; x++)
                {
                    float dx = x - cx, dy = y - cy;
                    if ((dx * dx) / (6.5f * 6.5f) + (dy * dy) / (6.2f * 6.2f) > 1f) continue;
                    bool hair;
                    switch (dir)
                    {
                        case Dir.Up: hair = true; break;
                        case Dir.Right: hair = dy > 1.5f || dx < -1.5f || (dx < 1f && dy > -1f); break;
                        default: hair = dy > 2f || (Mathf.Abs(dx) > 5f && dy > -2.5f); break;
                    }
                    P(x, y, hair ? cHair : cSkin);
                }
            if (dir == Dir.Down)
            {
                Rect(12, 32 + b, 12, 33 + b, cEye);
                Rect(18, 32 + b, 18, 33 + b, cEye);
            }
            else if (dir == Dir.Right)
            {
                Rect(20, 32 + b, 20, 33 + b, cEye);
                P(23, 32 + b, cSkin); // nose
            }
            // Gold headband (accent) so the silhouette reads from every side.
            for (int x = 9; x <= 22; x++)
                if (Get(x, 37 + b).a > 0 && !Same(Get(x, 37 + b), cSkin)) P(x, 37 + b, cBelt);
        }

        static void Leg(int x, int lift, Color32 trousers, bool side)
        {
            Rect(x, 3 + lift, x + 2, 13, trousers);
            int toe = side ? 1 : 0;
            Rect(x - (side ? 0 : 1), 1 + lift, x + 2 + toe, 3 + lift, cBoots);
        }

        static void Arm(int x, int b, Pose pose, Color32 sleeve)
        {
            if (pose.jump)
            {
                Rect(x, 25 + b, x + 1, 32 + b, sleeve);
                Rect(x, 33 + b, x + 1, 34 + b, cSkin);
                return;
            }
            Rect(x, 16 + b, x + 1, 25 + b, sleeve);
            Rect(x, 14 + b, x + 1, 15 + b, cSkin);
        }

        static bool Same(Color32 a, Color32 b) => a.r == b.r && a.g == b.g && a.b == b.b;

        // Darkens the right-hand edge of every row (sun from the camera's left), then adds a 1px outline.
        static void ShadeAndOutline()
        {
            for (int y = 0; y < CellH; y++)
            {
                int max = -1;
                for (int x = 0; x < CellW; x++) if (Get(x, y).a > 0) max = x;
                for (int x = max - 2; x <= max && max >= 0; x++)
                {
                    var c = Get(x, y);
                    if (c.a > 0) P(x, y, Color32.Lerp(c, cOutline, 0.22f));
                }
            }
            var opaque = new bool[CellW, CellH];
            for (int y = 0; y < CellH; y++)
                for (int x = 0; x < CellW; x++)
                    opaque[x, y] = Get(x, y).a > 0;
            for (int y = 0; y < CellH; y++)
                for (int x = 0; x < CellW; x++)
                {
                    if (opaque[x, y]) continue;
                    bool edge = (x > 0 && opaque[x - 1, y]) || (x < CellW - 1 && opaque[x + 1, y]) ||
                                (y > 0 && opaque[x, y - 1]) || (y < CellH - 1 && opaque[x, y + 1]);
                    if (edge) P(x, y, cOutline);
                }
        }

        static void MirrorRow(int fromRow, int toRow)
        {
            int fromY = (Rows - 1 - fromRow) * CellH, toY = (Rows - 1 - toRow) * CellH;
            for (int col = 0; col < Columns; col++)
                for (int y = 0; y < CellH; y++)
                    for (int x = 0; x < CellW; x++)
                        px[(toY + y) * sheetW + col * CellW + (CellW - 1 - x)] = px[(fromY + y) * sheetW + col * CellW + x];
        }
    }
}

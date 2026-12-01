using UnityEngine;

namespace ProjectFantasy.Characters
{
    // Paints a fighter's HD-2D sprite sheet from a CharacterAppearance: chibi proportions with a big
    // head and expressive face, three-tone shading lit from the upper left, and a dark outline.
    // Sheet layout (matches PlayerSpriteView): 8 columns x 4 rows of 32 x 48 px cells.
    //   Rows (top to bottom): Down, Up, Right, Left.   Columns: Idle0, Idle1, Walk0..3, Jump, Fall.
    public static class CharacterSpriteBuilder
    {
        public const int CellW = 32, CellH = 48, Columns = 8, Rows = 4;

        enum Dir { Down, Up, Right, Left }

        struct Pose { public int bob, legPhase; public bool jump, fall; }

        static readonly Pose[] Poses =
        {
            new Pose { bob = 0 }, new Pose { bob = -1 },
            new Pose { legPhase = 1 }, new Pose { bob = 1 }, new Pose { legPhase = -1 }, new Pose { bob = 1 },
            new Pose { bob = 1, jump = true }, new Pose { fall = true },
        };

        // Per-build state.
        static Color32[] px;
        static int sheetW, ox, oy;
        static CharacterAppearance look;
        static Color skin, hair, outfit, accent, pants, boots, eye, white;

        public static Texture2D Build(CharacterAppearance appearance)
        {
            look = appearance.Clamped();
            skin = Palette.SkinTones[look.skinTone];
            hair = Palette.HairColors[look.hairColor];
            outfit = Palette.OutfitColors[look.outfitColor];
            accent = Palette.AccentColors[look.accentColor];
            pants = look.outfit == Outfit.Robe ? Dark(outfit) : Color.Lerp(Palette.CharacterSecondary, outfit, 0.25f);
            boots = Palette.Leather;
            eye = Palette.Outline;
            white = Palette.Plaster;

            sheetW = CellW * Columns;
            int sheetH = CellH * Rows;
            px = new Color32[sheetW * sheetH];
            for (int row = 0; row < Rows; row++)
            {
                var dir = (Dir)row;
                if (dir == Dir.Left) continue;
                for (int col = 0; col < Columns; col++)
                {
                    ox = col * CellW;
                    oy = (Rows - 1 - row) * CellH;
                    Draw(dir, Poses[col]);
                    Outline();
                }
            }
            MirrorRow((int)Dir.Right, (int)Dir.Left);

            var tex = new Texture2D(sheetW, sheetH, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "CharacterSheet"
            };
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return tex;
        }

        // ---------- Colour helpers ----------

        static Color Light(Color c) => Color.Lerp(c, Palette.SunLight, 0.32f);
        static Color Dark(Color c) => Color.Lerp(c, Palette.Outline, 0.38f);

        static void P(int x, int y, Color c)
        {
            if (x < 0 || x >= CellW || y < 0 || y >= CellH) return;
            px[(oy + y) * sheetW + ox + x] = c;
        }

        static bool Has(int x, int y) => x >= 0 && x < CellW && y >= 0 && y < CellH && px[(oy + y) * sheetW + ox + x].a > 0;

        static void Fill(int x0, int y0, int x1, int y1, Color c)
        {
            for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) P(x, y, c);
        }

        // Box with a lit left/top edge and a shaded right/bottom edge.
        static void Shade(int x0, int y0, int x1, int y1, Color c)
        {
            Fill(x0, y0, x1, y1, c);
            for (int y = y0; y <= y1; y++) { P(x0, y, Light(c)); P(x1, y, Dark(c)); if (x1 - x0 > 4) P(x1 - 1, y, Color.Lerp(c, Dark(c), 0.5f)); }
            for (int x = x0 + 1; x < x1; x++) { P(x, y1, Light(c)); P(x, y0, Dark(c)); }
        }

        static void Ellipse(float cx, float cy, float rx, float ry, System.Func<float, float, Color> color)
        {
            for (int y = Mathf.FloorToInt(cy - ry); y <= Mathf.CeilToInt(cy + ry); y++)
                for (int x = Mathf.FloorToInt(cx - rx); x <= Mathf.CeilToInt(cx + rx); x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                    if (dx * dx / (rx * rx) + dy * dy / (ry * ry) <= 1f) P(x, y, color(dx, dy));
                }
        }

        // ---------- Figure ----------

        static void Draw(Dir dir, Pose pose)
        {
            bool side = dir == Dir.Right;
            bool back = dir == Dir.Up;
            int b = pose.bob;
            float hcx = side ? 16.5f : 15.5f, hcy = 31f + b;

            // Behind the body: cape, long hair, ponytail.
            if (look.extra == Extra.Umhang && !back) Cape(side, b, false);
            if (!back) HairBehind(side, hcx, hcy);

            Legs(side, pose);

            if (side && !pose.fall) Arm(16 - (pose.jump ? 0 : pose.legPhase * 2), b, pose, true);
            Torso(side, back, b);
            if (back && look.extra == Extra.Umhang) Cape(false, b, true);
            Arms(side, back, b, pose);

            Fill(side ? 15 : 14, 21 + b, side ? 17 : 17, 23 + b, Dark(skin)); // neck
            Head(dir, hcx, hcy);
            if (back) HairBehind(false, hcx, hcy); // long hair and tails drape over the back
        }

        static void Legs(bool side, Pose pose)
        {
            if (look.outfit == Outfit.Robe)
            {
                // Hem of the robe hides the legs; only the boots show.
                int spread = pose.jump ? 0 : pose.legPhase;
                Shade(11 + spread, 1 + (pose.jump ? 2 : 0), 14 + spread, 2 + (pose.jump ? 2 : 0), boots);
                Shade(17 - spread, 1 + (pose.jump ? 2 : 0), 20 - spread, 2 + (pose.jump ? 2 : 0), boots);
                return;
            }
            if (side)
            {
                int f = pose.jump ? 1 : pose.legPhase * 2, k = pose.jump ? -1 : -pose.legPhase * 2, lift = pose.jump ? 3 : 0;
                Leg(14 + k, lift, Dark(pants), true);
                Leg(14 + f, lift, pants, true);
                return;
            }
            int liftL = pose.jump ? 3 : pose.legPhase > 0 ? 2 : 0, liftR = pose.jump ? 3 : pose.legPhase < 0 ? 2 : 0;
            int s = pose.fall ? 1 : 0;
            Leg(12 - s, liftL, pants, false);
            Leg(17 + s, liftR, pants, false);
        }

        static void Leg(int x, int lift, Color c, bool side)
        {
            Shade(x, 3 + lift, x + 2, 10, c);
            Shade(x - (side ? 0 : 1), 1 + lift, x + 2 + (side ? 1 : 0), 3 + lift, boots);
        }

        static void Torso(bool side, bool back, int b)
        {
            int x0 = side ? 12 : 10, x1 = side ? 19 : 21;
            switch (look.outfit)
            {
                case Outfit.Robe:
                    Shade(x0 - 1, 3 + b, x1 + 1, 9 + b, outfit);           // flowing skirt
                    Shade(x0, 10 + b, x1, 20 + b, outfit);
                    Fill(x0, 13 + b, x1, 13 + b, accent);                   // sash
                    if (!back) Fill((x0 + x1) / 2, 4 + b, (x0 + x1) / 2 + (side ? 0 : 1), 19 + b, Light(outfit)); // front seam
                    break;
                case Outfit.Ruestung:
                    Shade(x0, 10 + b, x1, 20 + b, Palette.Steel);
                    if (!back && !side) Shade(14, 9 + b, 17, 19 + b, outfit);   // tabard
                    if (side) Shade(x0 + 2, 9 + b, x0 + 4, 19 + b, outfit);
                    Fill(x0, 12 + b, x1, 12 + b, boots);                    // belt
                    if (!back && !side) P(15, 12 + b, accent);
                    Shade(x0 - 1, 9 + b, x1 + 1, 10 + b, Dark(Palette.Steel)); // fauld
                    break;
                default:
                    Shade(x0, 11 + b, x1, 20 + b, outfit);
                    Shade(x0 - 1, 9 + b, x1 + 1, 11 + b, Dark(outfit));     // hem flare
                    Fill(x0, 13 + b, x1, 14 + b, accent);                   // belt
                    if (!back && !side) { P(15, 13 + b, white); P(16, 13 + b, white); }
                    if (!back) Fill(side ? x1 - 2 : 14, 19 + b, side ? x1 : 17, 20 + b, Light(outfit)); // collar
                    break;
            }
            if (look.outfit == Outfit.Ruestung && !back)
            {
                // Shoulder plates.
                if (side) Shade(13, 17 + b, 18, 21 + b, Palette.Steel);
                else { Shade(7, 17 + b, 11, 21 + b, Palette.Steel); Shade(20, 17 + b, 24, 21 + b, Palette.Steel); }
            }
        }

        static void Arms(bool side, bool back, int b, Pose pose)
        {
            if (side)
            {
                if (pose.fall) { Shade(16, 17 + b, 24, 18 + b, Sleeve()); P(25, 17 + b, skin); P(25, 18 + b, skin); }
                else Arm(16 + (pose.jump ? 0 : pose.legPhase * 2), b, pose, false);
                return;
            }
            if (pose.fall)
            {
                Shade(3, 17 + b, 9, 18 + b, Sleeve()); P(2, 17 + b, skin); P(2, 18 + b, skin);
                Shade(22, 17 + b, 28, 18 + b, Sleeve()); P(29, 17 + b, skin); P(29, 18 + b, skin);
                return;
            }
            int swing = pose.jump ? 0 : pose.legPhase;
            Arm(8, b - swing, pose, false);
            Arm(22, b + swing, pose, false);
        }

        static Color Sleeve() => look.outfit == Outfit.Ruestung ? Palette.Steel : outfit;

        static void Arm(int x, int b, Pose pose, bool behind)
        {
            Color c = behind ? Dark(Sleeve()) : Sleeve();
            if (pose.jump)
            {
                Shade(x, 20 + b, x + 1, 27 + b, c);
                Fill(x, 28 + b, x + 1, 29 + b, skin);
                return;
            }
            Shade(x, 12 + b, x + 1, 20 + b, c);
            Fill(x, 10 + b, x + 1, 11 + b, behind ? Dark(skin) : skin);
        }

        static void Cape(bool side, int b, bool frontLayer)
        {
            Color c = accent;
            if (frontLayer) { Shade(9, 4 + b, 22, 21 + b, c); Fill(9, 4 + b, 22, 4 + b, Dark(c)); return; }
            if (side) Shade(7, 6 + b, 12, 21 + b, Dark(c));
            else { Shade(6, 7 + b, 8, 20 + b, Dark(c)); Shade(23, 7 + b, 25, 20 + b, Dark(c)); }
        }

        // Long hair, ponytail and hood seen from the sides or the back.
        static void HairBehind(bool side, float cx, float cy)
        {
            int y = (int)cy;
            switch (look.hair)
            {
                case HairStyle.Lang:
                    if (side) Shade(8, 15, 13, y, hair);
                    else { Shade(6, 15, 9, y - 1, hair); Shade(22, 15, 25, y - 1, hair); Shade(9, 14, 22, y - 4, hair); }
                    break;
                case HairStyle.Zopf:
                    if (side) { Shade(5, 19, 8, y + 2, hair); P(8, y + 1, accent); }
                    else { Shade(14, 15, 17, y - 4, hair); Fill(14, y - 5, 17, y - 5, accent); }
                    break;
            }
        }

        static void Head(Dir dir, float cx, float cy)
        {
            bool side = dir == Dir.Right, back = dir == Dir.Up;
            const float rx = 8f, ry = 7.6f;

            if (look.hair == HairStyle.Kapuze)
            {
                Color hood = look.outfit == Outfit.Ruestung ? Dark(outfit) : outfit;
                Ellipse(cx, cy + 0.5f, rx + 1.2f, ry + 1.3f, (dx, dy) => dx > 3f ? Dark(hood) : dy > 4f && dx < -2f ? Light(hood) : hood);
                if (!back) Ellipse(cx + (side ? 2.5f : 0f), cy - 0.8f, side ? 5f : 6f, 5.6f, (dx, dy) => dx > 3f ? Dark(skin) : skin);
            }
            else
            {
                // Face.
                Ellipse(cx, cy, rx, ry, (dx, dy) => dx > 4.5f || dy < -6f ? Dark(skin) : skin);
            }

            if (!back) Face(side, cx, cy);
            HairOnHead(dir, cx, cy, rx, ry);
            HeadGear(dir, cx, cy, rx, ry);
        }

        static void Face(bool side, float cx, float cy)
        {
            int y = (int)cy;
            if (side)
            {
                int ex = (int)cx + 4;
                Fill(ex, y - 3, ex + 1, y - 1, eye); P(ex, y - 1, white);
                Fill(ex - 1, y + 1, ex + 1, y + 1, Dark(hair));             // brow
                P((int)cx + 8, y - 2, skin);                                 // nose
                P((int)cx + 6, y - 5, Dark(skin));                           // mouth
                P(ex - 2, y - 4, Color.Lerp(skin, Palette.Life, 0.35f));     // blush
                return;
            }
            int l = (int)cx - 4, r = (int)cx + 2;
            foreach (int ex in new[] { l, r })
            {
                Fill(ex, y - 3, ex + 1, y - 1, eye);
                P(ex, y - 1, white);                                         // catch-light
                Fill(ex, y + 1, ex + 1, y + 1, Dark(hair));                  // brow
            }
            P((int)cx, y - 5, Dark(skin));                                   // mouth
            P((int)cx - 1, y - 5, Dark(skin));
            P(l - 1, y - 4, Color.Lerp(skin, Palette.Life, 0.35f));          // blush
            P(r + 2, y - 4, Color.Lerp(skin, Palette.Life, 0.35f));
        }

        static void HairOnHead(Dir dir, float cx, float cy, float rx, float ry)
        {
            if (look.hair == HairStyle.Kapuze)
            {
                // A fringe peeking out under the hood.
                if (dir != Dir.Up) for (int x = (int)cx - 3; x <= (int)cx + 3; x++) if (x % 2 == 0) P(x + (dir == Dir.Right ? 2 : 0), (int)cy + 4, hair);
                return;
            }
            bool side = dir == Dir.Right, back = dir == Dir.Up;
            Color hl = Light(hair), dk = Dark(hair);
            for (int y = Mathf.FloorToInt(cy - ry - 1); y <= Mathf.CeilToInt(cy + ry + 1); y++)
                for (int x = Mathf.FloorToInt(cx - rx - 1); x <= Mathf.CeilToInt(cx + rx + 1); x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                    float e = dx * dx / ((rx + 0.8f) * (rx + 0.8f)) + dy * dy / ((ry + 0.8f) * (ry + 0.8f));
                    if (e > 1f) continue;
                    bool isHair;
                    if (back) isHair = true;
                    else if (side) isHair = dy > 1.5f || dx < -1f || (dy > -1f && dx < 2f && dy > 0.5f);
                    else
                    {
                        bool fringe = dy > 1.5f + ((x % 3 == 0) ? 1.2f : 0f);
                        bool sides = Mathf.Abs(dx) > 6f && dy > -3.5f;
                        isHair = fringe || sides;
                    }
                    if (!isHair) continue;
                    Color c = dx > 4f ? dk : (dy > 4.5f && dx < 0f) ? hl : hair;
                    if (dy > 4.5f && dx < -2f && ((x + y) % 4 == 0)) c = Light(hl);  // shine streak
                    P(x, y, c);
                }

            if (look.hair == HairStyle.Stachelig)
            {
                int top = Mathf.CeilToInt(cy + ry);
                for (int s = -2; s <= 2; s++)
                {
                    int sx = (int)cx + s * 3 + (side ? -1 : 0);
                    for (int h = 0; h < 4 - Mathf.Abs(s) / 2; h++)
                        for (int w = -1 + h / 2; w <= 1 - h / 2; w++)
                            P(sx + w, top + h, h == 0 ? hair : (s < 0 ? hl : hair));
                }
                if (side) for (int h = 0; h < 4; h++) Fill((int)cx - 9 - h, (int)cy + 2 - h, (int)cx - 8, (int)cy + 3 - h, dk);
            }
        }

        static void HeadGear(Dir dir, float cx, float cy, float rx, float ry)
        {
            int y = (int)cy;
            switch (look.extra)
            {
                case Extra.Stirnband:
                    if (look.hair == HairStyle.Kapuze) break;
                    for (int x = (int)(cx - rx); x <= (int)(cx + rx); x++)
                        if (Has(x, y + 3)) P(x, y + 3, x > cx + 4 ? Dark(accent) : accent);
                    if (dir == Dir.Up || dir == Dir.Right) { P((int)cx - 6, y + 2, accent); P((int)cx - 7, y + 1, accent); }
                    break;
                case Extra.Hut:
                    Color hat = Dark(outfit);
                    int top = Mathf.CeilToInt(cy + ry);
                    Shade((int)(cx - rx) - 2, top - 2, (int)(cx + rx) + 2, top - 1, hat);  // brim
                    Shade((int)cx - 5, top, (int)cx + 5, top + 4, hat);                    // crown
                    Fill((int)cx - 5, top, (int)cx + 5, top, accent);                       // band
                    P((int)cx + 6, top + 3, Light(accent));                                 // feather tip
                    P((int)cx + 7, top + 4, accent);
                    break;
            }
        }

        // ---------- Outline and mirroring ----------

        static void Outline()
        {
            var solid = new bool[CellW, CellH];
            for (int y = 0; y < CellH; y++) for (int x = 0; x < CellW; x++) solid[x, y] = Has(x, y);
            for (int y = 0; y < CellH; y++)
                for (int x = 0; x < CellW; x++)
                {
                    if (solid[x, y]) continue;
                    if ((x > 0 && solid[x - 1, y]) || (x < CellW - 1 && solid[x + 1, y]) ||
                        (y > 0 && solid[x, y - 1]) || (y < CellH - 1 && solid[x, y + 1]))
                        P(x, y, Palette.Outline);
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

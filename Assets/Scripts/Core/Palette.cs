using UnityEngine;

namespace ProjectFantasy
{
    // ART BIBLE — "Sunlit Kingdom"
    // Style: Sunlit storybook kingdom diorama — matte, chunky stone and timber architecture,
    //        soft-lit low-detail geometry that lets pixel-art characters pop against it.
    // Mood:  Late-afternoon sun from the south-west, warm key light, cool blue-slate shadow
    //        bounce, light haze swallowing the distance.
    //
    // Every color in the project reads from here (materials, fog, lights, UI, VFX).
    public static class Palette
    {
        // Ground
        public static readonly Color Meadow = Hex("#6E9A4B");
        public static readonly Color MeadowDark = Hex("#557A3A");
        public static readonly Color Cobble = Hex("#B8A27E");
        public static readonly Color Earth = Hex("#4A3A2C");

        // Architecture
        public static readonly Color Plaster = Hex("#E6D8BC");
        public static readonly Color Timber = Hex("#6B4A2F");
        public static readonly Color CastleStone = Hex("#9C968A");
        public static readonly Color CastleStoneDark = Hex("#7D786E");
        public static readonly Color RoofTerracotta = Hex("#B5523B");

        // Nature
        public static readonly Color Foliage = Hex("#3F6B3A");
        public static readonly Color Bark = Hex("#5A3F2A");

        // Light and air
        public static readonly Color Shadow = Hex("#5D6B8A");
        public static readonly Color Sky = Hex("#9FC3DD");
        public static readonly Color Haze = Hex("#C9D6DE");
        public static readonly Color SunLight = Hex("#FFE4C2");

        // Characters and highlights
        public static readonly Color CharacterPrimary = Hex("#3E6FB0");   // tunic
        public static readonly Color CharacterSecondary = Hex("#2F4A73"); // trousers
        public static readonly Color Skin = Hex("#E8B88A");
        public static readonly Color Hair = Hex("#6B3E26");
        public static readonly Color Leather = Hex("#5A3F2A");            // boots
        public static readonly Color Outline = Hex("#2A2233");            // pixel-art outline

        // Cosmetic outfit variants (bots and later skins)
        public static readonly Color TunicRed = Hex("#A8443A");
        public static readonly Color TunicGreen = Hex("#4E7A3A");
        public static readonly Color TunicPurple = Hex("#6E4FA0");
        public static readonly Color HairBlond = Hex("#C9A050");
        public static readonly Color HairBlack = Hex("#2E2630");
        public static readonly Color Accent = Hex("#F2C14E");

        // Combat and loot
        public static readonly Color Steel = Hex("#C9CFD6");      // blades, armor
        public static readonly Color Fire = Hex("#FF8A3D");       // fire magic, explosions
        public static readonly Color Magic = Hex("#8F6BFF");      // mana
        public static readonly Color Life = Hex("#D9534F");       // health bar, potions
        public static readonly Color Straw = Hex("#D9B86A");      // training dummies
        public static readonly Color UiPanel = Hex("#1E1B2B");    // HUD backgrounds

        // Terrain: mountain cliffs and the canyon
        public static readonly Color Cliff = Hex("#7F7566");
        public static readonly Color CliffDark = Hex("#5E5649");
        public static readonly Color CanyonRock = Hex("#A8613F");
        public static readonly Color CanyonRockDark = Hex("#7E4630");
        public static readonly Color Sand = Hex("#CFAE7A");

        // Character customization choices (index order is what the menu shows)
        public static readonly Color[] SkinTones = { Hex("#F2C9A0"), Hex("#E0A97A"), Hex("#B97E52"), Hex("#7C5236") };
        public static readonly Color[] HairColors = { Hex("#6B3E26"), Hex("#2E2630"), Hex("#C9A050"), Hex("#C9CCD6"), Hex("#A8443A"), Hex("#3E5A9A") };
        public static readonly Color[] OutfitColors = { Hex("#3E6FB0"), Hex("#A8443A"), Hex("#4E7A3A"), Hex("#6E4FA0"), Hex("#E6D8BC"), Hex("#6B4A2F") };
        public static readonly Color[] AccentColors = { Hex("#F2C14E"), Hex("#C9CFD6"), Hex("#D9534F"), Hex("#8F6BFF") };

        static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }
    }
}

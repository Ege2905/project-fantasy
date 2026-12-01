using System;
using UnityEngine;

namespace ProjectFantasy.Characters
{
    public enum HairStyle { Kurz, Lang, Zopf, Stachelig, Kapuze }
    public enum Outfit { Tunika, Robe, Ruestung }
    public enum Extra { Nichts, Stirnband, Hut, Umhang }

    // How a fighter looks. Purely cosmetic: every combination plays the same.
    // Colour fields are indices into the Palette's customization arrays.
    [Serializable]
    public struct CharacterAppearance
    {
        public HairStyle hair;
        public int hairColor;
        public int skinTone;
        public Outfit outfit;
        public int outfitColor;
        public int accentColor;
        public Extra extra;

        public static CharacterAppearance Default => new CharacterAppearance
        {
            hair = HairStyle.Kurz, hairColor = 0, skinTone = 0, outfit = Outfit.Tunika,
            outfitColor = 0, accentColor = 0, extra = Extra.Stirnband
        };

        public static CharacterAppearance Random(System.Random rng)
        {
            return new CharacterAppearance
            {
                hair = (HairStyle)rng.Next(Enum.GetValues(typeof(HairStyle)).Length),
                hairColor = rng.Next(Palette.HairColors.Length),
                skinTone = rng.Next(Palette.SkinTones.Length),
                outfit = (Outfit)rng.Next(Enum.GetValues(typeof(Outfit)).Length),
                outfitColor = rng.Next(Palette.OutfitColors.Length),
                accentColor = rng.Next(Palette.AccentColors.Length),
                extra = (Extra)rng.Next(Enum.GetValues(typeof(Extra)).Length),
            };
        }

        public CharacterAppearance Clamped()
        {
            var a = this;
            a.hairColor = Mod(a.hairColor, Palette.HairColors.Length);
            a.skinTone = Mod(a.skinTone, Palette.SkinTones.Length);
            a.outfitColor = Mod(a.outfitColor, Palette.OutfitColors.Length);
            a.accentColor = Mod(a.accentColor, Palette.AccentColors.Length);
            return a;
        }

        static int Mod(int v, int n) => ((v % n) + n) % n;
    }

    // The player's chosen look, kept between sessions.
    public static class AppearanceStore
    {
        const string Key = "ProjectFantasy.Appearance";

        public static CharacterAppearance Load()
        {
            var json = PlayerPrefs.GetString(Key, "");
            if (string.IsNullOrEmpty(json)) return CharacterAppearance.Default;
            try { return JsonUtility.FromJson<CharacterAppearance>(json).Clamped(); }
            catch (Exception) { return CharacterAppearance.Default; }
        }

        public static void Save(CharacterAppearance a)
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(a.Clamped()));
            PlayerPrefs.Save();
        }
    }
}

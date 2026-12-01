using System.IO;
using ProjectFantasy.Characters;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectFantasy.EditorTools
{
    // Saves the default look as Hero_Sheet.png and sets up M_Hero, the lit alpha-clipped sprite
    // material every fighter's generated sheet is put on. The sheets themselves are painted at
    // runtime by CharacterSpriteBuilder from each fighter's CharacterAppearance.
    public static class HeroSpriteGenerator
    {
        public const string SheetPath = "Assets/Art/Characters/Hero_Sheet.png";
        public const string MaterialPath = "Assets/Art/Characters/M_Hero.mat";

        public static string MaterialPathFor(string suffix) => MaterialPath;

        [MenuItem("Project Fantasy/Generate Hero Sprite")]
        static void Menu() => Debug.Log(Generate());

        public static string Generate()
        {
            var tex = CharacterSpriteBuilder.Build(CharacterAppearance.Default);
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

            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (mat == null)
            {
                mat = new Material(GraphicsSettings.currentRenderPipeline.defaultMaterial);
                AssetDatabase.CreateAsset(mat, MaterialPath);
            }
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(SheetPath));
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

            // Older fixed-colour variants are replaced by runtime-built looks.
            foreach (var old in new[] { "_Red", "_Green", "_Purple" })
            {
                AssetDatabase.DeleteAsset($"Assets/Art/Characters/Hero_Sheet{old}.png");
                AssetDatabase.DeleteAsset($"Assets/Art/Characters/M_Hero{old}.mat");
            }
            AssetDatabase.SaveAssets();
            return $"Hero sheet -> {SheetPath}, material {MaterialPath}";
        }
    }
}

using ProjectFantasy.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ProjectFantasy.EditorTools
{
    // The HD-2D "filter": tilt-shift depth of field, warm bloom, split toning (warm lights, cool
    // shadows), gentle grading, vignette and a touch of film grain, plus drifting motes.
    public static class AtmosphereSetup
    {
        const string MotesMaterialPath = "Assets/Materials/Palette/M_Motes.mat";

        // Distance from the follow camera to the character it frames (offset 0, 11, -14).
        static readonly float FocusDistance = new Vector2(11f, 14f).magnitude;

        public static void ApplyPostProcessing(string profilePath) => ApplyPostProcessing(profilePath, FocusDistance);

        public static void ApplyPostProcessing(string profilePath, float focusDistance)
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, profilePath);
            }

            var tm = Get<Tonemapping>(profile);
            Set(tm.mode, TonemappingMode.ACES);

            var bloom = Get<Bloom>(profile);
            Set(bloom.threshold, 0.9f);
            Set(bloom.intensity, 0.9f);
            Set(bloom.scatter, 0.75f);
            Set(bloom.tint, Palette.SunLight);

            // Tilt-shift: everything in front of and behind the character's plane softens, so the
            // world reads as a miniature diorama.
            var dof = Get<DepthOfField>(profile);
            Set(dof.mode, DepthOfFieldMode.Bokeh);
            Set(dof.focusDistance, focusDistance);
            Set(dof.focalLength, 150f);
            Set(dof.aperture, 2.2f);
            Set(dof.bladeCount, 6);
            Set(dof.bladeCurvature, 1f);

            var ca = Get<ColorAdjustments>(profile);
            Set(ca.contrast, 14f);
            Set(ca.saturation, 12f);
            Set(ca.postExposure, 0.1f);

            var wb = Get<WhiteBalance>(profile);
            Set(wb.temperature, 8f);
            Set(wb.tint, 2f);

            var split = Get<SplitToning>(profile);
            Set(split.shadows, Palette.Shadow);
            Set(split.highlights, Palette.SunLight);
            Set(split.balance, -15f);

            var vig = Get<Vignette>(profile);
            Set(vig.intensity, 0.32f);
            Set(vig.smoothness, 0.5f);
            Set(vig.color, Palette.Outline);

            var grain = Get<FilmGrain>(profile);
            Set(grain.type, FilmGrainLookup.Thin1);
            Set(grain.intensity, 0.18f);
            Set(grain.response, 0.8f);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
        }

        public static void CreateAmbientMotes()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MotesMaterialPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Sprites/Default"));
                AssetDatabase.CreateAsset(mat, MotesMaterialPath);
            }
            mat.color = Color.white;
            EditorUtility.SetDirty(mat);

            var go = new GameObject("AmbientMotes");
            var ps = go.AddComponent<ParticleSystem>();
            AmbientMotes.Configure(ps, mat);
            go.AddComponent<AmbientMotes>();
        }

        static T Get<T>(VolumeProfile p) where T : VolumeComponent
        {
            if (!p.TryGet(out T c))
            {
                c = p.Add<T>(true);
                AssetDatabase.AddObjectToAsset(c, p);
            }
            c.active = true;
            return c;
        }

        static void Set<TV>(VolumeParameter<TV> p, TV value)
        {
            p.overrideState = true;
            p.value = value;
        }
    }
}

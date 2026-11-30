using System.Collections.Generic;
using UnityEngine;

namespace ProjectFantasy.World
{
    // Pairs each opaque material with a transparent twin used while an occluder is faded.
    // Authored as assets (not created at runtime) so the transparent shader variant ships in builds.
    // Lives in Resources/FadeMaterials.asset; built by the map generator.
    [CreateAssetMenu(menuName = "Project Fantasy/Fade Material Library")]
    public class FadeMaterialLibrary : ScriptableObject
    {
        public const string ResourcePath = "FadeMaterials";

        public List<Material> opaque = new List<Material>();
        public List<Material> faded = new List<Material>();

        Dictionary<Material, Material> lookup;

        static FadeMaterialLibrary instance;
        public static FadeMaterialLibrary Instance => instance != null ? instance : (instance = Resources.Load<FadeMaterialLibrary>(ResourcePath));

        public Material FadedFor(Material m)
        {
            if (m == null) return null;
            if (lookup == null)
            {
                lookup = new Dictionary<Material, Material>();
                for (int i = 0; i < Mathf.Min(opaque.Count, faded.Count); i++)
                    if (opaque[i] != null && faded[i] != null) lookup[opaque[i]] = faded[i];
            }
            return lookup.TryGetValue(m, out var f) ? f : null;
        }

        void OnValidate() => lookup = null;
    }
}

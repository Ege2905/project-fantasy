using System.Collections.Generic;
using UnityEngine;

namespace ProjectFantasy.World
{
    // A group of static renderers (a house, a wall side, a tower, a tree) that fades out
    // as one piece while it hides the view target from the camera. Driven by OcclusionFader.
    public class Occluder : MonoBehaviour
    {
        public static readonly List<Occluder> All = new List<Occluder>();

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        public Bounds WorldBounds { get; private set; }
        public float Alpha => alpha;
        [System.NonSerialized] public bool wantFaded;

        Renderer[] renderers;
        Material[] originals;
        Material[] fadedMaterials;
        Color[] colors;
        Building building;
        MaterialPropertyBlock block;
        float alpha = 1f;
        bool usingFaded;

        void OnEnable()
        {
            CacheRenderers();
            All.Add(this);
        }

        void OnDisable()
        {
            All.Remove(this);
            alpha = 1f;
            if (usingFaded) SwapBack();
        }

        void CacheRenderers()
        {
            building = GetComponent<Building>();
            renderers = GetComponentsInChildren<Renderer>(true);
            originals = new Material[renderers.Length];
            fadedMaterials = new Material[renderers.Length];
            colors = new Color[renderers.Length];
            var lib = FadeMaterialLibrary.Instance;
            bool any = false;
            var b = new Bounds();
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                originals[i] = r.sharedMaterial;
                fadedMaterials[i] = lib != null ? lib.FadedFor(originals[i]) : null;
                colors[i] = originals[i] != null && originals[i].HasProperty(BaseColorId) ? originals[i].GetColor(BaseColorId) : Color.white;
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
            WorldBounds = b;
        }

        // The building the target is standing in is already cut away; never fade it on top.
        public bool IgnoreFor(Transform target) => building != null && building.CurrentLevel != Building.Outside;

        public void Tick(float step, float fadedAlpha)
        {
            float target = wantFaded ? fadedAlpha : 1f;
            if (Mathf.Approximately(alpha, target)) return;
            alpha = Mathf.MoveTowards(alpha, target, step);

            if (alpha >= 0.999f)
            {
                alpha = 1f;
                SwapBack();
                return;
            }
            if (!usingFaded) SwapToFaded();

            block ??= new MaterialPropertyBlock();
            for (int i = 0; i < renderers.Length; i++)
            {
                if (fadedMaterials[i] == null || renderers[i] == null) continue;
                var c = colors[i];
                c.a = alpha;
                block.SetColor(BaseColorId, c);
                renderers[i].SetPropertyBlock(block);
            }
        }

        void SwapToFaded()
        {
            for (int i = 0; i < renderers.Length; i++)
                if (fadedMaterials[i] != null && renderers[i] != null) renderers[i].sharedMaterial = fadedMaterials[i];
            usingFaded = true;
        }

        void SwapBack()
        {
            if (!usingFaded) return;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null || fadedMaterials[i] == null) continue;
                renderers[i].sharedMaterial = originals[i];
                renderers[i].SetPropertyBlock(null);
            }
            usingFaded = false;
        }
    }
}

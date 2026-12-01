using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ProjectFantasy.World
{
    // The HD-2D pixel filter: renders the 3D world at a lower resolution and scales it up with
    // nearest-neighbour sampling, so the world's pixels match the size of the sprites' pixels.
    // UI is drawn afterwards at full resolution and stays sharp. F2 toggles it.
    // The pipeline asset is shared, so the original values are restored when this turns off.
    public class PixelFilter : MonoBehaviour
    {
        [Range(0.25f, 1f)] public float renderScale = 0.5f;
        public bool startEnabled = true;

        UniversalRenderPipelineAsset urp;
        float originalScale = 1f;
        UpscalingFilterSelection originalFilter;
        bool applied;

        public bool IsOn => applied;

        void OnEnable()
        {
            urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp == null) return;
            originalScale = urp.renderScale;
            originalFilter = urp.upscalingFilter;
            if (startEnabled) Apply(true);
        }

        void OnDisable() => Apply(false);
        void OnApplicationQuit() => Apply(false);

        void Update()
        {
            var k = Keyboard.current;
            if (k != null && k.f2Key.wasPressedThisFrame) Apply(!applied);
        }

        public void Apply(bool on)
        {
            if (urp == null) return;
            urp.renderScale = on ? renderScale : originalScale;
            urp.upscalingFilter = on ? UpscalingFilterSelection.Point : originalFilter;
            applied = on;
        }
    }
}

using UnityEngine;

namespace ProjectFantasy.World
{
    // Slow pollen and dust drifting through the sunlight around the view target: tiny square
    // "pixels" in palette colours that fade in and out. Makes the diorama feel alive.
    [RequireComponent(typeof(ParticleSystem))]
    public class AmbientMotes : MonoBehaviour
    {
        public Vector3 offset = new Vector3(0f, 2.5f, 4f);

        void LateUpdate()
        {
            var t = ViewTarget.Current;
            if (t != null) transform.position = t.position + offset;
        }

        // Configures the particle system in code so the look lives in one place.
        public static void Configure(ParticleSystem ps, Material material)
        {
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 10f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.1f);
            main.maxParticles = 120;
            main.startColor = new ParticleSystem.MinMaxGradient(Palette.SunLight, Palette.Accent);
            main.gravityModifier = -0.004f;

            var emission = ps.emission;
            emission.rateOverTime = 9f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(34f, 6f, 26f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.35f;
            noise.frequency = 0.25f;
            noise.scrollSpeed = 0.1f;

            var color = ps.colorOverLifetime;
            color.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Palette.SunLight, 0f), new GradientColorKey(Palette.Accent, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.75f, 0.25f), new GradientAlphaKey(0.75f, 0.75f), new GradientAlphaKey(0f, 1f) });
            color.color = g;

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }
    }
}

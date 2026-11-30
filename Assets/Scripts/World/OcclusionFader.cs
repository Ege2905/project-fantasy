using UnityEngine;

namespace ProjectFantasy.World
{
    // On the camera: fades every Occluder that stands between the camera and the view target.
    // Tests a few points along the target's height against each occluder's bounds.
    [RequireComponent(typeof(Camera))]
    public class OcclusionFader : MonoBehaviour
    {
        [Range(0f, 1f)] public float fadedAlpha = 0.28f;
        [Tooltip("Alpha change per second.")]
        public float fadeSpeed = 5f;
        [Tooltip("Heights above the target's feet that must stay visible.")]
        public float[] sampleHeights = { 0.3f, 1.0f, 1.7f };
        [Tooltip("Ignore hits this close to the target (the ground it stands on, a wall it leans on).")]
        public float clearance = 0.5f;

        public int FadedCount { get; private set; }

        void LateUpdate()
        {
            var target = ViewTarget.Current;
            var all = Occluder.All;
            for (int i = 0; i < all.Count; i++) all[i].wantFaded = false;

            if (target != null)
            {
                Vector3 cam = transform.position;
                foreach (float h in sampleHeights)
                {
                    Vector3 point = target.position + Vector3.up * h;
                    Vector3 dir = point - cam;
                    float dist = dir.magnitude;
                    if (dist < 0.01f) continue;
                    var ray = new Ray(cam, dir / dist);
                    for (int i = 0; i < all.Count; i++)
                    {
                        var occ = all[i];
                        if (occ.wantFaded || occ.IgnoreFor(target)) continue;
                        if (occ.WorldBounds.Contains(point)) continue;
                        if (occ.WorldBounds.IntersectRay(ray, out float hit) && hit < dist - clearance)
                            occ.wantFaded = true;
                    }
                }
            }

            float step = fadeSpeed * Time.deltaTime;
            int faded = 0;
            for (int i = 0; i < all.Count; i++)
            {
                all[i].Tick(step, fadedAlpha);
                if (all[i].Alpha < 0.999f) faded++;
            }
            FadedCount = faded;
        }
    }
}

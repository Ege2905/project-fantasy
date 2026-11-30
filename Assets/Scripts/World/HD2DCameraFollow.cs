using UnityEngine;

namespace ProjectFantasy.World
{
    // Tilted top-down HD-2D camera that follows the ViewTarget.
    // Offset and pitch are chosen so the target sits in the center of the frame.
    [RequireComponent(typeof(Camera))]
    public class HD2DCameraFollow : MonoBehaviour
    {
        public Vector3 offset = new Vector3(0f, 11f, -14f);
        [Range(10f, 80f)] public float pitch = 38f;
        public float smoothTime = 0.12f;

        Vector3 velocity;

        void Start() => SnapToTarget();

        void LateUpdate()
        {
            var target = ViewTarget.Current;
            if (target == null) return;
            transform.position = Vector3.SmoothDamp(transform.position, target.position + offset, ref velocity, smoothTime);
            transform.rotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        public void SnapToTarget()
        {
            var target = ViewTarget.Current;
            if (target == null) return;
            transform.position = target.position + offset;
            transform.rotation = Quaternion.Euler(pitch, 0f, 0f);
            velocity = Vector3.zero;
        }
    }
}

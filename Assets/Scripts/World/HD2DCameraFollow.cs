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
        [Tooltip("Height above the target's pivot (feet) that sits in the frame center.")]
        public float focusHeight = 0.9f;

        Vector3 velocity;
        Vector3 smoothed;
        float shakeAmount, shakeTime, shakeDuration;

        void Start() => SnapToTarget();

        Vector3 Goal(Transform target) => target.position + Vector3.up * focusHeight + offset;

        // Short positional shake, e.g. on a musket shot or a hit taken.
        public void Shake(float amount, float duration)
        {
            shakeAmount = Mathf.Max(shakeAmount * (1f - shakeTime / Mathf.Max(0.01f, shakeDuration)), amount);
            shakeDuration = duration;
            shakeTime = 0f;
        }

        void LateUpdate()
        {
            var target = ViewTarget.Current;
            if (target == null) return;
            if (smoothed == Vector3.zero) smoothed = Goal(target);
            smoothed = Vector3.SmoothDamp(smoothed, Goal(target), ref velocity, smoothTime);
            Vector3 shake = Vector3.zero;
            if (shakeTime < shakeDuration)
            {
                shakeTime += Time.deltaTime;
                float k = 1f - shakeTime / shakeDuration;
                shake = Random.insideUnitSphere * shakeAmount * k * k;
            }
            transform.position = smoothed + shake;
            transform.rotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        public void SnapToTarget()
        {
            var target = ViewTarget.Current;
            if (target == null) return;
            transform.position = smoothed = Goal(target);
            transform.rotation = Quaternion.Euler(pitch, 0f, 0f);
            velocity = Vector3.zero;
        }
    }
}

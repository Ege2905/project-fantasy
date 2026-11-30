using UnityEngine;

namespace ProjectFantasy.World
{
    // Marks what the camera follows and what buildings react to (the local player).
    public class ViewTarget : MonoBehaviour
    {
        public static Transform Current { get; private set; }

        void OnEnable() => Current = transform;

        void OnDisable()
        {
            if (Current == transform) Current = null;
        }
    }
}

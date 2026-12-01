using UnityEngine;

namespace ProjectFantasy.Characters
{
    // Shows a fighter's sheet on a billboard quad in the main menu: walks in place and slowly
    // turns through all four directions so every side of the outfit can be judged.
    public class MenuCharacterPreview : MonoBehaviour
    {
        public Renderer quad;
        public float width = 1.2f, height = 1.8f;
        public float turnEvery = 1.8f;
        public float walkFps = 8f;
        [Range(0f, 1f)] public float tilt = 0.25f;

        static readonly int[] FacingOrder = { 0, 2, 1, 3 }; // Down, Right, Up, Left
        MaterialPropertyBlock block;
        float pinnedUntil;
        int pinnedRow = -1;

        // Briefly face the camera after an edit, so the change is seen from the front.
        public void ShowFront(float seconds = 1.2f)
        {
            pinnedRow = 0;
            pinnedUntil = Time.time + seconds;
        }

        void LateUpdate()
        {
            if (quad == null) return;
            int row = Time.time < pinnedUntil ? pinnedRow : FacingOrder[(int)(Time.time / turnEvery) % 4];
            int col = Time.time < pinnedUntil ? (int)(Time.time * 1.6f) % 2 : 2 + (int)(Time.time * walkFps) % 4;
            block ??= new MaterialPropertyBlock();
            quad.GetPropertyBlock(block);
            block.SetVector("_BaseMap_ST", new Vector4(1f / 8f, 1f / 4f, col / 8f, (3 - row) / 4f));
            quad.SetPropertyBlock(block);

            var cam = Camera.main;
            float pitch = cam != null ? Mathf.DeltaAngle(0f, cam.transform.eulerAngles.x) : 0f;
            float yaw = cam != null ? cam.transform.eulerAngles.y : 0f;
            float sp = pitch * tilt;
            float h = height / Mathf.Max(0.75f, Mathf.Cos((pitch - sp) * Mathf.Deg2Rad));
            var rot = Quaternion.Euler(sp, yaw, 0f);
            quad.transform.rotation = rot;
            quad.transform.localScale = new Vector3(width, h, 1f);
            quad.transform.position = transform.position + rot * (Vector3.up * (h * 0.5f));
        }
    }
}

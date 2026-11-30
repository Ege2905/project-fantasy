using UnityEngine;

namespace ProjectFantasy.Characters
{
    // Shows the character's pixel-art sheet on a camera-facing quad (HD-2D billboard)
    // and picks the frame from movement state. Adds squash on landing, stretch on jumping.
    // Sheet layout matches HeroSpriteGenerator: 8 columns x 4 rows (Down, Up, Right, Left).
    public class PlayerSpriteView : MonoBehaviour
    {
        public PlayerCharacter character;
        public Renderer quad;

        [Header("Sheet")]
        public int columns = 8;
        public int rows = 4;

        [Header("Size (world units)")]
        public float width = 1.2f;
        public float height = 1.8f;

        [Header("Billboard")]
        [Tooltip("0 = upright sprite, 1 = fully facing the camera. A small tilt keeps the sprite's top " +
                 "from sinking into walls right behind the character.")]
        [Range(0f, 1f)] public float tilt = 0.25f;

        [Header("Animation")]
        public float walkFps = 9f;
        public float idleFps = 1.6f;
        public float squashDuration = 0.14f;

        const int IdleCol = 0, WalkCol = 2, JumpCol = 6, FallCol = 7;

        MaterialPropertyBlock block;
        float walkPhase;
        float squashTime = 1f;
        Vector2 squashScale = Vector2.one;
        int lastFrame = -1;

        void OnEnable()
        {
            if (character == null) character = GetComponentInParent<PlayerCharacter>();
            if (character != null)
            {
                character.Jumped += OnJumped;
                character.Landed += OnLanded;
            }
        }

        void OnDisable()
        {
            if (character != null)
            {
                character.Jumped -= OnJumped;
                character.Landed -= OnLanded;
            }
        }

        void OnJumped() => StartSquash(new Vector2(0.88f, 1.12f));

        void OnLanded(float impact) => StartSquash(Vector2.Lerp(new Vector2(1.08f, 0.92f), new Vector2(1.18f, 0.8f), Mathf.InverseLerp(4f, 14f, impact)));

        void StartSquash(Vector2 scale)
        {
            squashScale = scale;
            squashTime = 0f;
        }

        void LateUpdate()
        {
            if (character == null || quad == null) return;

            // Defeated (movement switched off): toppled onto its side, still facing the camera so the
            // body reads as lying down (a sprite laid flat on the ground looks like a short standing one).
            if (!character.enabled)
            {
                SetFrame(FallCol, (int)Facing.Down);
                var cam0 = Camera.main;
                float pitch0 = cam0 != null ? Mathf.DeltaAngle(0f, cam0.transform.eulerAngles.x) : 0f;
                float yaw0 = cam0 != null ? cam0.transform.eulerAngles.y : 0f;
                var lying = Quaternion.Euler(pitch0, yaw0, 0f) * Quaternion.Euler(0f, 0f, 90f);
                var qt = quad.transform;
                qt.rotation = lying;
                qt.localScale = new Vector3(width, height, 1f);
                // The sprite's long axis now runs sideways; lift it by half its width so it rests on the ground.
                qt.position = character.transform.position + Vector3.up * (width * 0.45f);
                return;
            }

            // Frame selection.
            int col;
            if (!character.IsGrounded && Mathf.Abs(character.Velocity.y) > 0.5f)
            {
                col = character.Velocity.y > 0f ? JumpCol : FallCol;
            }
            else if (character.HorizontalSpeed > 0.3f)
            {
                walkPhase += Time.deltaTime * walkFps * Mathf.Max(0.6f, character.HorizontalSpeed / character.walkSpeed);
                col = WalkCol + (int)walkPhase % 4;
            }
            else
            {
                walkPhase = 0f;
                col = IdleCol + (int)(Time.time * idleFps) % 2;
            }
            SetFrame(col, (int)character.Facing);

            // Squash & stretch, eased back to 1.
            squashTime += Time.deltaTime;
            float k = Mathf.Clamp01(squashTime / squashDuration);
            float ease = 1f - (1f - k) * (1f - k);
            var s = Vector2.Lerp(squashScale, Vector2.one, ease);

            // Billboard: turn toward the camera (yaw fully, pitch partly), stretch the height so the
            // on-screen size matches a fully camera-facing sprite, keep the bottom edge on the feet.
            var cam = Camera.main;
            float camPitch = 0f, camYaw = 0f;
            if (cam != null)
            {
                camPitch = Mathf.DeltaAngle(0f, cam.transform.eulerAngles.x);
                camYaw = cam.transform.eulerAngles.y;
            }
            float spritePitch = camPitch * tilt;
            float compensate = 1f / Mathf.Max(0.75f, Mathf.Cos((camPitch - spritePitch) * Mathf.Deg2Rad));
            var rot = Quaternion.Euler(spritePitch, camYaw, 0f);
            float h = height * s.y * compensate;
            var t = quad.transform;
            t.rotation = rot;
            t.localScale = new Vector3(width * s.x, h, 1f);
            t.position = character.transform.position + rot * (Vector3.up * (h * 0.5f));
        }

        void SetFrame(int col, int row)
        {
            int frame = row * columns + col;
            if (frame == lastFrame) return;
            lastFrame = frame;
            block ??= new MaterialPropertyBlock();
            quad.GetPropertyBlock(block);
            var st = new Vector4(1f / columns, 1f / rows, col / (float)columns, (rows - 1 - row) / (float)rows);
            block.SetVector("_BaseMap_ST", st);
            quad.SetPropertyBlock(block);
        }

        public int CurrentFrame => lastFrame;
    }
}

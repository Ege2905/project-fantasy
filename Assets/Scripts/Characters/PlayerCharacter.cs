using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectFantasy.Characters
{
    public enum Facing { Down = 0, Up = 1, Right = 2, Left = 3 }

    // Local player movement: walk/sprint with acceleration, platformer-style jump
    // (coyote time, jump buffer, variable height, heavier fall). Pivot is at the feet.
    [RequireComponent(typeof(CharacterController))]
    public class PlayerCharacter : MonoBehaviour
    {
        [Header("Ground movement")]
        public float walkSpeed = 5.5f;
        public float sprintSpeed = 8f;
        public float acceleration = 45f;
        public float deceleration = 60f;
        [Range(0f, 1f)] public float airControl = 0.65f;

        [Header("Jump")]
        public float jumpHeight = 1.5f;
        public float gravity = -26f;
        public float fallGravityMultiplier = 1.6f;
        public float jumpCutGravityMultiplier = 2.2f;
        public float coyoteTime = 0.12f;
        public float jumpBufferTime = 0.12f;
        public float maxFallSpeed = 30f;

        public event Action Jumped;
        public event Action<float> Landed; // impact speed (m/s, positive)

        public Vector3 Velocity { get; private set; }
        public bool IsGrounded { get; private set; }
        public bool IsSprinting { get; private set; }
        public Facing Facing { get; private set; } = Facing.Down;
        public float HorizontalSpeed => new Vector2(Velocity.x, Velocity.z).magnitude;

        CharacterController controller;
        Vector3 horizontal;
        float vertical;
        float lastGroundedTime = -10f, lastJumpPressedTime = -10f;
        bool jumpHeld;

        Vector2 aimFacing;
        bool hasAim;

        // Called every frame by the combat system so the sprite looks where the player aims.
        public void SetAimFacing(Vector2 direction)
        {
            aimFacing = direction;
            hasAim = direction.sqrMagnitude > 0.0001f;
        }

        // Scripted input for automated tests and cutscenes (overrides devices while set).
        bool scripted;
        Vector2 scriptedMove;
        bool scriptedSprint, scriptedJumpHeld;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            IsGrounded = true;
        }

        void Update()
        {
            ReadInput(out var move, out bool sprint, out bool jumpPressed, out jumpHeld);
            float dt = Time.deltaTime;

            // Facing follows the aim when a weapon system aims, otherwise the dominant input axis
            // (horizontal wins ties so diagonals stay readable).
            Vector2 look = hasAim ? aimFacing : move;
            if (look.sqrMagnitude > 0.01f)
                Facing = Mathf.Abs(look.x) >= Mathf.Abs(look.y) * 0.9f
                    ? (look.x > 0 ? Facing.Right : Facing.Left)
                    : (look.y > 0 ? Facing.Up : Facing.Down);

            IsSprinting = sprint && move.sqrMagnitude > 0.01f;
            float speed = IsSprinting ? sprintSpeed : walkSpeed;
            var target = new Vector3(move.x, 0f, move.y) * speed;
            float control = IsGrounded ? 1f : airControl;
            float rate = (target.sqrMagnitude > horizontal.sqrMagnitude ? acceleration : deceleration) * control;
            horizontal = Vector3.MoveTowards(horizontal, target, rate * dt);

            if (jumpPressed) lastJumpPressedTime = Time.time;
            if (IsGrounded) lastGroundedTime = Time.time;

            bool canJump = Time.time - lastGroundedTime <= coyoteTime;
            bool wantsJump = Time.time - lastJumpPressedTime <= jumpBufferTime;
            if (canJump && wantsJump)
            {
                vertical = Mathf.Sqrt(jumpHeight * -2f * gravity);
                lastGroundedTime = lastJumpPressedTime = -10f;
                IsGrounded = false;
                Jumped?.Invoke();
            }

            float g = gravity;
            if (vertical < 0f) g *= fallGravityMultiplier;
            else if (!jumpHeld) g *= jumpCutGravityMultiplier;
            vertical = Mathf.Max(vertical + g * dt, -maxFallSpeed);

            float fallSpeed = -vertical;
            var flags = controller.Move((horizontal + Vector3.up * vertical) * dt);
            bool grounded = (flags & CollisionFlags.Below) != 0;
            if ((flags & CollisionFlags.Above) != 0 && vertical > 0f) vertical = 0f;

            if (grounded)
            {
                if (!IsGrounded && fallSpeed > 1f) Landed?.Invoke(fallSpeed);
                vertical = -2f; // keeps the controller snapped to stairs and slopes
            }
            IsGrounded = grounded;
            Velocity = horizontal + Vector3.up * vertical;
        }

        void ReadInput(out Vector2 move, out bool sprint, out bool jumpPressed, out bool held)
        {
            if (scripted)
            {
                move = scriptedMove;
                sprint = scriptedSprint;
                jumpPressed = scriptedJumpHeld && !jumpHeld;
                held = scriptedJumpHeld;
                return;
            }

            move = Vector2.zero;
            sprint = false;
            jumpPressed = false;
            held = false;

            var k = Keyboard.current;
            if (k != null)
            {
                if (k.wKey.isPressed || k.upArrowKey.isPressed) move.y += 1f;
                if (k.sKey.isPressed || k.downArrowKey.isPressed) move.y -= 1f;
                if (k.dKey.isPressed || k.rightArrowKey.isPressed) move.x += 1f;
                if (k.aKey.isPressed || k.leftArrowKey.isPressed) move.x -= 1f;
                sprint |= k.leftShiftKey.isPressed;
                jumpPressed |= k.spaceKey.wasPressedThisFrame;
                held |= k.spaceKey.isPressed;
            }

            var pad = Gamepad.current;
            if (pad != null)
            {
                move += pad.leftStick.ReadValue();
                sprint |= pad.leftStickButton.isPressed || pad.leftShoulder.isPressed; // right trigger attacks
                jumpPressed |= pad.buttonSouth.wasPressedThisFrame;
                held |= pad.buttonSouth.isPressed;
            }

            if (move.sqrMagnitude > 1f) move.Normalize();
        }

        public void SetScriptedInput(Vector2 move, bool sprint = false, bool jumpHeldDown = false)
        {
            scripted = true;
            scriptedMove = Vector2.ClampMagnitude(move, 1f);
            scriptedSprint = sprint;
            scriptedJumpHeld = jumpHeldDown;
        }

        public void ClearScriptedInput() => scripted = false;

        public void Teleport(Vector3 feetPosition)
        {
            bool wasEnabled = controller.enabled; // a defeated body keeps its controller off
            controller.enabled = false;
            transform.position = feetPosition;
            controller.enabled = wasEnabled;
            horizontal = Vector3.zero;
            vertical = 0f;
        }
    }
}

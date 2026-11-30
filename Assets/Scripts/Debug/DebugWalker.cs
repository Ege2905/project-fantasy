using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectFantasy.DebugTools
{
    // Stand-in player for testing maps until the real character exists.
    // WASD / left stick to walk, Space / south button to jump.
    [RequireComponent(typeof(CharacterController))]
    public class DebugWalker : MonoBehaviour
    {
        public float speed = 6f;
        public float jumpHeight = 1.4f;
        public float gravity = -22f;

        CharacterController controller;
        float verticalVelocity;

        void Awake() => controller = GetComponent<CharacterController>();

        void Update()
        {
            Vector2 input = Vector2.zero;
            bool jump = false;

            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.wKey.isPressed) input.y += 1f;
                if (keyboard.sKey.isPressed) input.y -= 1f;
                if (keyboard.dKey.isPressed) input.x += 1f;
                if (keyboard.aKey.isPressed) input.x -= 1f;
                jump |= keyboard.spaceKey.wasPressedThisFrame;
            }

            var pad = Gamepad.current;
            if (pad != null)
            {
                input += pad.leftStick.ReadValue();
                jump |= pad.buttonSouth.wasPressedThisFrame;
            }

            var move = new Vector3(input.x, 0f, input.y);
            if (move.sqrMagnitude > 1f) move.Normalize();

            if (controller.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
            if (jump && controller.isGrounded) verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
            verticalVelocity += gravity * Time.deltaTime;

            controller.Move((move * speed + Vector3.up * verticalVelocity) * Time.deltaTime);
        }

        public void Teleport(Vector3 position)
        {
            controller.enabled = false;
            transform.position = position;
            controller.enabled = true;
            verticalVelocity = 0f;
        }
    }
}

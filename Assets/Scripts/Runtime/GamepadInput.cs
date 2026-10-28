using HideNSeek.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HideNSeek
{
    /// <summary>A gamepad (built for the PS DualSense): left stick move, right stick look, R1 sprint, L1 walk, cross jump, square peek, circle crouch (slide while sprinting), d-pad lean.</summary>
    public sealed class GamepadInput : IPlayerInput
    {
        // Raw look units per second at full stick; the mouse path multiplies by MouseSensitivity afterwards.
        private const float LookRate = 75f;

        private readonly Gamepad pad;

        public GamepadInput(Gamepad pad)
        {
            this.pad = pad;
        }

        public bool IsConnected => pad != null && pad.added;

        public bool Matches(Gamepad other) => pad == other;

        public static GamepadInput FirstAvailable()
        {
            return Gamepad.all.Count > 0 ? new GamepadInput(Gamepad.all[0]) : null;
        }

        public PlayerInputFrame Read()
        {
            if (!IsConnected)
            {
                return default;
            }

            Vector2 move = pad.leftStick.ReadValue();
            Vector2 look = pad.rightStick.ReadValue() * (LookRate * Time.deltaTime);
            bool walk = pad.leftShoulder.isPressed;
            return new PlayerInputFrame
            {
                MoveX = move.x,
                MoveY = move.y,
                LookX = look.x,
                LookY = look.y,
                Walk = walk,
                Peek = pad.buttonWest.isPressed,
                Sprint = pad.rightShoulder.isPressed && !walk,
                Jump = pad.buttonSouth.wasPressedThisFrame,
                Crouch = pad.buttonEast.wasPressedThisFrame,
                LeanLeft = pad.dpad.left.isPressed,
                LeanRight = pad.dpad.right.isPressed,
                Interact = pad.buttonWest.isPressed,
                UseItem = pad.rightTrigger.wasPressedThisFrame || pad.buttonNorth.wasPressedThisFrame
            };
        }

        public bool ReadyPressed() => IsConnected && pad.buttonSouth.wasPressedThisFrame;

        public bool PausePressed() => IsConnected && pad.startButton.wasPressedThisFrame;

        public bool ToggleViewPressed() => IsConnected && pad.buttonNorth.wasPressedThisFrame;
    }
}

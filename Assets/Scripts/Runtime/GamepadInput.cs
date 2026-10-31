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

        private float rumbleUntil;

        /// <summary>Shakes the pad (DualSense: low = the heavy motor, high = the light one); it stops by itself after <paramref name="seconds"/>.</summary>
        public void Rumble(float low, float high, float seconds)
        {
            if (!IsConnected)
            {
                return;
            }

            pad.SetMotorSpeeds(Mathf.Clamp01(low), Mathf.Clamp01(high));
            rumbleUntil = Time.time + seconds;
        }

        public void StopRumble()
        {
            rumbleUntil = 0f;
            if (IsConnected)
            {
                pad.SetMotorSpeeds(0f, 0f);
            }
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

            if (rumbleUntil > 0f && Time.time >= rumbleUntil)
            {
                StopRumble();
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
                UseItem = pad.rightTrigger.wasPressedThisFrame || pad.buttonNorth.wasPressedThisFrame,
                GripHeld = pad.leftTrigger.isPressed,
                UseItemHeld = pad.rightTrigger.isPressed || pad.buttonNorth.isPressed
            };
        }

        public bool ReadyPressed() => IsConnected && pad.buttonSouth.wasPressedThisFrame;

        public bool PausePressed() => IsConnected && pad.startButton.wasPressedThisFrame;

        public bool ToggleViewPressed() => IsConnected && pad.buttonNorth.wasPressedThisFrame;
    }
}

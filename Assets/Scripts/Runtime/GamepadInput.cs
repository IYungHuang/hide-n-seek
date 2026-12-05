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

        public const float AnalogWalkThreshold = 0.70f;
        private float rumbleUntil;
        private bool sprintLatched;
        private bool walkToggled;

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
            GamepadBindingProfile profile = InputDeviceTracker.Profile;
            if (InputDeviceTracker.ReadButton(pad, profile.Get(GameAction.Walk), true))
            {
                walkToggled = !walkToggled;
            }

            float stickMag = move.magnitude;
            GamepadButtonId sprintBtn = profile.Get(GameAction.Sprint);
            bool sprintHeld = InputDeviceTracker.ReadButton(pad, sprintBtn, false);
            bool sprintPressed = InputDeviceTracker.ReadButton(pad, sprintBtn, true);
            if (sprintPressed && stickMag > 0.1f)
            {
                walkToggled = false;
                sprintLatched = !sprintLatched;
            }

            if (stickMag <= 0.1f || walkToggled)
            {
                sprintLatched = false;
            }

            bool sprint = (sprintHeld || sprintLatched) && !walkToggled;
            bool analogWalk = !sprint && stickMag > 0.05f && stickMag <= AnalogWalkThreshold;
            bool walk = walkToggled || analogWalk;

            int cycle = 0;
            if (pad.dpad.left.wasPressedThisFrame) cycle = -1;
            else if (pad.dpad.right.wasPressedThisFrame) cycle = 1;

            bool peekInteractEdge = InputDeviceTracker.ReadButton(pad, profile.Get(GameAction.PeekInteract), false);
            bool usePressed = InputDeviceTracker.ReadButton(pad, profile.Get(GameAction.UseItem), true);
            bool useHeld = InputDeviceTracker.ReadButton(pad, profile.Get(GameAction.UseItem), false);
            return new PlayerInputFrame
            {
                MoveX = move.x,
                MoveY = move.y,
                LookX = look.x,
                LookY = look.y,
                Walk = walk,
                Peek = peekInteractEdge,
                Sprint = sprint,
                Jump = InputDeviceTracker.ReadButton(pad, profile.Get(GameAction.Jump), true),
                Crouch = InputDeviceTracker.ReadButton(pad, profile.Get(GameAction.Crouch), true),
                WallHug = InputDeviceTracker.ReadButton(pad, profile.Get(GameAction.WallHug), true),
                LeanLeft = InputDeviceTracker.ReadButton(pad, profile.Get(GameAction.LeanLeft), false),
                LeanRight = InputDeviceTracker.ReadButton(pad, profile.Get(GameAction.LeanRight), false),
                Interact = peekInteractEdge,
                UseItem = usePressed || pad.buttonNorth.wasPressedThisFrame,
                GripHeld = InputDeviceTracker.ReadButton(pad, profile.Get(GameAction.Grip), false),
                UseItemHeld = useHeld || pad.buttonNorth.isPressed,
                CycleSlot = cycle
            };
        }

        public bool ReadyPressed() => IsConnected && pad.buttonSouth.wasPressedThisFrame;

        public bool PausePressed() => IsConnected && InputDeviceTracker.ReadButton(pad, InputDeviceTracker.Profile.Get(GameAction.Pause), true);

        public bool ToggleViewPressed() => IsConnected && InputDeviceTracker.ReadButton(pad, InputDeviceTracker.Profile.Get(GameAction.MapStatus), true);
    }
}

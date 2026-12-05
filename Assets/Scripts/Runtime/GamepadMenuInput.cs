using UnityEngine;
using UnityEngine.InputSystem;

namespace HideNSeek
{
    /// <summary>Edge-triggered menu navigation from the first connected gamepad (D-pad, left stick, face buttons, start).</summary>
    public static class GamepadMenuInput
    {
        public struct MenuNav
        {
            public bool Up, Down, Left, Right, Confirm, Cancel, Pause, Alt;
        }

        private static int lastFrame = -1;
        private static MenuNav cached;
        private static bool stickUpHeld, stickDownHeld, stickLeftHeld, stickRightHeld;

        public static MenuNav Read()
        {
            if (lastFrame == Time.frameCount)
            {
                return cached;
            }

            lastFrame = Time.frameCount;
            cached = default;

            if (Gamepad.all.Count == 0)
            {
                stickUpHeld = stickDownHeld = stickLeftHeld = stickRightHeld = false;
                return cached;
            }

            Gamepad pad = Gamepad.all[0];
            if (pad == null || !pad.added)
            {
                stickUpHeld = stickDownHeld = stickLeftHeld = stickRightHeld = false;
                return cached;
            }

            Vector2 stick = pad.leftStick.ReadValue();
            bool upNow = stick.y > 0.55f;
            bool downNow = stick.y < -0.55f;
            bool leftNow = stick.x < -0.55f;
            bool rightNow = stick.x > 0.55f;

            cached.Up = pad.dpad.up.wasPressedThisFrame || (upNow && !stickUpHeld);
            cached.Down = pad.dpad.down.wasPressedThisFrame || (downNow && !stickDownHeld);
            cached.Left = pad.dpad.left.wasPressedThisFrame || (leftNow && !stickLeftHeld);
            cached.Right = pad.dpad.right.wasPressedThisFrame || (rightNow && !stickRightHeld);
            cached.Confirm = pad.buttonSouth.wasPressedThisFrame;
            cached.Cancel = pad.buttonEast.wasPressedThisFrame;
            cached.Pause = InputDeviceTracker.ReadButton(pad, InputDeviceTracker.Profile.Get(HideNSeek.Core.GameAction.Pause), true);
            cached.Alt = pad.buttonNorth.wasPressedThisFrame;

            stickUpHeld = upNow;
            stickDownHeld = downNow;
            stickLeftHeld = leftNow;
            stickRightHeld = rightNow;
            return cached;
        }
    }
}

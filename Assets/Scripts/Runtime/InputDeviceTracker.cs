using System;
using HideNSeek.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace HideNSeek
{
    /// <summary>
    /// Tracks whether the player is currently using a gamepad or keyboard/mouse, holds the persistent
    /// <see cref="GamepadBindingProfile"/>, and formats adaptive button prompts for HUD and menus.
    /// </summary>
    public static class InputDeviceTracker
    {
        private const string PrefKey = "HideNSeek.GamepadProfile.v2";

        private static GamepadBindingProfile profile;
        private static int lastTickFrame = -1;

        public static GamepadBindingProfile Profile
        {
            get
            {
                if (profile == null)
                {
                    profile = new GamepadBindingProfile();
                    profile.Deserialize(PlayerPrefs.GetString(PrefKey, ""));
                }

                return profile;
            }
        }

        public static bool UsingGamepad { get; private set; }

        public static void SaveProfile()
        {
            PlayerPrefs.SetString(PrefKey, Profile.Serialize());
            PlayerPrefs.Save();
        }

        public static void Tick()
        {
            if (lastTickFrame == Time.frameCount)
            {
                return;
            }

            lastTickFrame = Time.frameCount;

            if (AnyGamepadInput())
            {
                UsingGamepad = true;
                return;
            }

            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;
            bool kbPressed = kb != null && kb.anyKey.wasPressedThisFrame;
            bool mouseUsed = mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame || mouse.delta.ReadValue().sqrMagnitude > 16f);
            if (kbPressed || mouseUsed)
            {
                UsingGamepad = false;
            }
        }

        public static string Prompt(GameAction action, PlayerController controller = null)
        {
            Tick();
            bool useGamepad = controller != null && controller.InputSource is PadSlotInput ? true : UsingGamepad;
            return Profile.ActionLabel(action, useGamepad);
        }

        public static string ConfirmLabel()
        {
            Tick();
            return UsingGamepad ? GamepadBindingProfile.ButtonLabel(GamepadButtonId.South, Profile.GlyphStyle) : "[Enter]";
        }

        public static string CancelLabel()
        {
            Tick();
            return UsingGamepad ? GamepadBindingProfile.ButtonLabel(GamepadButtonId.East, Profile.GlyphStyle) : "[Esc]";
        }

        public static ButtonControl ControlFor(Gamepad pad, GamepadButtonId id)
        {
            if (pad == null)
            {
                return null;
            }

            switch (id)
            {
                case GamepadButtonId.South: return pad.buttonSouth;
                case GamepadButtonId.East: return pad.buttonEast;
                case GamepadButtonId.West: return pad.buttonWest;
                case GamepadButtonId.North: return pad.buttonNorth;
                case GamepadButtonId.LeftShoulder: return pad.leftShoulder;
                case GamepadButtonId.RightShoulder: return pad.rightShoulder;
                case GamepadButtonId.LeftTrigger: return pad.leftTrigger;
                case GamepadButtonId.RightTrigger: return pad.rightTrigger;
                case GamepadButtonId.LeftStick: return pad.leftStickButton;
                case GamepadButtonId.RightStick: return pad.rightStickButton;
                case GamepadButtonId.DpadUp: return pad.dpad.up;
                case GamepadButtonId.DpadDown: return pad.dpad.down;
                case GamepadButtonId.DpadLeft: return pad.dpad.left;
                case GamepadButtonId.DpadRight: return pad.dpad.right;
                case GamepadButtonId.Start: return pad.startButton;
                case GamepadButtonId.Select: return pad.selectButton;
                default: return null;
            }
        }

        public static bool ReadButton(Gamepad pad, GamepadButtonId id, bool edge)
        {
            ButtonControl control = ControlFor(pad, id);
            if (control == null)
            {
                return false;
            }

            return edge ? control.wasPressedThisFrame : control.isPressed;
        }

        public static bool TryReadAnyPressedButton(out GamepadButtonId pressed)
        {
            if (Gamepad.all.Count > 0)
            {
                Gamepad pad = Gamepad.all[0];
                foreach (GamepadButtonId id in Enum.GetValues(typeof(GamepadButtonId)))
                {
                    ButtonControl c = ControlFor(pad, id);
                    if (c != null && c.wasPressedThisFrame)
                    {
                        pressed = id;
                        return true;
                    }
                }
            }

            pressed = GamepadButtonId.South;
            return false;
        }

        private static bool AnyGamepadInput()
        {
            for (int i = 0; i < Gamepad.all.Count; i++)
            {
                Gamepad pad = Gamepad.all[i];
                if (pad == null || !pad.added)
                {
                    continue;
                }

                if (pad.leftStick.ReadValue().sqrMagnitude > 0.0625f || pad.rightStick.ReadValue().sqrMagnitude > 0.0625f)
                {
                    return true;
                }

                if (pad.buttonSouth.isPressed || pad.buttonEast.isPressed || pad.buttonWest.isPressed || pad.buttonNorth.isPressed
                    || pad.leftShoulder.isPressed || pad.rightShoulder.isPressed || pad.leftTrigger.isPressed || pad.rightTrigger.isPressed
                    || pad.leftStickButton.isPressed || pad.rightStickButton.isPressed || pad.startButton.isPressed || pad.selectButton.isPressed
                    || pad.dpad.up.isPressed || pad.dpad.down.isPressed || pad.dpad.left.isPressed || pad.dpad.right.isPressed)
                {
                    return true;
                }
            }

            return false;
        }
    }
}

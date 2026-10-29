using HideNSeek.Core;

namespace HideNSeek
{
    /// <summary>Input for a player who plays on a gamepad: binds to the first pad it finds, and reads as idle while none is connected.</summary>
    public sealed class PadSlotInput : IPlayerInput
    {
        private GamepadInput pad;

        public GamepadInput Pad
        {
            get
            {
                if (pad == null || !pad.IsConnected)
                {
                    pad = GamepadInput.FirstAvailable();
                }

                return pad;
            }
        }

        public void Rumble(float low, float high, float seconds) => Pad?.Rumble(low, high, seconds);

        public void StopRumble() => pad?.StopRumble();

        public bool PausePressed()
        {
            GamepadInput current = Pad;
            return current != null && current.PausePressed();
        }

        public bool ReadyPressed()
        {
            GamepadInput current = Pad;
            return current != null && current.ReadyPressed();
        }

        public bool ToggleViewPressed()
        {
            GamepadInput current = Pad;
            return current != null && current.ToggleViewPressed();
        }

        public PlayerInputFrame Read()
        {
            GamepadInput current = Pad;
            return current != null ? current.Read() : default;
        }
    }
}

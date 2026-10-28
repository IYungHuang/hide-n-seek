using HideNSeek.Core;

namespace HideNSeek.Tests
{
    /// <summary>Test input: set <see cref="Current"/>; the jump and crouch edges are consumed after one read.</summary>
    public sealed class ScriptedPlayerInput : IPlayerInput
    {
        public PlayerInputFrame Current;

        public PlayerInputFrame Read()
        {
            PlayerInputFrame frame = Current;
            Current.Jump = false;
            Current.Crouch = false;
            Current.SelectSlot = 0;
            Current.CycleSlot = 0;
            return frame;
        }
    }
}

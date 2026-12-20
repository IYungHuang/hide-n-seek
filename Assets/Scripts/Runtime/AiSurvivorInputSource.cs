using HideNSeek.Core;

namespace HideNSeek
{
    /// <summary>
    /// Programmatic <see cref="IPlayerInput"/> implementation driven by <see cref="AiSurvivorCompanion"/>.
    /// Feeds real <see cref="PlayerInputFrame"/> values into the companion's <see cref="PlayerController"/>
    /// so locomotion, posture, stamina, door pushing, and grab struggle run through the exact same rules
    /// and animator pipeline as a human player.
    /// </summary>
    public sealed class AiSurvivorInputSource : IPlayerInput
    {
        private PlayerInputFrame pending;

        /// <summary>Replaces the frame that will be returned on the next <see cref="Read"/> call.</summary>
        public void SetFrame(in PlayerInputFrame frame)
        {
            pending = frame;
        }

        /// <summary>Zeroes out all movement, look, and button inputs.</summary>
        public void Clear()
        {
            pending = default;
        }

        public PlayerInputFrame Read()
        {
            PlayerInputFrame frame = pending;
            // Clear edge-triggered flags and per-frame look deltas once consumed so they never double-fire.
            pending.LookX = 0f;
            pending.LookY = 0f;
            pending.Jump = false;
            pending.Crouch = false;
            pending.WallHug = false;
            pending.Interact = false;
            pending.UseItem = false;
            pending.SelectSlot = 0;
            pending.CycleSlot = 0;
            return frame;
        }
    }
}

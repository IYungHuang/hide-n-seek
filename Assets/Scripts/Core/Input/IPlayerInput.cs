namespace HideNSeek.Core
{
    /// <summary>One frame of player intent. Device-agnostic: keyboard, touch, gamepad, scripted bots or network input all produce this.</summary>
    public struct PlayerInputFrame
    {
        /// <summary>Strafe, -1 (left) to 1 (right).</summary>
        public float MoveX;

        /// <summary>Forward, -1 (back) to 1 (forward).</summary>
        public float MoveY;

        /// <summary>Raw look delta for this frame (yaw), before sensitivity.</summary>
        public float LookX;

        /// <summary>Raw look delta for this frame (pitch, positive looks up), before sensitivity.</summary>
        public float LookY;

        /// <summary>Slow, quiet walk is held. Takes precedence over sprint.</summary>
        public bool Walk;

        /// <summary>Peek through a nearby door is held (with no door in reach and a cracked wall in front, the same key kicks the wall).</summary>
        public bool Peek;

        /// <summary>Sprint is held.</summary>
        public bool Sprint;

        /// <summary>Jump was pressed this frame (edge, not held).</summary>
        public bool Jump;

        /// <summary>Crouch was pressed this frame (edge): toggles crouching, or starts a slide out of a sprint.</summary>
        public bool Crouch;

        /// <summary>Wall-hug was pressed this frame (edge): toggles hugging the nearest wall (Key V / Gamepad left stick press).</summary>
        public bool WallHug;

        /// <summary>Lean left around a corner is held.</summary>
        public bool LeanLeft;

        /// <summary>Lean right is held. On the keyboard it shares E with the door peek; a door in reach wins.</summary>
        public bool LeanRight;

        /// <summary>Interact / Lockpick / Swap item button (Key E / Gamepad West/Square).</summary>
        public bool Interact;

        /// <summary>The status readout is held (Key Tab). Only the keyboard sets it for now.</summary>
        public bool ViewStatus;

        /// <summary>Use tactical item button (Key F / Gamepad Right Trigger or North/Triangle).</summary>
        public bool UseItem;

        /// <summary>The use button is held (level, not edge): a throwable is aimed while it is down and thrown on release.</summary>
        public bool UseItemHeld;

        /// <summary>The grip button is held (level): grabs the prop in front, lets go when released (right mouse button / left trigger).</summary>
        public bool GripHeld;

        /// <summary>Directly select quick slot 1..4 (0 means none).</summary>
        public int SelectSlot;

        /// <summary>Cycle quick slot (-1 for previous, +1 for next, 0 for none).</summary>
        public int CycleSlot;
    }

    /// <summary>Source of player intent. <see cref="Read"/> is called once per frame by the owning controller.</summary>
    public interface IPlayerInput
    {
        PlayerInputFrame Read();
    }
}

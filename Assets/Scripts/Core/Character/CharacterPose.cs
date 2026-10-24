namespace HideNSeek.Core
{
    /// <summary>What a character is doing, as far as its look needs to know.</summary>
    public enum PoseMode { Idle, Walk, Run, Sprint, Patrol, Investigate, Chase, Ambush, Exhausted, Out, Escaped }

    /// <summary>Sent to every view each frame. A model with an Animator maps these onto its own parameters.</summary>
    public struct CharacterPose
    {
        public PoseMode Mode;

        /// <summary>Horizontal speed as a fraction (0 to 1) of the character's top speed in this mode.</summary>
        public float Speed01;

        /// <summary>Degrees per second the character is turning.</summary>
        public float TurnRate;

        /// <summary>True for a moment after being hurt.</summary>
        public bool HurtPulse;

        /// <summary>Standing, crouching or sliding.</summary>
        public Posture Posture;

        /// <summary>How tall the body is right now (metres); a look scales or blends to it. 0 means "not told".</summary>
        public float Height;
    }

    public static class CharacterPoses
    {
        public static PoseMode ForPlayer(Gait gait, PlayerStatus status)
        {
            if (status == PlayerStatus.Out)
            {
                return PoseMode.Out;
            }

            if (status == PlayerStatus.Escaped)
            {
                return PoseMode.Escaped;
            }

            switch (gait)
            {
                case Gait.Walk:
                case Gait.Crouch:
                    return PoseMode.Walk;
                case Gait.Run: return PoseMode.Run;
                case Gait.Sprint: return PoseMode.Sprint;
                default: return PoseMode.Idle;
            }
        }

        public static PoseMode ForOni(OniState state, bool exhausted)
        {
            if (state == OniState.Ambush)
            {
                return PoseMode.Ambush;
            }

            if (exhausted)
            {
                return PoseMode.Exhausted;
            }

            switch (state)
            {
                case OniState.Investigate: return PoseMode.Investigate;
                case OniState.Chase: return PoseMode.Chase;
                default: return PoseMode.Patrol;
            }
        }

        public static float Speed01(float speed, float maxSpeed)
        {
            if (maxSpeed <= 0f || speed <= 0f)
            {
                return 0f;
            }

            return speed >= maxSpeed ? 1f : speed / maxSpeed;
        }
    }
}

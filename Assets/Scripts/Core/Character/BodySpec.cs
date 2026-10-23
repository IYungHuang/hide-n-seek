using System;

namespace HideNSeek.Core
{
    /// <summary>
    /// How big a character is as far as the rules care: where it is seen and seen from, how far it reaches, what it
    /// pushes against. The look (model, skeleton, animation) is separate and never read by the rules.
    /// </summary>
    [Serializable]
    public sealed class BodySpec
    {
        public float Radius = 0.35f;
        public float Height = 1.8f;

        /// <summary>Height of the eyes above the character's pivot (the oni's pivot is its centre, the player's is at its feet).</summary>
        public float EyeHeight = 1.65f;

        /// <summary>How far in front of the centre the eyes are (long creatures look from their head).</summary>
        public float EyeForward;

        /// <summary>Height above the pivot that other characters aim at when they check whether they can see this one.</summary>
        public float SightTargetHeight = 1.5f;

        /// <summary>Height used to check whether a wall is between someone and this character's body.</summary>
        public float ChestHeight = 1.0f;

        /// <summary>How far from the centre this character can catch someone.</summary>
        public float CatchReach = 1.4f;

        /// <summary>Where a first-person camera sits, above the pivot.</summary>
        public float CameraHeight = 1.65f;

        public static BodySpec Player() => new BodySpec
        {
            Radius = 0.35f,
            Height = 1.8f,
            EyeHeight = 1.65f,
            SightTargetHeight = 1.5f,
            ChestHeight = 1.0f,
            CameraHeight = 1.65f
        };

        public static BodySpec Oni() => new BodySpec
        {
            Radius = 0.45f,
            Height = 2.2f,
            EyeHeight = 0.8f,
            EyeForward = 0f,
            SightTargetHeight = 1.5f,
            ChestHeight = 1.0f,
            CatchReach = 1.4f,
            CameraHeight = 1.65f
        };
    }
}

using System;

namespace HideNSeek.Core
{
    /// <summary>
    /// Picking a prop up off the floor (the user's report, 2026-11-04: a crate on the floor flew up into the hands). Standing, the hands
    /// reach no lower than the shoulder less an arm (<see cref="NeedsPickUp"/>), so a prop held lower is picked up: the body squats
    /// to it, the hands close on it, and it rises with the body as it stands. The motion is the user's "Lifting Object" clip cut to
    /// its squat, its rise holding the thing (to a half crouch) and the last of a rise to standing (<c>PickUp</c>,
    /// ~/Downloads/3d準備/Survivor_PickUp.blend: source frames 21-71, 72-151, then 251-281, 6-frame blends, feet kept on the floor,
    /// 162 frames at 30 fps; the first cut took its rise from 231-281, where the source puts the thing down and stands empty-handed,
    /// stepping and turning), played <see cref="Playback"/> times as fast; the rules' timing is the clip's marks at that pace, so the
    /// look and the rules agree: the hips at their lowest (frame 59) is when the hands have it, standing again (frame 158, hips within
    /// 2 cm of where they end) is when it is up.
    /// </summary>
    public static class LiftRules
    {
        public const string Clip = "PickUp";

        /// <summary>
        /// How much faster than authored the pick-up plays: 5.4 s as authored is a slow, careful lift; at 3 the hands have it at 0.64 s
        /// and the body stands at 1.74 s, about the time a person takes to lift a box from the floor (a stated pace).
        /// </summary>
        public const float Playback = 3.0f;

        public const float Fps = 30f;
        public const int GraspFrame = 59;
        public const int StandFrame = 158;

        /// <summary>When the hands have the prop (s, at <see cref="Playback"/>).</summary>
        public static float GraspSeconds => (GraspFrame - 1) / Fps / Playback;

        /// <summary>When the body stands with it (s, at <see cref="Playback"/>).</summary>
        public static float StandSeconds => (StandFrame - 1) / Fps / Playback;

        /// <summary>Whether a grip point this high above the feet (m) is below where a standing body's hands reach.</summary>
        public static bool NeedsPickUp(BodySpec body, float gripHeight)
        {
            return body != null && gripHeight < body.ShoulderHeight - body.ArmReach;
        }

        /// <summary>
        /// The clip's shoulders (the middle of the two upper-arm joints) from the grasp to standing, every 5 frames from frame 59:
        /// height above the floor and how far ahead of the body's axis (m), as the game plays the clip on the survivor
        /// (<c>PickUpShoulderMeasureTests</c>; the Humanoid retarget leans the trunk less than the clip shows in Blender, where the
        /// shoulders were 0.22-0.42 m ahead). Squatting the body leans over the prop, so the
        /// shoulders are low and ahead; the prop held in the hands rises with them (a prop lifted along its own curve outran the body's
        /// rise and put the hands 0.5 m out of reach half way up).
        /// </summary>
        private static readonly float[] ShoulderHeight = { 0.869f, 0.885f, 0.896f, 0.909f, 0.923f, 0.940f, 0.953f, 0.974f, 0.996f, 1.017f, 1.034f, 1.045f, 1.057f, 1.072f, 1.057f, 1.000f, 1.100f, 1.206f, 1.295f, 1.358f, 1.385f };
        private static readonly float[] ShoulderAhead = { 0.002f, -0.003f, -0.005f, 0.006f, 0.034f, 0.064f, 0.081f, 0.098f, 0.107f, 0.114f, 0.124f, 0.131f, 0.139f, 0.143f, 0.151f, 0.165f, 0.165f, 0.168f, 0.137f, 0.096f, 0.059f };
        private const int ShoulderFirstFrame = 59;
        private const int ShoulderStep = 5;

        /// <summary>
        /// Where the clip's shoulders are at <paramref name="seconds"/> into the pick-up against where they are when it stands (m: up,
        /// ahead); zero from standing on, and held at the grasp's before it.
        /// </summary>
        public static void ShoulderOffset(float seconds, out float up, out float ahead)
        {
            float frame = 1f + seconds * Fps * Playback;
            float i = Math.Max(0f, Math.Min(ShoulderHeight.Length - 1, (frame - ShoulderFirstFrame) / ShoulderStep));
            int a = (int)Math.Floor(i);
            int b = Math.Min(a + 1, ShoulderHeight.Length - 1);
            float t = i - a;
            int last = ShoulderHeight.Length - 1;
            up = ShoulderHeight[a] + (ShoulderHeight[b] - ShoulderHeight[a]) * t - ShoulderHeight[last];
            ahead = ShoulderAhead[a] + (ShoulderAhead[b] - ShoulderAhead[a]) * t - ShoulderAhead[last];
        }

        /// <summary>How far up (0 on the floor .. 1 at the carry place) the prop is held at <paramref name="seconds"/> into the pick-up.</summary>
        public static float Raised(float seconds)
        {
            float span = StandSeconds - GraspSeconds;
            if (seconds <= GraspSeconds || span <= 0f)
            {
                return 0f;
            }

            float u = Math.Min(1f, (seconds - GraspSeconds) / span);
            return u * u * (3f - 2f * u);
        }
    }
}

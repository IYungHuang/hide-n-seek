using System;

namespace HideNSeek.Core
{
    /// <summary>
    /// Picking a prop up off the floor (the user's report, 2026-11-04: a crate on the floor flew up into the hands). Standing, the hands
    /// reach no lower than the shoulder less an arm (<see cref="NeedsPickUp"/>), so a prop held lower is picked up: the body squats
    /// to it, the hands close on it, and it rises with the body as it stands. The motion is the user's "Lifting Object" clip cut to
    /// its squat and its rise (<c>PickUp</c>, ~/Downloads/3d準備/Survivor_PickUp.blend: source frames 21-71 then 231-281, feet kept on
    /// the floor, 102 frames at 30 fps), played <see cref="Playback"/> times as fast; the rules' timing is the clip's marks at that
    /// pace, so the look and the rules agree: the hips at their lowest (frame 49) is when the hands have it, standing again (frame 98,
    /// hips within 2 cm of where they end) is when it is up.
    /// </summary>
    public static class LiftRules
    {
        public const string Clip = "PickUp";

        /// <summary>
        /// How much faster than authored the pick-up plays: 3.4 s as authored is a slow, careful lift; at 2.2 the hands have it at 0.73 s
        /// and the body stands at 1.47 s, about the time a person takes to lift a box from the floor to the waist (a stated pace).
        /// </summary>
        public const float Playback = 2.2f;

        public const float Fps = 30f;
        public const int GraspFrame = 49;
        public const int StandFrame = 98;

        /// <summary>When the hands have the prop (s, at <see cref="Playback"/>).</summary>
        public static float GraspSeconds => (GraspFrame - 1) / Fps / Playback;

        /// <summary>When the body stands with it (s, at <see cref="Playback"/>).</summary>
        public static float StandSeconds => (StandFrame - 1) / Fps / Playback;

        /// <summary>Whether a grip point this high above the feet (m) is below where a standing body's hands reach.</summary>
        public static bool NeedsPickUp(BodySpec body, float gripHeight)
        {
            return body != null && gripHeight < body.ShoulderHeight - body.ArmReach;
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

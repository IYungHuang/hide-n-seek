using System;

namespace HideNSeek.Core
{
    /// <summary>
    /// Pulling the body up onto a fixed block the jump alone does not clear. The motion is the clip's (Mixamo "Braced Hang To
    /// Crouch", the user's download of 2026-11-04, 1.13 s at 30 frames a second): the times are the clip's own, measured from its bones
    /// with the feet taken from the surface the clip ends on. The clip starts hanging, feet 1.4 m under the edge; a jump starts
    /// partway up, so play enters the clip at the frame whose feet are as far under the edge as the body's are. Model: the
    /// feet rise, then the body goes forward over the edge, each on a smoothstep between the clip's frames. Arms' strength is not simulated.
    /// </summary>
    public static class ClimbRules
    {
        public const string Clip = "ClimbUp";

        /// <summary>Time of the clip's last frame, seconds.</summary>
        public const float ClipSeconds = 34f / 30f;

        /// <summary>The highest edge above the floor the body jumped from (the 1.2 m crate, plus a margin; the user's pick, 2026-11-04).</summary>
        public const float MaxLedge = 1.25f;

        /// <summary>The feet at most this far under the edge when the hands take it (the clip's frame 16).</summary>
        public const float ReachBelowFeet = 0.6f;

        /// <summary>The clip's feet are above the edge by this time (frame 26).</summary>
        public const float RiseEndSeconds = 26f / 30f;

        /// <summary>The clip's hips go over the edge from this time (frame 24; the feet are at the edge).</summary>
        public const float ForwardFromSeconds = 24f / 30f;

        /// <summary>The body stops this far past the edge's face, beyond its own radius.</summary>
        public const float PastEdgeMargin = 0.05f;

        /// <summary>The feet under the edge (metres) at frames 12, 16, 20 and 23 of the clip.</summary>
        private static readonly float[] GapAt = { 0.81f, 0.59f, 0.235f, 0f };
        private static readonly float[] FrameAt = { 12f, 16f, 20f, 23f };

        /// <summary>
        /// A block to climb: its top is above what the jump clears (a lower one the jump gets onto by itself), not above
        /// <see cref="MaxLedge"/>, and the feet are under the top by no more than <see cref="ReachBelowFeet"/>.
        /// </summary>
        public static bool CanClimb(float ledgeAboveFloor, float feetBelowLedge, float jumpHeight)
        {
            return ledgeAboveFloor > jumpHeight && ledgeAboveFloor <= MaxLedge
                && feetBelowLedge > 0f && feetBelowLedge <= ReachBelowFeet;
        }

        /// <summary>The time in the clip whose feet are <paramref name="feetBelowLedge"/> under the edge.</summary>
        public static float EntrySeconds(float feetBelowLedge)
        {
            float gap = Math.Max(0f, Math.Min(GapAt[0], feetBelowLedge));
            for (int i = 0; i + 1 < GapAt.Length; i++)
            {
                if (gap >= GapAt[i + 1])
                {
                    float t = (GapAt[i] - gap) / (GapAt[i] - GapAt[i + 1]);
                    return (FrameAt[i] + t * (FrameAt[i + 1] - FrameAt[i])) / 30f;
                }
            }

            return FrameAt[FrameAt.Length - 1] / 30f;
        }

        /// <summary>How far the feet have risen from the entry to the edge (0..1) at <paramref name="clipSeconds"/>.</summary>
        public static float Rise(float clipSeconds, float entrySeconds)
        {
            return Smooth((clipSeconds - entrySeconds) / Math.Max(1e-3f, RiseEndSeconds - entrySeconds));
        }

        /// <summary>How far the body has gone over the edge (0..1) at <paramref name="clipSeconds"/>.</summary>
        public static float Forward(float clipSeconds)
        {
            return Smooth((clipSeconds - ForwardFromSeconds) / (ClipSeconds - ForwardFromSeconds));
        }

        private static float Smooth(float t)
        {
            t = Math.Max(0f, Math.Min(1f, t));
            return t * t * (3f - 2f * t);
        }
    }
}

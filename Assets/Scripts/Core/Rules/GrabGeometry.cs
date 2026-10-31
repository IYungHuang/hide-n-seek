using System;

namespace HideNSeek.Core
{
    /// <summary>
    /// How far apart two bodies stand when one holds the other, worked out from the bodies instead of a fixed number:
    /// the oni's hand reaches from its shoulder (on its own centre line) to the target's chest surface.
    /// </summary>
    public static class GrabGeometry
    {
        /// <summary>
        /// Share of the arm's full reach used in a grab: elbows slightly bent. A placeholder until the authored grab pose
        /// of each oni model (plan 4) supplies its measured reach.
        /// </summary>
        public const float ReachBend = 0.85f;

        /// <summary>Centre-to-centre distance: the oni's bent reach plus the target's torso half depth, never closer than the capsules touch.</summary>
        public static float HoldDistance(BodySpec oni, BodySpec target)
        {
            float reached = oni.ArmReach * ReachBend + target.TorsoHalfDepth;
            return Math.Max(reached, oni.Radius + target.Radius);
        }
    }
}

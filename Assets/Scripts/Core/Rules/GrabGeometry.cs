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

        /// <summary>
        /// Centre-to-centre distance straight ahead of the oni: the oni's bent reach plus the target's torso half depth, never
        /// closer than the capsules touch, and never closer than the target's capsule clears the oni's armour box
        /// (<see cref="BodySpec.ArmourFront"/> + the target's radius: a target held in front stands against the plate, not in it).
        /// </summary>
        public static float HoldDistance(BodySpec oni, BodySpec target) => HoldDistance(oni, target, 0f, 1f);

        /// <summary>
        /// As above for a target held in the direction (<paramref name="sideways"/>, <paramref name="ahead"/>) in the oni's own
        /// frame (x to its right, z ahead; any length). Off the forward axis the armour box reaches further than its front
        /// (at the corner, half width and front together), so the armour term is the least distance along that direction
        /// at which a circle of the target's radius does not touch the box.
        /// </summary>
        public static float HoldDistance(BodySpec oni, BodySpec target, float sideways, float ahead)
        {
            float reached = oni.ArmReach * ReachBend + target.TorsoHalfDepth;
            float distance = Math.Max(reached, oni.Radius + target.Radius);
            return oni.HasArmour ? Math.Max(distance, ArmourClearance(oni, target.Radius, sideways, ahead)) : distance;
        }

        /// <summary>The least distance along (<paramref name="sideways"/>, <paramref name="ahead"/>) from the oni's axis at which a circle of <paramref name="radius"/> is clear of its armour box.</summary>
        public static float ArmourClearance(BodySpec oni, float radius, float sideways, float ahead)
        {
            float length = (float)Math.Sqrt(sideways * sideways + ahead * ahead);
            if (length < 1e-6f)
            {
                sideways = 0f;
                ahead = 1f;
                length = 1f;
            }

            float ux = sideways / length;
            float uz = ahead / length;
            float low = 0f;
            float high = oni.ArmourHalfWidth + oni.ArmourFront + oni.ArmourBack + radius + 1f;
            for (int i = 0; i < 40; i++)
            {
                float mid = 0.5f * (low + high);
                float x = Math.Abs(mid * ux) - oni.ArmourHalfWidth;
                float z = mid * uz > oni.ArmourFront ? mid * uz - oni.ArmourFront : (mid * uz < -oni.ArmourBack ? -oni.ArmourBack - mid * uz : 0f);
                x = Math.Max(0f, x);
                if (x * x + z * z >= radius * radius)
                {
                    high = mid;
                }
                else
                {
                    low = mid;
                }
            }

            return high;
        }
    }
}

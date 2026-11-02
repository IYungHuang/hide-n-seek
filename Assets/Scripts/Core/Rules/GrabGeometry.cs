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
            if (oni.HasArmour)
            {
                distance = Math.Max(distance, ArmourClearance(oni, target.Radius, sideways, ahead));
            }

            if (oni.HasShoulders)
            {
                distance = Math.Max(distance, ShoulderClearance(oni, target, sideways, ahead));
            }

            if (oni.HasLegs)
            {
                distance = Math.Max(distance, LegClearance(oni, target, sideways, ahead));
            }

            return distance;
        }

        /// <summary>
        /// The least distance along (<paramref name="sideways"/>, <paramref name="ahead"/>) at which a target standing on the floor
        /// clears the oni's lower-body block (boots and greaves). The block starts at <see cref="BodySpec.LegBottom"/> above the feet
        /// and the target's capsule is a full-radius cylinder there (its rounded top is far above), so the circle that must clear it
        /// is the full radius; a target shorter than the block's underside is not held off by it.
        /// </summary>
        public static float LegClearance(BodySpec oni, BodySpec target, float sideways, float ahead)
        {
            if (!oni.HasLegs || oni.LegBottom >= target.Height)
            {
                return 0f;
            }

            float cap = Math.Max(0f, target.Height - target.Radius);
            float level = Math.Min(Math.Max(cap, oni.LegBottom), oni.LegTop);
            float over = Math.Max(0f, level - cap);
            float radius = (float)Math.Sqrt(Math.Max(0f, target.Radius * target.Radius - over * over));
            return BlockClearance(oni.LegHalfWidth, oni.LegFront, oni.LegBack, radius, sideways, ahead);
        }

        /// <summary>
        /// The least distance along (<paramref name="sideways"/>, <paramref name="ahead"/>) at which a target standing on the
        /// floor clears the oni's shoulder block (the pauldrons). The block hangs above the chest, so the target's capsule meets it
        /// only where the capsule reaches that high, and there only as wide as the capsule is at that height (its rounded top is
        /// narrower than its body): the circle that must clear the block has the capsule's radius at the block's underside,
        /// or the full radius when the capsule is that wide where it reaches the block. A target that does not reach the block's
        /// underside (standing height below it) is not held off by it. Standing height is used: a held body is upright.
        /// </summary>
        public static float ShoulderClearance(BodySpec oni, BodySpec target, float sideways, float ahead)
        {
            if (!oni.HasShoulders || oni.ShoulderBottom >= target.Height)
            {
                return 0f;
            }

            float cap = Math.Max(0f, target.Height - target.Radius);
            float level = Math.Min(Math.Max(cap, oni.ShoulderBottom), oni.ShoulderTop);
            float over = Math.Max(0f, level - cap);
            float radius = (float)Math.Sqrt(Math.Max(0f, target.Radius * target.Radius - over * over));
            return BlockClearance(oni.ShoulderHalfWidth, oni.ShoulderFront, oni.ShoulderBack, radius, sideways, ahead);
        }

        /// <summary>The least distance along (<paramref name="sideways"/>, <paramref name="ahead"/>) from the oni's axis at which a circle of <paramref name="radius"/> is clear of its armour box.</summary>
        public static float ArmourClearance(BodySpec oni, float radius, float sideways, float ahead)
        {
            return BlockClearance(oni.ArmourHalfWidth, oni.ArmourFront, oni.ArmourBack, radius, sideways, ahead);
        }

        /// <summary>The same for any box centred on the oni's axis (half width, front, back).</summary>
        public static float BlockClearance(float halfWidth, float frontExtent, float backExtent, float radius, float sideways, float ahead)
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
            float high = halfWidth + Math.Abs(frontExtent) + Math.Abs(backExtent) + radius + 1f;
            for (int i = 0; i < 40; i++)
            {
                float mid = 0.5f * (low + high);
                float x = Math.Abs(mid * ux) - halfWidth;
                float z = mid * uz > frontExtent ? mid * uz - frontExtent : (mid * uz < -backExtent ? -backExtent - mid * uz : 0f);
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

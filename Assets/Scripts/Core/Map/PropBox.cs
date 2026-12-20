using System.Collections.Generic;

namespace HideNSeek.Core
{
    /// <summary>One solid block of a prop, axis-aligned: a footprint on the floor plus the heights it fills.</summary>
    public struct PropBox
    {
        public float CenterX;
        public float CenterZ;
        public float HalfX;
        public float HalfZ;

        /// <summary>Height of the underside above the floor; above 0 there is a gap underneath (a roof).</summary>
        public float Bottom;

        public float Top;

        /// <summary>Kilograms of a movable prop's block; 0 for a block that is fixed (a wall to everyone).</summary>
        public float Mass;

        /// <summary>The movable prop's friction coefficient, with <see cref="Mass"/> what a body must overcome to shift it.</summary>
        public float Friction;

        public PropBox(float centerX, float centerZ, float halfX, float halfZ, float bottom, float top)
        {
            CenterX = centerX;
            CenterZ = centerZ;
            HalfX = halfX;
            HalfZ = halfZ;
            Bottom = bottom;
            Top = top;
            Mass = 0f;
            Friction = 0f;
        }

        /// <summary>True when this box overlaps <paramref name="other"/> in 3D (XZ footprint inflated by <paramref name="margin"/> plus Y span).</summary>
        public bool Overlaps(PropBox other, float margin = 0f)
        {
            if (Top <= other.Bottom || other.Top <= Bottom)
            {
                return false;
            }

            float pad = margin > 0f ? margin : 0f;
            return System.Math.Abs(CenterX - other.CenterX) < (HalfX + other.HalfX + pad)
                && System.Math.Abs(CenterZ - other.CenterZ) < (HalfZ + other.HalfZ + pad);
        }
    }

    /// <summary>
    /// A fixed upright block turned about the vertical (a wall, a door post, a cooling tower, a breach's low corner): its centre, the unit
    /// direction of its long side, its two half extents and the heights it fills. The nav grid keeps a body as far from it as the
    /// widest of the body's colliders that reach those heights (<see cref="BodySpec.ClearanceRadius(float, float)"/>).
    /// </summary>
    public struct WallBlock
    {
        public float CenterX;
        public float CenterZ;
        public float AxisX;
        public float AxisZ;
        public float HalfLength;
        public float HalfWidth;

        /// <summary>Heights it fills above the floor (a wall: the floor to above any body).</summary>
        public float Bottom;
        public float Top;

        /// <summary>
        /// A door's lane does not open it: a prop filed as a block (the cooling tower). The lanes are kept open only for the walls and posts of
        /// the doorway; through a tower the lane showed a free way straight into it (2026-11-22).
        /// </summary>
        public bool KeptInLanes;

        public WallBlock(float centerX, float centerZ, float axisX, float axisZ, float halfLength, float halfWidth)
            : this(centerX, centerZ, axisX, axisZ, halfLength, halfWidth, 0f, float.MaxValue)
        {
        }

        public WallBlock(float centerX, float centerZ, float axisX, float axisZ, float halfLength, float halfWidth, float bottom, float top)
        {
            CenterX = centerX;
            CenterZ = centerZ;
            AxisX = axisX;
            AxisZ = axisZ;
            HalfLength = halfLength;
            HalfWidth = halfWidth;
            Bottom = bottom;
            Top = top;
            KeptInLanes = false;
        }

        /// <summary>Flat distance from (x, z) to the block (0 inside it).</summary>
        public float DistanceTo(float x, float z)
        {
            float dx = x - CenterX;
            float dz = z - CenterZ;
            float along = System.Math.Abs(dx * AxisX + dz * AxisZ) - HalfLength;
            float across = System.Math.Abs(-dx * AxisZ + dz * AxisX) - HalfWidth;
            float a = System.Math.Max(along, 0f);
            float b = System.Math.Max(across, 0f);
            return (float)System.Math.Sqrt(a * a + b * b);
        }

        /// <summary>
        /// Exact 2D Separating Axis Theorem (SAT) overlap test between this oriented <see cref="WallBlock"/>
        /// and an axis-aligned <see cref="PropBox"/> (inflated by <paramref name="margin"/>), plus vertical Y overlap.
        /// </summary>
        public bool IntersectsPropBox(PropBox prop, float margin = 0f)
        {
            if (Top <= prop.Bottom || prop.Top <= Bottom)
            {
                return false;
            }

            float pad = margin > 0f ? margin : 0f;
            float hx = prop.HalfX + pad;
            float hz = prop.HalfZ + pad;
            float dx = prop.CenterX - CenterX;
            float dz = prop.CenterZ - CenterZ;

            float ax = AxisX;
            float az = AxisZ;
            float px = -az;
            float pz = ax;

            float absAx = System.Math.Abs(ax);
            float absAz = System.Math.Abs(az);
            float absPx = System.Math.Abs(px);
            float absPz = System.Math.Abs(pz);

            // World X axis
            if (System.Math.Abs(dx) >= hx + HalfLength * absAx + HalfWidth * absPx)
            {
                return false;
            }

            // World Z axis
            if (System.Math.Abs(dz) >= hz + HalfLength * absAz + HalfWidth * absPz)
            {
                return false;
            }

            // Block length axis
            if (System.Math.Abs(dx * ax + dz * az) >= HalfLength + hx * absAx + hz * absAz)
            {
                return false;
            }

            // Block width axis
            if (System.Math.Abs(dx * px + dz * pz) >= HalfWidth + hx * absPx + hz * absPz)
            {
                return false;
            }

            return true;
        }
    }

    public enum PropKind { Crate, Pillar, LowPassage, GasCylinder, RoboticArm, SingleCylinder, SmallCrate, TurnstileFrame, TurnstileCage, Rubble }

    /// <summary>The blocks each kind of prop is made of. Heights are what the rules care about, so they live here.</summary>
    public static class PropShapes
    {
        public const float CrateSize = 1.2f;
        public const float PillarSize = 0.8f;
        public const float PillarHeight = 4f;
        public const float PassageLength = 2.4f;
        public const float PassageInnerWidth = 1.2f;
        public const float PassageWallThickness = 0.3f;
        public const float PassageRoofBottom = 1.2f;
        public const float PassageRoofTop = 1.5f;

        public const float GasCylinderHalfX = 0.55f;
        public const float GasCylinderHalfZ = 0.44f;
        public const float GasCylinderHeight = 1.90f;

        public const float RoboticArmHalfX = 0.75f;
        public const float RoboticArmHalfZ = 0.82f;
        public const float RoboticArmHeight = 2.08f;

        public const float SingleCylinderRadius = 0.115f;
        public const float SingleCylinderHeight = 1.45f;

        public const float SmallCrateHalfX = 0.25f;
        public const float SmallCrateHalfZ = 0.20f;
        public const float SmallCrateHeight = 0.40f;

        // The wreck of a turnstile (D-081): its frame (posts, comb, header) and its cage with the rotor. Never placed by the planner.
        public const float TurnstileFrameHalfX = 1.05f;
        public const float TurnstileFrameHalfZ = 0.15f;
        public const float TurnstileFrameHeight = 2.7f;
        public const float TurnstileCageRadius = 0.72f;
        public const float TurnstileCageHeight = 2.4f;

        // Doubled in size (scale 2.0: 3.72m x 3.68m footprint, 5.2m height)
        public const float CoolingTowerHalfX = 1.86f;
        public const float CoolingTowerHalfZ = 1.84f;
        public const float CoolingTowerHeight = 5.20f;

        /// <summary>
        /// Boxes for one prop centred on (<paramref name="x"/>, <paramref name="z"/>). A low passage runs along X when
        /// <paramref name="alongX"/> is set, otherwise along Z.
        /// </summary>
        public static IReadOnlyList<PropBox> Boxes(PropKind kind, float x, float z, bool alongX)
        {
            switch (kind)
            {
                case PropKind.Crate:
                    return new[] { new PropBox(x, z, CrateSize * 0.5f, CrateSize * 0.5f, 0f, CrateSize) };
                case PropKind.Pillar:
                    return new[] { new PropBox(x, z, PillarSize * 0.5f, PillarSize * 0.5f, 0f, PillarHeight) };
                case PropKind.GasCylinder:
                    return new[] { new PropBox(x, z, GasCylinderHalfX, GasCylinderHalfZ, 0f, GasCylinderHeight) };
                case PropKind.RoboticArm:
                    return new[] { new PropBox(x, z, RoboticArmHalfX, RoboticArmHalfZ, 0f, RoboticArmHeight) };
                case PropKind.SingleCylinder:
                    return new[] { new PropBox(x, z, SingleCylinderRadius, SingleCylinderRadius, 0f, SingleCylinderHeight) };
                case PropKind.SmallCrate:
                    return new[] { new PropBox(x, z, SmallCrateHalfX, SmallCrateHalfZ, 0f, SmallCrateHeight) };
                case PropKind.TurnstileFrame:
                    return new[] { new PropBox(x, z, TurnstileFrameHalfX, TurnstileFrameHalfZ, 0f, TurnstileFrameHeight) };
                case PropKind.TurnstileCage:
                    return new[] { new PropBox(x, z, TurnstileCageRadius, TurnstileCageRadius, 0f, TurnstileCageHeight) };
                default:
                    float halfLength = PassageLength * 0.5f;
                    float halfWall = PassageWallThickness * 0.5f;
                    float wallOffset = PassageInnerWidth * 0.5f + halfWall;
                    float halfOuter = wallOffset + halfWall;
                    return alongX
                        ? new[]
                        {
                            new PropBox(x, z - wallOffset, halfLength, halfWall, 0f, PassageRoofTop),
                            new PropBox(x, z + wallOffset, halfLength, halfWall, 0f, PassageRoofTop),
                            new PropBox(x, z, halfLength, halfOuter, PassageRoofBottom, PassageRoofTop)
                        }
                        : new[]
                        {
                            new PropBox(x - wallOffset, z, halfWall, halfLength, 0f, PassageRoofTop),
                            new PropBox(x + wallOffset, z, halfWall, halfLength, 0f, PassageRoofTop),
                            new PropBox(x, z, halfOuter, halfLength, PassageRoofBottom, PassageRoofTop)
                        };
            }
        }
    }
}

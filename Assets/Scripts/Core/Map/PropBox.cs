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

        public PropBox(float centerX, float centerZ, float halfX, float halfZ, float bottom, float top)
        {
            CenterX = centerX;
            CenterZ = centerZ;
            HalfX = halfX;
            HalfZ = halfZ;
            Bottom = bottom;
            Top = top;
        }
    }

    public enum PropKind { Crate, Pillar, LowPassage }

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

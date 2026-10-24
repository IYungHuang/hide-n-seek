using System;

namespace HideNSeek.Core
{
    /// <summary>
    /// One low passage in the world: a short crawl with a mouth at each end. The rules use it to know where the
    /// passage is, which mouth is nearer a point, and whether a point is inside it (plus a margin past the mouths).
    /// </summary>
    public readonly struct PassageInfo
    {
        public readonly float CenterX;
        public readonly float CenterZ;

        /// <summary>True when the passage runs along X, so its mouths face east and west.</summary>
        public readonly bool AlongX;

        /// <summary>Half the crawl's length: centre to the mouth on the floor.</summary>
        public readonly float HalfLength;

        /// <summary>Half the footprint across the crawl, including the side walls.</summary>
        public readonly float HalfWidth;

        public PassageInfo(float centerX, float centerZ, bool alongX)
        {
            CenterX = centerX;
            CenterZ = centerZ;
            AlongX = alongX;
            HalfLength = PropShapes.PassageLength * 0.5f;
            HalfWidth = PropShapes.PassageInnerWidth * 0.5f + PropShapes.PassageWallThickness;
        }

        /// <summary>A point on the axis <paramref name="standOff"/> metres past the given end (0 is the negative end).</summary>
        public void Mouth(int end, float standOff, out float x, out float z)
        {
            float offset = (end == 0 ? -1f : 1f) * (HalfLength + standOff);
            if (AlongX)
            {
                x = CenterX + offset;
                z = CenterZ;
            }
            else
            {
                x = CenterX;
                z = CenterZ + offset;
            }
        }

        /// <summary>Which end (0 or 1) is nearer a point.</summary>
        public int NearerMouth(float x, float z)
        {
            Mouth(0, 0f, out float x0, out float z0);
            Mouth(1, 0f, out float x1, out float z1);
            float d0 = (x - x0) * (x - x0) + (z - z0) * (z - z0);
            float d1 = (x - x1) * (x - x1) + (z - z1) * (z - z1);
            return d0 <= d1 ? 0 : 1;
        }

        /// <summary>
        /// Inside the footprint stretched <paramref name="margin"/> metres past both mouths along its axis. The margin
        /// does not widen it sideways: a point beside a mouth is not in the passage.
        /// </summary>
        public bool InZone(float x, float z, float margin)
        {
            float along = AlongX ? x - CenterX : z - CenterZ;
            float across = AlongX ? z - CenterZ : x - CenterX;
            return Math.Abs(along) <= HalfLength + margin && Math.Abs(across) <= HalfWidth;
        }
    }
}

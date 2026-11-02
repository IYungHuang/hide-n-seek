using System;

namespace HideNSeek.Core
{
    /// <summary>
    /// Whether a body can walk up to a door (the user's pick, 2026-11-02): the one rule the onis route by and the map is built to.
    /// A body lines up on the door's axis a leaf length plus its widest half width in front of the door; when a block takes that spot
    /// it lines up at the free point on the axis nearest to it (0.25 m in front of the door to 2.5 m further back), and the point must
    /// lie in the room proper (<see cref="RoomNavGrid.InMainRegion"/>). A cooling tower stood in front of a door and the Breaker,
    /// unable to reach it, stood still in front of the tower (the user's recording).
    /// </summary>
    public static class DoorwayClearance
    {
        public const float Step = 0.25f;
        public const float FurtherBack = 2.5f;

        /// <summary>How far in front of the door a body of half width <paramref name="halfWidth"/> lines up: a leaf swinging toward it clears it.</summary>
        public static float Approach(float leafLength, float halfWidth) => leafLength + halfWidth;

        /// <summary>How far the body's centre may be off the door's axis and still pass the posts (at least 5 cm).</summary>
        public static float Lane(float halfOpening, float halfWidth) => Math.Max(0.05f, halfOpening - halfWidth);

        /// <summary>
        /// The line-up point in front of a door at (<paramref name="doorX"/>, <paramref name="doorZ"/>) whose axis out of the room is
        /// (<paramref name="outX"/>, <paramref name="outZ"/>); false when the whole axis is taken. A null grid (no props) always fits.
        /// </summary>
        public static bool FreeApproach(RoomNavGrid grid, float doorX, float doorZ, float outX, float outZ, float approach, bool allowCrouch,
            out float pointX, out float pointZ)
        {
            pointX = doorX - outX * approach;
            pointZ = doorZ - outZ * approach;
            if (grid == null)
            {
                return true;
            }

            for (int k = 0; k <= 2 * (int)Math.Ceiling((approach + FurtherBack) / Step); k++)
            {
                float distance = approach + ((k & 1) == 0 ? 1f : -1f) * ((k + 1) / 2) * Step;
                if (distance < Step || distance > approach + FurtherBack)
                {
                    continue;
                }

                float x = doorX - outX * distance;
                float z = doorZ - outZ * distance;
                if (!grid.IsBlocked(x, z, allowCrouch) && grid.InMainRegion(x, z, allowCrouch))
                {
                    pointX = x;
                    pointZ = z;
                    return true;
                }
            }

            return false;
        }

        /// <summary>The widest oni kind's body (its widest collider, <see cref="BodySpec.ClearanceRadius(float, float)"/>).</summary>
        public static BodySpec WidestOni()
        {
            BodySpec widest = null;
            foreach (OniArchetypeDefinition kind in OniArchetypeCatalog.All)
            {
                BodySpec body = kind.Body();
                if (widest == null || body.ClearanceRadius(0f, float.MaxValue) > widest.ClearanceRadius(0f, float.MaxValue))
                {
                    widest = body;
                }
            }

            return widest;
        }
    }
}

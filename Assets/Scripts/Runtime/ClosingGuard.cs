using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// What a piece of wall that closes by itself (a roll-up grate, a bulkhead door's leaves, a wall panel sliding back, D-081) asks
    /// before it moves: is a body in the way. Anyone with a non-kinematic rigid body counts (players, onis, loose props, a carried crate);
    /// the floor, walls and posts are static or belong to a room's kinematic body and do not. The piece waits where it is and goes on when the
    /// body has left; it never pushes and never hurts.
    /// </summary>
    public static class ClosingGuard
    {
        /// <summary>How far short of a body a closing piece stops (m): it waits this close to a head or a shoulder, never touching.</summary>
        public const float Clearance = 0.1f;

        private static readonly Collider[] Hits = new Collider[64];

        /// <summary>Whether a body overlaps the oriented box.</summary>
        public static bool BodyIn(Vector3 center, Vector3 halfExtents, Quaternion rotation)
        {
            int count = Physics.OverlapBoxNonAlloc(center, halfExtents, Hits, rotation, GrayboxLayers.Queries, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Rigidbody body = Hits[i].attachedRigidbody;
                if (body != null && !body.isKinematic)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The same for a box given in a transform's own frame.</summary>
        public static bool BodyIn(Transform frame, Vector3 localCenter, Vector3 halfExtents)
        {
            return BodyIn(frame.TransformPoint(localCenter), halfExtents, frame.rotation);
        }
    }
}

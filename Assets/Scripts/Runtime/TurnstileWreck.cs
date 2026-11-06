using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// The frame of a fallen turnstile (D-081; the model is in the comment above <c>Door.Collapse</c>). It tips on a hinge to the room's
    /// body until it is <c>releaseDegrees</c> from standing, then falls free; when it has lain still for <see cref="RestSeconds"/>
    /// it stops being a prop: its colliders join the room it lies in, like a wall, so that what stands on it rides the room (a moving
    /// room carries it; a rigid body of its own would not be the floor <c>RoomPlatform</c> finds under a body standing on it).
    /// </summary>
    public sealed class TurnstileWreck : MonoBehaviour
    {
        public const float RestSeconds = 0.5f;

        private const float RestSpeed = 0.05f;

        /// <summary>This far from standing it counts as down even if it has met nothing yet (it is going over the rim, into the abyss), and this long after letting go.</summary>
        private const float LandedDegrees = 85f;

        private const float LandedAfterSeconds = 2f;

        private Door door;
        private bool landed;
        private float fallTime;
        private HingeJoint hinge;
        private PhysicalProp prop;
        private RoomMap map;
        private float releaseDegrees;
        private float restTime;

        public void Begin(Door owner, HingeJoint joint, PhysicalProp frame, RoomMap roomMap, float release)
        {
            door = owner;
            hinge = joint;
            prop = frame;
            map = roomMap;
            releaseDegrees = release;
        }

        private void FixedUpdate()
        {
            if (hinge != null)
            {
                if (Vector3.Angle(transform.up, Vector3.up) >= releaseDegrees)
                {
                    Destroy(hinge);
                    hinge = null;
                }

                return;
            }

            fallTime += Time.fixedDeltaTime;
            if (fallTime >= LandedAfterSeconds || Vector3.Angle(transform.up, Vector3.up) >= LandedDegrees)
            {
                Land();
            }

            Rigidbody body = prop.Body;
            bool still = body.IsSleeping() || (body.linearVelocity.sqrMagnitude < RestSpeed * RestSpeed && body.angularVelocity.sqrMagnitude < RestSpeed * RestSpeed);
            restTime = still ? restTime + Time.fixedDeltaTime : 0f;
            if (restTime >= RestSeconds)
            {
                Land();
                Settle(gameObject, prop, map);
                Destroy(this);
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            // Once it is let go, the first thing it meets is the landing; before that its foot rests on the floor.
            if (hinge == null)
            {
                Land();
            }
        }

        private void Land()
        {
            if (!landed)
            {
                landed = true;
                door?.CollapseLanded();
            }
        }

        /// <summary>The frame becomes part of the room under it: no longer a prop, no rigid body of its own.</summary>
        public static void Settle(GameObject frame, PhysicalProp prop, RoomMap map)
        {
            // By where its mass lies: the root stays at the foot of the frame, on the line between two rooms.
            Rigidbody body = frame.GetComponent<Rigidbody>();
            Room room = map != null ? map.Nearest(body != null ? body.worldCenterOfMass : frame.transform.position) : null;
            if (prop != null)
            {
                Destroy(prop);
            }

            if (room != null)
            {
                frame.transform.SetParent(room.transform, true);
            }

            if (body != null)
            {
                Destroy(body);
            }
        }
    }
}

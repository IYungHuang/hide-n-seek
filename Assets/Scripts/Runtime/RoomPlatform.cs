using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// A room that can move (moving rooms, D-075): a kinematic body that carries everything the room owns (walls, floor, door
    /// frames, fixed furniture) and the hinges of its doors. It is moved in the physics step by <see cref="MoveTo"/>; what stands on
    /// it is carried by friction like anything on a moving floor, so the inertia is the engine's. Rooms do not turn in this version.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class RoomPlatform : MonoBehaviour
    {
        private Room room;
        private Vector3 target;
        private Vector3 lastApplied;
        private Vector3 lastVelocity;

        public Rigidbody Body { get; private set; }

        /// <summary>Where the room stands when the floor is closed up.</summary>
        public Vector3 Home { get; private set; }

        /// <summary>How the platform is moving in the last physics step (m/s).</summary>
        public Vector3 Velocity { get; private set; }

        /// <summary>Change of <see cref="Velocity"/> between the last two physics steps (m/s^2).</summary>
        public Vector3 Acceleration { get; private set; }

        /// <summary>Velocity of the platform's surface at <paramref name="point"/>. Rooms do not turn, so it is the same everywhere.</summary>
        public Vector3 PointVelocity(Vector3 point) => Velocity;

        /// <summary>Offset from <see cref="Home"/> the platform is at (as of the last physics step).</summary>
        public Vector3 Offset => lastApplied - Home;

        public static RoomPlatform Attach(Room room)
        {
            RoomPlatform platform = room.gameObject.AddComponent<RoomPlatform>();
            platform.room = room;
            platform.Home = room.transform.position;
            platform.target = platform.lastApplied = platform.Home;

            Rigidbody body = room.gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            platform.Body = body;
            return platform;
        }

        /// <summary>Where the platform should be at the next physics step: <see cref="Home"/> plus <paramref name="offset"/>.</summary>
        public void MoveTo(Vector3 offset)
        {
            target = Home + offset;
        }

        /// <summary>Back at <see cref="Home"/> at once and at rest.</summary>
        public void SnapHome()
        {
            target = lastApplied = Home;
            Velocity = lastVelocity = Acceleration = Vector3.zero;
            if (Body != null)
            {
                Body.position = Home;
                transform.position = Home;
            }

            if (room != null)
            {
                room.Center = Home;
            }
        }

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            if (dt <= 0f)
            {
                return;
            }

            Vector3 velocity = (target - lastApplied) / dt;
            Acceleration = (velocity - lastVelocity) / dt;
            Velocity = velocity;
            lastVelocity = velocity;
            lastApplied = target;
            Body.MovePosition(target);
            if (room != null)
            {
                room.Center = target;
            }
        }
    }
}

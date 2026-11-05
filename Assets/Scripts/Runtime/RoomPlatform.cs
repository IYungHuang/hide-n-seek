using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// A room that can move (moving rooms, D-075): a kinematic body that carries everything the room owns (walls, floor, door
    /// frames, fixed furniture) and the hinges of its doors. It is moved in the physics step by <see cref="MoveTo(Vector3, float)"/>,
    /// sliding and turning about its middle; what stands on it is carried by friction like anything on a moving floor, so the inertia is
    /// the engine's. Yaw is a Unity Euler yaw in degrees, added to the room's <see cref="HomeRotation"/> (positive turns clockwise
    /// seen from above, the sign Quaternion.Euler(0, yaw, 0) has).
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class RoomPlatform : MonoBehaviour
    {
        private Room room;
        private Vector3 target;
        private float targetYaw;
        private Vector3 lastApplied;
        private float lastYaw;
        private Vector3 lastVelocity;
        private float lastYawRate;

        public Rigidbody Body { get; private set; }

        /// <summary>Where the room stands when the floor is closed up, and how it is turned then.</summary>
        public Vector3 Home { get; private set; }

        public Quaternion HomeRotation { get; private set; } = Quaternion.identity;

        /// <summary>How the platform is moving in the last physics step (m/s, of its middle).</summary>
        public Vector3 Velocity { get; private set; }

        /// <summary>Change of <see cref="Velocity"/> between the last two physics steps (m/s^2).</summary>
        public Vector3 Acceleration { get; private set; }

        /// <summary>How fast the platform is turning in the last physics step (degrees per second, Unity's yaw sign).</summary>
        public float YawRate { get; private set; }

        /// <summary>Change of <see cref="YawRate"/> between the last two physics steps (degrees per second squared).</summary>
        public float YawAcceleration { get; private set; }

        /// <summary>Yaw from <see cref="HomeRotation"/> as of the last physics step (degrees).</summary>
        public float Yaw => lastYaw;

        /// <summary>Velocity of the platform's surface at <paramref name="point"/>: its middle's velocity plus the turn about it.</summary>
        public Vector3 PointVelocity(Vector3 point)
        {
            Vector3 radius = point - lastApplied;
            radius.y = 0f;
            return Velocity + Vector3.Cross(Vector3.up * (YawRate * Mathf.Deg2Rad), radius);
        }

        /// <summary>
        /// Acceleration of the platform's surface at <paramref name="point"/> (m/s^2): the middle's, the turn's speeding up or slowing
        /// down along the circle (alpha x r) and its pull toward the middle (omega x (omega x r)). What a body standing there has to
        /// be held against.
        /// </summary>
        public Vector3 PointAcceleration(Vector3 point)
        {
            Vector3 radius = point - lastApplied;
            radius.y = 0f;
            Vector3 omega = Vector3.up * (YawRate * Mathf.Deg2Rad);
            Vector3 alpha = Vector3.up * (YawAcceleration * Mathf.Deg2Rad);
            return Acceleration + Vector3.Cross(alpha, radius) + Vector3.Cross(omega, Vector3.Cross(omega, radius));
        }

        /// <summary>Offset from <see cref="Home"/> the platform is at (as of the last physics step).</summary>
        public Vector3 Offset => lastApplied - Home;

        /// <summary>A point of the room given by its place in the room's own frame, in the world as the room stands (as of the last physics step).</summary>
        public Vector3 ToWorld(Vector3 local) => lastApplied + AppliedRotation * local;

        /// <summary>The place in the room's own frame of a world point.</summary>
        public Vector3 ToLocal(Vector3 world) => Quaternion.Inverse(AppliedRotation) * (world - lastApplied);

        private Quaternion AppliedRotation => Quaternion.Euler(0f, lastYaw, 0f) * HomeRotation;

        public static RoomPlatform Attach(Room room)
        {
            RoomPlatform platform = room.gameObject.AddComponent<RoomPlatform>();
            platform.room = room;
            platform.Home = room.transform.position;
            platform.HomeRotation = room.transform.rotation;
            platform.target = platform.lastApplied = platform.Home;

            Rigidbody body = room.gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            platform.Body = body;
            return platform;
        }

        /// <summary>Where the platform should be at the next physics step: <see cref="Home"/> plus <paramref name="offset"/>, not turned.</summary>
        public void MoveTo(Vector3 offset) => MoveTo(offset, 0f);

        /// <summary>As above, turned <paramref name="yawDegrees"/> from <see cref="HomeRotation"/> (about the room's middle).</summary>
        public void MoveTo(Vector3 offset, float yawDegrees)
        {
            target = Home + offset;
            targetYaw = yawDegrees;
        }

        /// <summary>The room now stands, closed up, at this place and turn: where it is home from here on. Everything at rest.</summary>
        public void SetHome(Vector3 position, Quaternion rotation)
        {
            Home = position;
            HomeRotation = rotation;
            SnapHome();
        }

        /// <summary>
        /// Home moves to <paramref name="position"/> and <paramref name="rotation"/> without the room moving: its place in the world and
        /// its speed stay as they are, only what they are measured from changes (a room whose swap is done and now closes up on its new
        /// cell).
        /// </summary>
        public void Rehome(Vector3 position, Quaternion rotation)
        {
            float oldYaw = HomeRotation.eulerAngles.y;
            float newYaw = rotation.eulerAngles.y;
            // The same orientation, measured from the new home: the representative nearest to straight.
            float relative = Mathf.DeltaAngle(0f, oldYaw + lastYaw - newYaw);
            float shift = relative - lastYaw;
            lastYaw += shift;
            targetYaw += shift;
            Home = new Vector3(position.x, Home.y, position.z);
            HomeRotation = rotation;
        }

        /// <summary>Back at <see cref="Home"/> at once and at rest.</summary>
        public void SnapHome()
        {
            target = lastApplied = Home;
            targetYaw = lastYaw = 0f;
            Velocity = lastVelocity = Acceleration = Vector3.zero;
            YawRate = lastYawRate = YawAcceleration = 0f;
            if (Body != null)
            {
                Body.position = Home;
                Body.rotation = HomeRotation;
                transform.SetPositionAndRotation(Home, HomeRotation);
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
            float yawRate = (targetYaw - lastYaw) / dt;
            YawAcceleration = (yawRate - lastYawRate) / dt;
            YawRate = yawRate;
            lastYawRate = yawRate;
            lastApplied = target;
            lastYaw = targetYaw;
            Body.MovePosition(target);
            Body.MoveRotation(Quaternion.Euler(0f, targetYaw, 0f) * HomeRotation);
            if (room != null)
            {
                room.Center = target;
            }
        }
    }
}

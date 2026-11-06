using System;

namespace HideNSeek.Core
{
    /// <summary>Tunables for one door type. A heavier door is a different definition, not different rules.</summary>
    [Serializable]
    public sealed class DoorDefinition
    {
        public float OpeningWidth = 1.8f;
        public float MaxAngle = 90f;
        public float OpenSpeed = 240f;
        public float CloseSpeed = 120f;
        /// <summary>
        /// Where a peeker's hand wants the leaves (degrees). The closer's spring sags the hold to about 24 (Door.HeldPeekAngle), under
        /// <see cref="NoiseThresholdAngle"/>, where the two leaves' thick tips leave a crack about 4 cm wide (D-027).
        /// </summary>
        public float PeekAngle = 26f;
        public float PeekNoise = 0.05f;
        public float NoiseThresholdAngle = 25f;

        private readonly DoorLeafSpec leaf = new DoorLeafSpec();

        /// <summary>One leaf: 50 kg, half the opening wide. The door opens by its mass and hinge, not by a fixed kick (D-058).</summary>
        public DoorLeafSpec Leaf
        {
            get
            {
                leaf.Width = OpeningWidth * 0.5f;
                return leaf;
            }
        }

        /// <summary>How fast the swing a kick started dies away (1/s) once the pusher stops pressing.</summary>
        public float HingeDamping = 2.5f;

        /// <summary>
        /// Seconds the closer (a double-acting spring hinge, critically damped) takes to bring a leaf let go at rest at
        /// <see cref="MaxAngle"/> to under <see cref="ClosedDegrees"/>. The spring's stiffness is worked out from it and the
        /// leaf's inertia; 2 s is the user's pick (2026-11-01) for a door that does not stand open long.
        /// </summary>
        public float CloseSeconds = 2f;

        /// <summary>Angle (degrees) under which a closing leaf counts as shut for <see cref="CloseSeconds"/>.</summary>
        public float ClosedDegrees = 2f;
    }

    /// <summary>Someone pushing the door. <see cref="Side"/> is the side they stand on (-1, 1); 0 means nobody.</summary>
    public struct DoorPush
    {
        public int Side;
        public float Loudness;

        /// <summary>How fast the door swings open this tick, degrees per second; 0 = the definition's <see cref="DoorDefinition.OpenSpeed"/>.</summary>
        public float OpenSpeed;
    }

    /// <summary>Two-way swinging door: opens away from the pusher, springs shut, holds a narrow crack for peeking.</summary>
    public sealed class SwingDoor
    {
        private readonly DoorDefinition def;
        private int activeSide;
        private int previousPeekSide;
        private bool noiseArmed = true;
        private bool hasNoise;
        private float pendingNoise;

        /// <summary>Signed degrees; the sign is the swing side (opposite the pusher). 0 is closed.</summary>
        public float Angle { get; private set; }

        public bool IsClosed => Math.Abs(Angle) < 0.5f;

        /// <summary>The wanted opening was cut short by an obstacle (the rules see one) or the leaves cannot turn (the physics says so).</summary>
        public bool IsJammed => rulesJam || physicalJam;

        private bool rulesJam;
        private bool physicalJam;

        /// <summary>Where the rules want the door this tick, degrees (signed), after the obstacles' limit. Set by <see cref="Tick"/>.</summary>
        public float TargetAngle { get; private set; }

        /// <summary>The fastest (degrees per second) the rules let the door turn this tick toward <see cref="TargetAngle"/>.</summary>
        public float DriveSpeed { get; private set; }

        /// <summary>The physics reports that a leaf cannot turn the way it is driven (something in the way pushes back).</summary>
        public void SetPhysicalJam(bool jammed) => physicalJam = jammed;

        /// <summary>Barricade hit points remaining (0 = normal door, >0 = locked shut by door jammer).</summary>
        public int BarricadeHealth { get; private set; }
        public bool IsBarricaded => BarricadeHealth > 0;

        public void Barricade(int hits = 3)
        {
            BarricadeHealth = hits;
            Angle = 0f;
        }

        public bool HitBarricade(int damage = 1)
        {
            if (BarricadeHealth > 0)
            {
                BarricadeHealth = Math.Max(0, BarricadeHealth - damage);
                return BarricadeHealth <= 0;
            }
            return true;
        }

        public void ClearBarricade()
        {
            BarricadeHealth = 0;
        }

        public SwingDoor(DoorDefinition definition)
        {
            def = definition;
        }

        public void Reset()
        {
            Angle = 0f;
            activeSide = 0;
            previousPeekSide = 0;
            noiseArmed = true;
            hasNoise = false;
            pendingNoise = 0f;
            rulesJam = false;
            physicalJam = false;
            TargetAngle = 0f;
            DriveSpeed = 0f;
            BarricadeHealth = 0;
        }

        public bool TryTakeNoise(out float loudness)
        {
            loudness = pendingNoise;
            bool had = hasNoise;
            hasNoise = false;
            pendingNoise = 0f;
            return had;
        }

        /// <param name="maxOpenAngle">Largest |angle| allowed by obstacles on the swing side; pass MaxAngle when clear.</param>
        /// <param name="blockClose">Someone is still standing in the doorway: the door may open further but must not swing back onto them.</param>
        public void Tick(float deltaTime, DoorPush push, int peekSide, float maxOpenAngle, bool blockClose = false)
        {
            Step(deltaTime, push, peekSide, maxOpenAngle, blockClose, false, 0f);
        }

        /// <summary>
        /// The same rules for a door whose leaves are real bodies: <paramref name="measuredAngle"/> is where they are, the angle
        /// is not moved here, and <see cref="TargetAngle"/> / <see cref="DriveSpeed"/> say where and how fast the rules want
        /// them to go (the hinge motor does the turning).
        /// </summary>
        public void Tick(float deltaTime, DoorPush push, int peekSide, float maxOpenAngle, bool blockClose, float measuredAngle)
        {
            Step(deltaTime, push, peekSide, maxOpenAngle, blockClose, true, measuredAngle);
        }

        private void Step(float deltaTime, DoorPush push, int peekSide, float maxOpenAngle, bool blockClose, bool measured, float measuredAngle)
        {
            float previousAbs = Math.Abs(Angle);
            if (measured)
            {
                Angle = measuredAngle;
            }

            if (IsBarricaded)
            {
                Angle = 0f;
                TargetAngle = 0f;
                DriveSpeed = def.CloseSpeed;
                rulesJam = push.Side != 0;
                return;
            }

            int side = ResolvePushSide(push.Side, true);

            float wanted;
            if (side != 0)
            {
                wanted = -side * def.MaxAngle;
            }
            else if (peekSide != 0)
            {
                wanted = -peekSide * def.PeekAngle;
            }
            else
            {
                wanted = 0f;
            }

            float limit = Math.Max(0f, maxOpenAngle);
            rulesJam = Math.Abs(wanted) > limit + 0.01f;
            float target = Math.Sign(wanted) * Math.Min(Math.Abs(wanted), limit);
            if (blockClose && Math.Abs(target) < Math.Abs(Angle))
            {
                target = Angle;
            }

            bool opening = Math.Abs(target) > Math.Abs(Angle) && (Angle == 0f || Math.Sign(target) == Math.Sign(Angle));
            float speed = opening ? (side != 0 && push.OpenSpeed > 0f ? push.OpenSpeed : def.OpenSpeed) : def.CloseSpeed;
            TargetAngle = target;
            DriveSpeed = speed;
            if (!measured)
            {
                previousAbs = Math.Abs(Angle);
                Angle = MoveToward(Angle, target, speed * deltaTime);
            }

            if (side == 0 && peekSide != 0 && previousPeekSide == 0)
            {
                RaiseNoise(def.PeekNoise);
            }

            float absAngle = Math.Abs(Angle);
            if (absAngle < def.NoiseThresholdAngle * 0.5f)
            {
                noiseArmed = true;
            }

            if (side != 0 && noiseArmed && previousAbs < def.NoiseThresholdAngle && absAngle >= def.NoiseThresholdAngle)
            {
                noiseArmed = false;
                RaiseNoise(push.Loudness);
            }

            previousPeekSide = peekSide;
            if (side == 0 && IsClosed)
            {
                activeSide = 0;
            }
        }

        /// <summary>The side that would actually push if <paramref name="pushSide"/> asked now, without changing anything.</summary>
        public int PreviewPushSide(int pushSide) => ResolvePushSide(pushSide, false);

        /// <summary>Forget which side is holding the door (the holder has left).</summary>
        public void ClearActiveSide() => activeSide = 0;

        /// <summary>While the door is held open from one side, a push from the other side does not fight it.</summary>
        private int ResolvePushSide(int pushSide, bool commit)
        {
            if (pushSide == 0)
            {
                if (commit)
                {
                    activeSide = 0;
                }

                return 0;
            }

            if (activeSide != 0 && Math.Abs(Angle) > 5f && pushSide == -activeSide)
            {
                return activeSide;
            }

            if (commit)
            {
                activeSide = pushSide;
            }

            return pushSide;
        }

        private void RaiseNoise(float loudness)
        {
            hasNoise = true;
            pendingNoise = Math.Max(pendingNoise, loudness);
        }

        private static float MoveToward(float from, float to, float maxDelta)
        {
            float delta = to - from;
            return Math.Abs(delta) <= maxDelta ? to : from + Math.Sign(delta) * maxDelta;
        }
    }

    public static class DoorGeometry
    {
        /// <summary>
        /// Largest angle in degrees (0 to maxAngle) a leaf can swing toward <paramref name="swingSign"/> before it touches
        /// a round obstacle. The leaf runs from the hinge along the closed direction for leafLength.
        /// </summary>
        public static float MaxClearAngle(
            float hingeX, float hingeZ, float closedDirX, float closedDirZ, float leafLength,
            float obstacleX, float obstacleZ, float obstacleRadius, int swingSign, float maxAngle)
        {
            double length = Math.Sqrt(closedDirX * closedDirX + closedDirZ * closedDirZ);
            if (length < 1e-6)
            {
                return maxAngle;
            }

            double dirX = closedDirX / length;
            double dirZ = closedDirZ / length;

            for (int degrees = 0; degrees <= (int)Math.Ceiling(maxAngle); degrees++)
            {
                double radians = swingSign * degrees * Math.PI / 180.0;
                double cos = Math.Cos(radians);
                double sin = Math.Sin(radians);
                double leafX = dirX * cos - dirZ * sin;
                double leafZ = dirX * sin + dirZ * cos;

                if (DistanceToSegment(obstacleX - hingeX, obstacleZ - hingeZ, leafX * leafLength, leafZ * leafLength) < obstacleRadius)
                {
                    return Math.Max(0f, degrees - 1);
                }
            }

            return maxAngle;
        }

        private static double DistanceToSegment(double px, double pz, double sx, double sz)
        {
            double lengthSquared = sx * sx + sz * sz;
            double t = lengthSquared < 1e-9 ? 0.0 : Math.Max(0.0, Math.Min(1.0, (px * sx + pz * sz) / lengthSquared));
            double dx = px - sx * t;
            double dz = pz - sz * t;
            return Math.Sqrt(dx * dx + dz * dz);
        }
    }
}

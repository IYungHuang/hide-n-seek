using System;

namespace HideNSeek.Core
{
    /// <summary>Engine-free 3D vector for pure-logic spring bone simulation in <c>HideNSeek.Core</c>.</summary>
    public readonly struct SpringVec3
    {
        public readonly float X;
        public readonly float Y;
        public readonly float Z;

        public SpringVec3(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public float LengthSq => X * X + Y * Y + Z * Z;
        public float Length => (float)Math.Sqrt(LengthSq);

        public SpringVec3 Normalized
        {
            get
            {
                float len = Length;
                return len > 1e-7f ? new SpringVec3(X / len, Y / len, Z / len) : new SpringVec3(0f, 0f, 0f);
            }
        }

        public static float Dot(SpringVec3 a, SpringVec3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;

        public static SpringVec3 Cross(SpringVec3 a, SpringVec3 b) => new SpringVec3(
            a.Y * b.Z - a.Z * b.Y,
            a.Z * b.X - a.X * b.Z,
            a.X * b.Y - a.Y * b.X);

        public static float Distance(SpringVec3 a, SpringVec3 b) => (a - b).Length;

        public static SpringVec3 Lerp(SpringVec3 a, SpringVec3 b, float t) => new SpringVec3(
            a.X + (b.X - a.X) * t,
            a.Y + (b.Y - a.Y) * t,
            a.Z + (b.Z - a.Z) * t);

        public static SpringVec3 operator +(SpringVec3 a, SpringVec3 b) => new SpringVec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static SpringVec3 operator -(SpringVec3 a, SpringVec3 b) => new SpringVec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static SpringVec3 operator *(SpringVec3 v, float s) => new SpringVec3(v.X * s, v.Y * s, v.Z * s);
        public static SpringVec3 operator *(float s, SpringVec3 v) => new SpringVec3(v.X * s, v.Y * s, v.Z * s);
    }

    /// <summary>Analytical capsule (or sphere when <see cref="A"/> == <see cref="B"/>) used to push cloth nodes clear of limbs and torso.</summary>
    public struct SpringCapsule
    {
        public SpringVec3 A;
        public SpringVec3 B;
        public float Radius;

        public SpringCapsule(SpringVec3 a, SpringVec3 b, float radius)
        {
            A = a;
            B = b;
            Radius = radius;
        }

        public static SpringVec3 PushOut(SpringVec3 point, float pointRadius, in SpringCapsule capsule)
        {
            SpringVec3 ab = capsule.B - capsule.A;
            float abLenSq = ab.LengthSq;
            float t = abLenSq > 1e-10f ? Clamp01(SpringVec3.Dot(point - capsule.A, ab) / abLenSq) : 0f;
            SpringVec3 q = capsule.A + ab * t;
            SpringVec3 delta = point - q;
            float dist = delta.Length;
            float minRadius = capsule.Radius + pointRadius;
            if (dist >= minRadius || minRadius <= 0f)
            {
                return point;
            }

            if (dist > 1e-6f)
            {
                return q + delta * (minRadius / dist);
            }

            // Degenerate center hit: pick a unit vector orthogonal to the capsule axis.
            SpringVec3 fallback;
            if (abLenSq <= 1e-10f)
            {
                fallback = new SpringVec3(0f, 0f, 1f);
            }
            else
            {
                SpringVec3 axis = ab.Normalized;
                SpringVec3 refAxis = Math.Abs(axis.Z) < 0.9f ? new SpringVec3(0f, 0f, 1f) : new SpringVec3(1f, 0f, 0f);
                fallback = SpringVec3.Cross(axis, refAxis).Normalized;
            }

            return q + fallback * minRadius;
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }

    /// <summary>Analytical oriented bounding box (walls, doorframes, pillars) for soft-body collision.</summary>
    public struct SpringBox
    {
        public SpringVec3 Center;
        public SpringVec3 AxisX;
        public SpringVec3 AxisY;
        public SpringVec3 AxisZ;
        public SpringVec3 HalfExtents;

        public SpringBox(
            SpringVec3 center,
            SpringVec3 axisX,
            SpringVec3 axisY,
            SpringVec3 axisZ,
            SpringVec3 halfExtents)
        {
            Center = center;
            AxisX = axisX;
            AxisY = axisY;
            AxisZ = axisZ;
            HalfExtents = halfExtents;
        }

        public static SpringVec3 PushOut(SpringVec3 point, float pointRadius, in SpringBox box)
        {
            if (pointRadius < 0f)
            {
                pointRadius = 0f;
            }

            SpringVec3 d = point - box.Center;
            float lx = SpringVec3.Dot(d, box.AxisX);
            float ly = SpringVec3.Dot(d, box.AxisY);
            float lz = SpringVec3.Dot(d, box.AxisZ);

            float hx = box.HalfExtents.X;
            float hy = box.HalfExtents.Y;
            float hz = box.HalfExtents.Z;

            float cx = Clamp(lx, -hx, hx);
            float cy = Clamp(ly, -hy, hy);
            float cz = Clamp(lz, -hz, hz);

            float dx = lx - cx;
            float dy = ly - cy;
            float dz = lz - cz;
            float distSq = dx * dx + dy * dy + dz * dz;

            if (distSq >= pointRadius * pointRadius)
            {
                return point;
            }

            float plx = lx;
            float ply = ly;
            float plz = lz;

            if (distSq > 1e-10f)
            {
                float invDist = 1f / (float)Math.Sqrt(distSq);
                plx = cx + dx * invDist * pointRadius;
                ply = cy + dy * invDist * pointRadius;
                plz = cz + dz * invDist * pointRadius;
            }
            else
            {
                float penX = hx - Math.Abs(lx);
                float penY = hy - Math.Abs(ly);
                float penZ = hz - Math.Abs(lz);

                if (penX <= penY && penX <= penZ)
                {
                    plx = (lx >= 0f ? 1f : -1f) * (hx + pointRadius);
                }
                else if (penY <= penZ)
                {
                    ply = (ly >= 0f ? 1f : -1f) * (hy + pointRadius);
                }
                else
                {
                    plz = (lz >= 0f ? 1f : -1f) * (hz + pointRadius);
                }
            }

            return box.Center + box.AxisX * plx + box.AxisY * ply + box.AxisZ * plz;
        }

        private static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);
    }

    /// <summary>Lateral or diagonal fabric cohesion constraint between two simulated nodes on adjacent chains.</summary>
    public struct SpringLink
    {
        public int ChainA;
        public int NodeA;
        public int ChainB;
        public int NodeB;
        public float RestDistance;
        public float MinRatio;
        public float MaxRatio;

        public SpringLink(int chainA, int nodeA, int chainB, int nodeB, float restDistance, float minRatio = 0.68f, float maxRatio = 1.08f)
        {
            ChainA = chainA;
            NodeA = nodeA;
            ChainB = chainB;
            NodeB = nodeB;
            RestDistance = restDistance;
            MinRatio = minRatio;
            MaxRatio = maxRatio;
        }
    }

    /// <summary>Tuning parameters for <see cref="SpringBoneSolver"/>.</summary>
    public struct SpringBoneConfig
    {
        /// <summary>Exponential world-space air drag rate (1/s).</summary>
        public float Drag;

        /// <summary>Root-relative internal fabric damping rate (1/s) that kills rubbery oscillation without killing wind trail.</summary>
        public float InternalDamping;

        /// <summary>Bending stiffness at the root segment (1/s²), tapering quadratically to 0 at the hem.</summary>
        public float Stiffness;

        /// <summary>World-space gravity acceleration (m/s²).</summary>
        public SpringVec3 Gravity;

        /// <summary>Multiplier applied to <see cref="Gravity"/> for material weight.</summary>
        public float GravityScale;

        /// <summary>Normal restitution on capsule/floor contact (0 = dead cloth slide, > 0 = elastic bounce).</summary>
        public float CollisionBounce;

        /// <summary>Tangential friction on capsule/floor contact (0..1).</summary>
        public float CollisionFriction;

        /// <summary>Per-segment cone angle limit relative to parent segment direction (degrees; 0 or >=179 disables).</summary>
        public float MaxBendAngleDeg;

        /// <summary>Collision sphere radius of each simulated bone node (m).</summary>
        public float NodeRadius;

        /// <summary>Single-frame root displacement above which the solver snaps cleanly to the new pose instead of stretching (m).</summary>
        public float TeleportDistance;

        /// <summary>Upper bound on integration deltaTime (s) for frame-spike stability.</summary>
        public float MaxDeltaTime;

        /// <summary>Maximum substep deltaTime (s) for frame-rate independence.</summary>
        public float MaxSubStep;

        /// <summary>Maximum per-step inertial displacement per node (m).</summary>
        public float MaxStepDisplacement;

        /// <summary>Number of PBD constraint relaxation iterations per step.</summary>
        public int ConstraintIterations;

        /// <summary>How strongly child nodes inherit root displacement (0 = heavy world-space inertia, 1 = light attached).</summary>
        public float RootInertiaFollow;

        public static SpringBoneConfig FromMaterial(SoftMaterialKind kind)
        {
            return FromSpec(SoftMaterialCatalog.For(kind));
        }

        public static SpringBoneConfig FromSpec(SoftMaterialSpec spec)
        {
            return new SpringBoneConfig
            {
                Drag = spec.AirDrag,
                InternalDamping = spec.InternalDamping,
                Stiffness = spec.RootBendingStiffness,
                Gravity = new SpringVec3(0f, -BodyMotion.Gravity, 0f),
                GravityScale = spec.GravityScale,
                CollisionBounce = spec.CollisionBounce,
                CollisionFriction = spec.CollisionFriction,
                MaxBendAngleDeg = spec.MaxBendAngleDeg,
                NodeRadius = 0.026f,
                TeleportDistance = 0.75f,
                MaxDeltaTime = 0.05f,
                MaxSubStep = 1f / 120f,
                MaxStepDisplacement = 0.35f,
                ConstraintIterations = 3,
                RootInertiaFollow = spec.RootInertiaFollow
            };
        }

        public static SpringBoneConfig DefaultCape => FromMaterial(SoftMaterialKind.HeavyCanvas);
    }

    /// <summary>
    /// Pure, engine-free damped Verlet + PBD spring-bone solver for capes and coat hems.
    /// Supports multi-chain lateral fabric cohesion, analytical capsule collision push-out, exact bone-length preservation,
    /// frame-rate independence, and teleport/pause safety.
    /// </summary>
    public sealed class SpringBoneSolver
    {
        private readonly SpringVec3[][] current;
        private readonly SpringVec3[][] previous;
        private readonly SpringVec3[][] startRest;
        private readonly SpringVec3[][] subRest;
        private readonly float[][] restLengths;
        private readonly SpringLink[] links;
        private float prevDt;

        public SpringBoneConfig Config { get; set; }
        public int ChainCount => current.Length;

        public SpringBoneSolver(SpringVec3[][] initialWorldNodes, SpringLink[] links, SpringBoneConfig config)
        {
            if (initialWorldNodes == null || initialWorldNodes.Length == 0)
            {
                throw new ArgumentException("At least one spring chain is required.", nameof(initialWorldNodes));
            }

            Config = config;
            this.links = links ?? Array.Empty<SpringLink>();

            int count = initialWorldNodes.Length;
            current = new SpringVec3[count][];
            previous = new SpringVec3[count][];
            startRest = new SpringVec3[count][];
            subRest = new SpringVec3[count][];
            restLengths = new float[count][];

            for (int c = 0; c < count; c++)
            {
                SpringVec3[] src = initialWorldNodes[c];
                if (src == null || src.Length < 2)
                {
                    throw new ArgumentException($"Chain {c} must contain at least 2 nodes (root + tip).", nameof(initialWorldNodes));
                }

                int n = src.Length;
                current[c] = new SpringVec3[n];
                previous[c] = new SpringVec3[n];
                startRest[c] = new SpringVec3[n];
                subRest[c] = new SpringVec3[n];
                restLengths[c] = new float[n];
                for (int i = 1; i < n; i++)
                {
                    restLengths[c][i] = SpringVec3.Distance(src[i], src[i - 1]);
                }
            }

            SnapToPose(initialWorldNodes);
        }

        public int NodeCount(int chain) => current[chain].Length;
        public SpringVec3 GetNode(int chain, int node) => current[chain][node];
        public float GetSegmentLength(int chain, int node) => restLengths[chain][node];

        /// <summary>Resets all simulated nodes and velocities to match <paramref name="poseWorldNodes"/>.</summary>
        public void SnapToPose(SpringVec3[][] poseWorldNodes)
        {
            for (int c = 0; c < current.Length; c++)
            {
                int n = current[c].Length;
                for (int i = 0; i < n; i++)
                {
                    current[c][i] = poseWorldNodes[c][i];
                    previous[c][i] = poseWorldNodes[c][i];
                }
            }

            prevDt = 0f;
        }

        /// <summary>Advances the simulation by <paramref name="dt"/> seconds using animated <paramref name="restWorldNodes"/> and analytical <paramref name="colliders"/>.</summary>
        public void Step(
            float dt,
            SpringVec3[][] restWorldNodes,
            SpringCapsule[] colliders,
            int colliderCount,
            float floorY,
            SpringVec3 externalAccel = default,
            SpringBox[] boxes = null,
            int boxCount = 0)
        {
            if (dt <= 1e-6f)
            {
                return;
            }

            float clampedDt = dt < Config.MaxDeltaTime ? dt : Config.MaxDeltaTime;

            if ((restWorldNodes[0][0] - current[0][0]).Length > Config.TeleportDistance)
            {
                SnapToPose(restWorldNodes);
                return;
            }

            float maxSub = Config.MaxSubStep > 1e-4f ? Config.MaxSubStep : 1f / 120f;
            int subSteps = Math.Max(1, (int)Math.Ceiling(clampedDt / maxSub));
            float stepDt = clampedDt / subSteps;

            if (subSteps == 1)
            {
                StepSub(stepDt, restWorldNodes, colliders, colliderCount, floorY, externalAccel, boxes, boxCount);
                return;
            }

            for (int c = 0; c < current.Length; c++)
            {
                SpringVec3 deltaRoot = current[c][0] - restWorldNodes[c][0];
                for (int i = 0; i < current[c].Length; i++)
                {
                    startRest[c][i] = restWorldNodes[c][i] + deltaRoot;
                }
            }

            for (int s = 0; s < subSteps; s++)
            {
                float t = (s + 1) / (float)subSteps;
                for (int c = 0; c < current.Length; c++)
                {
                    for (int i = 0; i < current[c].Length; i++)
                    {
                        subRest[c][i] = SpringVec3.Lerp(startRest[c][i], restWorldNodes[c][i], t);
                    }
                }

                StepSub(stepDt, subRest, colliders, colliderCount, floorY, externalAccel, boxes, boxCount);
            }
        }

        private void StepSub(
            float stepDt,
            SpringVec3[][] restWorldNodes,
            SpringCapsule[] colliders,
            int colliderCount,
            float floorY,
            SpringVec3 externalAccel,
            SpringBox[] boxes,
            int boxCount)
        {
            float dtRatio = prevDt > 1e-5f ? Clamp(stepDt / prevDt, 0.5f, 2.0f) : 1f;
            float airRet = (float)Math.Exp(-Math.Max(0f, Config.Drag) * stepDt);
            float intRet = (float)Math.Exp(-Math.Max(0f, Config.InternalDamping) * stepDt);
            float gScale = Config.GravityScale > 0f ? Config.GravityScale : 1f;
            SpringVec3 totalAccel = Config.Gravity * gScale + externalAccel;
            float dtSq = stepDt * stepDt;

            for (int c = 0; c < current.Length; c++)
            {
                int n = current[c].Length;
                SpringVec3 rootDisp = restWorldNodes[c][0] - current[c][0];
                previous[c][0] = current[c][0];
                current[c][0] = restWorldNodes[c][0];

                for (int i = 1; i < n; i++)
                {
                    SpringVec3 worldDisp = (current[c][i] - previous[c][i]) * dtRatio;
                    SpringVec3 relDisp = worldDisp - rootDisp;
                    SpringVec3 disp = rootDisp * airRet + relDisp * (airRet * intRet);
                    float dispLen = disp.Length;
                    if (dispLen > Config.MaxStepDisplacement && dispLen > 1e-7f)
                    {
                        disp = disp * (Config.MaxStepDisplacement / dispLen);
                    }

                    previous[c][i] = current[c][i];

                    float depth01 = n > 2 ? (float)(i - 1) / (n - 2) : 0f;
                    float invDepth = 1f - depth01;
                    float localStiff = Math.Max(0f, Config.Stiffness * invDepth * invDepth);
                    SpringVec3 restVec = restWorldNodes[c][i] - restWorldNodes[c][i - 1];
                    SpringVec3 stiffTarget = current[c][i - 1] + restVec;
                    SpringVec3 springAccel = (stiffTarget - current[c][i]) * localStiff;

                    current[c][i] = current[c][i] + disp + (totalAccel + springAccel) * dtSq;
                }
            }

            int iterations = Math.Max(1, Config.ConstraintIterations);
            for (int iter = 0; iter < iterations; iter++)
            {
                ApplyLinks();
                ApplyCollisions(colliders, colliderCount, boxes, boxCount, floorY);
                ApplySegmentLengths(restWorldNodes);
            }

            // Final length + anti-clip pass so nodes never get pulled back into torso/pelvis capsules.
            ApplySegmentLengths(restWorldNodes);
            ApplyCollisions(colliders, colliderCount, boxes, boxCount, floorY);

            prevDt = stepDt;
        }

        private void ApplyLinks()
        {
            for (int l = 0; l < links.Length; l++)
            {
                ref readonly SpringLink link = ref links[l];
                if (link.NodeA < 1 || link.NodeB < 1)
                {
                    continue;
                }

                SpringVec3 pA = current[link.ChainA][link.NodeA];
                SpringVec3 pB = current[link.ChainB][link.NodeB];
                SpringVec3 delta = pB - pA;
                float d = delta.Length;
                if (d <= 1e-6f)
                {
                    continue;
                }

                float minD = link.RestDistance * link.MinRatio;
                float maxD = link.RestDistance * link.MaxRatio;
                float targetD = Clamp(d, minD, maxD);
                if (Math.Abs(targetD - d) <= 1e-6f)
                {
                    continue;
                }

                SpringVec3 corr = delta * (0.5f * (d - targetD) / d);
                current[link.ChainA][link.NodeA] = pA + corr;
                current[link.ChainB][link.NodeB] = pB - corr;
            }
        }

        private void ApplyCollisions(SpringCapsule[] colliders, int colliderCount, SpringBox[] boxes, int boxCount, float floorY)
        {
            float minY = floorY + Config.NodeRadius;
            float bounce = Clamp(Config.CollisionBounce, 0f, 0.9f);
            float keepTangent = 1f - Clamp(Config.CollisionFriction, 0f, 1f);

            for (int c = 0; c < current.Length; c++)
            {
                int n = current[c].Length;
                for (int i = 1; i < n; i++)
                {
                    SpringVec3 before = current[c][i];
                    SpringVec3 prev = previous[c][i];
                    SpringVec3 p = before;
                    if (p.Y < minY)
                    {
                        p = new SpringVec3(p.X, minY, p.Z);
                    }

                    if (colliders != null)
                    {
                        for (int k = 0; k < colliderCount; k++)
                        {
                            p = SpringCapsule.PushOut(p, Config.NodeRadius, in colliders[k]);
                        }
                    }

                    if (boxes != null)
                    {
                        for (int b = 0; b < boxCount; b++)
                        {
                            p = SpringBox.PushOut(p, Config.NodeRadius, in boxes[b]);
                        }
                    }

                    SpringVec3 push = p - before;
                    if (push.LengthSq > 1e-10f)
                    {
                        SpringVec3 normal = push.Normalized;
                        SpringVec3 vIn = before - prev;
                        float vn = SpringVec3.Dot(vIn, normal);
                        SpringVec3 vTangent = vIn - normal * vn;
                        SpringVec3 vOut = vTangent * keepTangent
                                          + (vn < 0f ? normal * (-vn * bounce) : new SpringVec3(0f, 0f, 0f));
                        current[c][i] = p;
                        previous[c][i] = p - vOut;
                    }
                    else
                    {
                        current[c][i] = p;
                    }
                }
            }
        }

        private void ApplySegmentLengths(SpringVec3[][] restWorldNodes)
        {
            bool useCone = Config.MaxBendAngleDeg > 0f && Config.MaxBendAngleDeg < 179f;
            float maxRad = Config.MaxBendAngleDeg * (float)(Math.PI / 180.0);
            float cosMax = useCone ? (float)Math.Cos(maxRad) : -1f;
            float sinMax = useCone ? (float)Math.Sin(maxRad) : 0f;

            for (int c = 0; c < current.Length; c++)
            {
                int n = current[c].Length;
                for (int i = 1; i < n; i++)
                {
                    SpringVec3 seg = current[c][i] - current[c][i - 1];
                    SpringVec3 dir = seg.Length > 1e-6f
                        ? seg.Normalized
                        : (restWorldNodes[c][i] - restWorldNodes[c][i - 1]).Normalized;

                    if (useCone)
                    {
                        SpringVec3 refDir = i == 1
                            ? (restWorldNodes[c][1] - restWorldNodes[c][0]).Normalized
                            : (current[c][i - 1] - current[c][i - 2]).Normalized;
                        float cosAngle = SpringVec3.Dot(dir, refDir);
                        if (cosAngle < cosMax && refDir.LengthSq > 0.5f)
                        {
                            SpringVec3 perp = dir - refDir * cosAngle;
                            if (perp.Length > 1e-6f)
                            {
                                dir = (refDir * cosMax + perp.Normalized * sinMax).Normalized;
                            }
                            else
                            {
                                dir = refDir;
                            }
                        }
                    }

                    current[c][i] = current[c][i - 1] + dir * restLengths[c][i];
                }
            }
        }

        private static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);
    }
}

using System;

namespace HideNSeek.Core
{
    public enum ActiveSoftMode
    {
        Passive,
        WhipCrack,
        TentacleSlither,
        TentacleReach
    }

    /// <summary>
    /// Pure, engine-free active + passive soft-body chain solver for whips (traveling lash wave)
    /// and tentacles (organic S-wave slither and damped FABRIK reach) with exact bone-length preservation.
    /// </summary>
    public sealed class ActiveSoftChainSolver
    {
        private readonly SpringVec3[] current;
        private readonly SpringVec3[] previous;
        private readonly SpringVec3[] startRest;
        private readonly SpringVec3[] subRest;
        private readonly SpringVec3[] activeTarget;
        private readonly SpringVec3[] fabrik;
        private readonly float[] restLengths;

        private float prevDt;
        private float elapsedTime;

        // Whip crack state
        private bool crackActive;
        private float crackTimer;
        private float crackDuration;
        private float crackAmplitude;
        private SpringVec3 crackForward;
        private SpringVec3 crackUp;
        private SpringVec3 crackSide;

        // Tentacle slither state
        private bool slitherEnabled;
        private float slitherAmplitude = 0.16f;
        private float slitherFrequency = 3.2f;
        private float slitherWaveCount = 1.6f;
        private float slitherPhaseOffset;

        // Tentacle reach state
        private SpringVec3? reachTarget;
        private float reachStrength = 0.85f;
        private float reachWrapRadius;
        private float reachWrapDirection = 1f;

        public SpringBoneConfig Config { get; set; }
        public int NodeCount => current.Length;
        public float TotalLength { get; }
        public ActiveSoftMode Mode { get; private set; } = ActiveSoftMode.Passive;
        public float CurrentTipSpeed { get; private set; }
        public float PeakTipSpeed { get; private set; }

        public ActiveSoftChainSolver(SpringVec3[] initialWorldNodes, SpringBoneConfig config)
        {
            if (initialWorldNodes == null || initialWorldNodes.Length < 2)
            {
                throw new ArgumentException("At least 2 nodes (root + tip) are required.", nameof(initialWorldNodes));
            }

            Config = config;
            int n = initialWorldNodes.Length;
            current = new SpringVec3[n];
            previous = new SpringVec3[n];
            startRest = new SpringVec3[n];
            subRest = new SpringVec3[n];
            activeTarget = new SpringVec3[n];
            fabrik = new SpringVec3[n];
            restLengths = new float[n];

            float total = 0f;
            for (int i = 1; i < n; i++)
            {
                restLengths[i] = SpringVec3.Distance(initialWorldNodes[i], initialWorldNodes[i - 1]);
                total += restLengths[i];
            }

            TotalLength = total;
            SnapToPose(initialWorldNodes);
        }

        public SpringVec3 GetNode(int index) => current[index];
        public float GetSegmentLength(int index) => restLengths[index];

        public void SnapToPose(SpringVec3[] poseWorldNodes)
        {
            for (int i = 0; i < current.Length; i++)
            {
                current[i] = poseWorldNodes[i];
                previous[i] = poseWorldNodes[i];
            }

            prevDt = 0f;
            CurrentTipSpeed = 0f;
        }

        public void TriggerWhipCrack(
            SpringVec3 forward,
            SpringVec3 up,
            SpringVec3 side,
            float duration = 0.65f,
            float amplitude = 0.42f)
        {
            crackForward = forward.LengthSq > 1e-6f ? forward.Normalized : new SpringVec3(0f, 0f, 1f);
            crackUp = up.LengthSq > 1e-6f ? up.Normalized : new SpringVec3(0f, 1f, 0f);
            crackSide = side.LengthSq > 1e-6f
                ? side.Normalized
                : SpringVec3.Cross(crackUp, crackForward).Normalized;
            crackDuration = duration > 0.1f ? duration : 0.65f;
            crackAmplitude = amplitude;
            crackTimer = 0f;
            crackActive = true;
            PeakTipSpeed = 0f;
            Mode = ActiveSoftMode.WhipCrack;
        }

        public void SetSlither(bool enabled, float amplitude = 0.16f, float frequency = 3.2f, float waveCount = 1.6f, float phaseOffset = 0f)
        {
            slitherEnabled = enabled;
            slitherAmplitude = amplitude;
            slitherFrequency = frequency;
            slitherWaveCount = waveCount;
            slitherPhaseOffset = phaseOffset;
            UpdateMode();
        }

        public void SetReachTarget(SpringVec3? worldTarget, float strength = 0.85f, float wrapRadius = 0f, float wrapDirection = 1f)
        {
            reachTarget = worldTarget;
            reachStrength = Clamp01(strength);
            reachWrapRadius = wrapRadius > 0f ? wrapRadius : 0f;
            reachWrapDirection = wrapDirection >= 0f ? 1f : -1f;
            UpdateMode();
        }

        private void UpdateMode()
        {
            if (crackActive)
            {
                Mode = ActiveSoftMode.WhipCrack;
            }
            else if (reachTarget.HasValue)
            {
                Mode = ActiveSoftMode.TentacleReach;
            }
            else if (slitherEnabled)
            {
                Mode = ActiveSoftMode.TentacleSlither;
            }
            else
            {
                Mode = ActiveSoftMode.Passive;
            }
        }

        public void Step(
            float dt,
            SpringVec3[] restWorldNodes,
            SpringVec3 rootForward,
            SpringVec3 rootUp,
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
            if ((restWorldNodes[0] - current[0]).Length > Config.TeleportDistance)
            {
                SnapToPose(restWorldNodes);
                return;
            }

            float maxSub = Config.MaxSubStep > 1e-4f ? Config.MaxSubStep : 1f / 120f;
            int subSteps = Math.Max(1, (int)Math.Ceiling(clampedDt / maxSub));
            float stepDt = clampedDt / subSteps;

            if (subSteps == 1)
            {
                StepSub(stepDt, restWorldNodes, rootForward, rootUp, colliders, colliderCount, floorY, externalAccel, boxes, boxCount);
                return;
            }

            SpringVec3 deltaRoot = current[0] - restWorldNodes[0];
            for (int i = 0; i < current.Length; i++)
            {
                startRest[i] = restWorldNodes[i] + deltaRoot;
            }

            for (int s = 0; s < subSteps; s++)
            {
                float t = (s + 1) / (float)subSteps;
                for (int i = 0; i < current.Length; i++)
                {
                    subRest[i] = SpringVec3.Lerp(startRest[i], restWorldNodes[i], t);
                }

                StepSub(stepDt, subRest, rootForward, rootUp, colliders, colliderCount, floorY, externalAccel, boxes, boxCount);
            }
        }

        private void StepSub(
            float stepDt,
            SpringVec3[] restNodes,
            SpringVec3 rootForward,
            SpringVec3 rootUp,
            SpringCapsule[] colliders,
            int colliderCount,
            float floorY,
            SpringVec3 externalAccel,
            SpringBox[] boxes,
            int boxCount)
        {
            elapsedTime += stepDt;
            if (crackActive)
            {
                crackTimer += stepDt;
                if (crackTimer >= crackDuration)
                {
                    crackActive = false;
                    UpdateMode();
                }
            }

            int n = current.Length;
            float dtRatio = prevDt > 1e-5f ? Clamp(stepDt / prevDt, 0.5f, 2.0f) : 1f;
            float airRet = (float)Math.Exp(-Math.Max(0f, Config.Drag) * stepDt);
            float intRet = (float)Math.Exp(-Math.Max(0f, Config.InternalDamping) * stepDt);
            float gScale = Config.GravityScale > 0f ? Config.GravityScale : 1f;
            SpringVec3 gravityAccel = Config.Gravity * gScale;
            float dtSq = stepDt * stepDt;

            float activeStrength = ComputeActivePose(restNodes, rootForward, rootUp);

            SpringVec3 rootDisp = restNodes[0] - current[0];
            previous[0] = current[0];
            current[0] = restNodes[0];

            float follow = Clamp01(Config.RootInertiaFollow);
            for (int i = 1; i < n; i++)
            {
                SpringVec3 worldDisp = (current[i] - previous[i]) * dtRatio;
                SpringVec3 rootPart = rootDisp * (airRet * follow);
                SpringVec3 relPart = (worldDisp - rootDisp * follow) * (airRet * intRet);
                SpringVec3 disp = rootPart + relPart;

                float dispLen = disp.Length;
                if (dispLen > Config.MaxStepDisplacement && dispLen > 1e-7f)
                {
                    disp = disp * (Config.MaxStepDisplacement / dispLen);
                }

                previous[i] = current[i];

                float depth01 = n > 2 ? (float)(i - 1) / (n - 2) : 0f;
                float invDepth = 1f - depth01;
                float passiveStiff = Math.Max(0f, Config.Stiffness * invDepth * invDepth);

                SpringVec3 passiveTarget = current[i - 1] + (restNodes[i] - restNodes[i - 1]);
                SpringVec3 passiveAccel = (passiveTarget - current[i]) * passiveStiff;

                SpringVec3 activeAccel = default;
                if (activeStrength > 1e-4f)
                {
                    activeAccel = (activeTarget[i] - current[i]) * activeStrength;
                }

                float windMassFactor = gScale > 1f ? 1f / (gScale * gScale) : 1f;
                current[i] = current[i] + disp + (gravityAccel + externalAccel * windMassFactor + passiveAccel + activeAccel) * dtSq;
            }

            int iterations = Math.Max(1, Config.ConstraintIterations);
            for (int iter = 0; iter < iterations; iter++)
            {
                if (reachTarget.HasValue && !crackActive)
                {
                    ApplyFabrikReach(reachTarget.Value, reachStrength * (0.45f / iterations));
                }

                ApplyCollisions(colliders, colliderCount, boxes, boxCount, floorY);
                RelaxSegmentLengths(restNodes);
            }

            ApplySegmentLengths(restNodes);
            ApplyCollisions(colliders, colliderCount, boxes, boxCount, floorY);
            ApplySegmentLengths(restNodes);
            ApplyCollisions(colliders, colliderCount, boxes, boxCount, floorY);

            SpringVec3 tipDelta = current[n - 1] - previous[n - 1];
            CurrentTipSpeed = tipDelta.Length / stepDt;
            if (CurrentTipSpeed > PeakTipSpeed)
            {
                PeakTipSpeed = CurrentTipSpeed;
            }

            prevDt = stepDt;
        }

        private float ComputeActivePose(SpringVec3[] restNodes, SpringVec3 rootForward, SpringVec3 rootUp)
        {
            int n = current.Length;
            activeTarget[0] = restNodes[0];

            if (crackActive)
            {
                float p = Clamp01(crackTimer / crackDuration);
                if (p < 0.25f)
                {
                    // Wind-up: curl back & up
                    float w = p / 0.25f;
                    SpringVec3 dir = (crackForward * -0.5f + crackUp * 0.65f + crackSide * 0.45f).Normalized;
                    for (int i = 1; i < n; i++)
                    {
                        float s = i / (float)(n - 1);
                        SpringVec3 baseDir = (restNodes[i] - restNodes[i - 1]).Normalized;
                        SpringVec3 blended = SpringVec3.Lerp(baseDir, dir, w * (0.4f + 0.6f * s)).Normalized;
                        activeTarget[i] = activeTarget[i - 1] + blended * restLengths[i];
                    }

                    return 95f;
                }

                if (p <= 0.65f)
                {
                    // Traveling lash wave sweeping root (0) -> tip (1)
                    float sFront = (p - 0.25f) / 0.40f;
                    for (int i = 1; i < n; i++)
                    {
                        float s = i / (float)(n - 1);
                        float distFromFront = s - sFront;
                        float wave = 0f;
                        if (Math.Abs(distFromFront) < 0.35f)
                        {
                            float u = (distFromFront + 0.35f) / 0.70f;
                            wave = (float)Math.Sin(Math.PI * u) * crackAmplitude * (0.4f + 0.6f * s);
                        }

                        SpringVec3 along = crackForward * restLengths[i];
                        SpringVec3 lateral = crackUp * (wave * 0.45f) + crackSide * (wave * 0.85f);
                        SpringVec3 seg = (along + lateral).Normalized * restLengths[i];
                        activeTarget[i] = activeTarget[i - 1] + seg;
                    }

                    return 190f;
                }

                // Follow-through: release active pull smoothly back to passive physics
                float fade = 1f - (p - 0.65f) / 0.35f;
                for (int i = 1; i < n; i++)
                {
                    activeTarget[i] = activeTarget[i - 1] + crackForward * restLengths[i];
                }

                return Math.Max(0f, fade * 30f);
            }

            if (slitherEnabled)
            {
                SpringVec3 fwd = rootForward.LengthSq > 1e-6f ? rootForward.Normalized : new SpringVec3(0f, 0f, 1f);
                SpringVec3 up = rootUp.LengthSq > 1e-6f ? rootUp.Normalized : new SpringVec3(0f, 1f, 0f);
                SpringVec3 side = SpringVec3.Cross(up, fwd).Normalized;

                for (int i = 1; i < n; i++)
                {
                    float s = i / (float)(n - 1);
                    float phase = slitherWaveCount * 2f * (float)Math.PI * s - slitherFrequency * 2f * (float)Math.PI * elapsedTime + slitherPhaseOffset;
                    float amp = slitherAmplitude * (0.15f + 0.85f * s);
                    SpringVec3 restDir = (restNodes[i] - restNodes[i - 1]).Normalized;
                    SpringVec3 waveOffset = side * ((float)Math.Sin(phase) * amp) + up * ((float)Math.Cos(phase * 0.85f) * amp * 0.55f);
                    SpringVec3 segDir = (restDir * restLengths[i] + waveOffset * 0.85f).Normalized;
                    activeTarget[i] = activeTarget[i - 1] + segDir * restLengths[i];
                }

                return 160f;
            }

            return 0f;
        }

        private void ApplyFabrikReach(SpringVec3 target, float blend)
        {
            int n = current.Length;
            for (int i = 0; i < n; i++)
            {
                fabrik[i] = current[i];
            }

            if (reachWrapRadius <= 1e-4f || n < 5)
            {
                RunFabrikSubchain(0, n - 1, target);
                for (int i = 1; i < n; i++)
                {
                    current[i] = SpringVec3.Lerp(current[i], fabrik[i], blend);
                }

                return;
            }

            float surfaceR = reachWrapRadius + Config.NodeRadius;
            SpringVec3 toTarget = target - current[0];
            SpringVec3 approach = toTarget.LengthSq > 1e-6f ? toTarget.Normalized : new SpringVec3(0f, 0f, -1f);
            SpringVec3 refUp = Math.Abs(approach.Y) < 0.92f ? new SpringVec3(0f, 1f, 0f) : new SpringVec3(1f, 0f, 0f);
            SpringVec3 side = SpringVec3.Cross(refUp, approach).Normalized;
            SpringVec3 wrapAxis = (SpringVec3.Cross(approach, side).Normalized + side * (0.25f * reachWrapDirection)).Normalized;
            SpringVec3 tangent = SpringVec3.Cross(wrapAxis, approach).Normalized * reachWrapDirection;
            SpringVec3 radial0 = ((approach * -0.78f) + (tangent * -0.62f)).Normalized;
            SpringVec3 tangent0 = SpringVec3.Cross(wrapAxis, radial0).Normalized * reachWrapDirection;
            SpringVec3 entryPoint = target + radial0 * surfaceR;

            float entryDist = SpringVec3.Distance(current[0], entryPoint);
            if (entryDist >= TotalLength * 0.96f)
            {
                RunFabrikSubchain(0, n - 1, entryPoint);
                for (int i = 1; i < n; i++)
                {
                    current[i] = SpringVec3.Lerp(current[i], fabrik[i], blend);
                }

                return;
            }

            int wrapStart = n - 3;
            float accum = 0f;
            for (int i = 1; i < n; i++)
            {
                accum += restLengths[i];
                if (accum >= entryDist * 0.92f)
                {
                    wrapStart = i;
                    break;
                }
            }

            if (wrapStart < 2)
            {
                wrapStart = 2;
            }

            if (wrapStart > n - 3)
            {
                wrapStart = n - 3;
            }

            RunFabrikSubchain(0, wrapStart, entryPoint);

            float theta = 0f;
            float safeR = Math.Max(0.08f, surfaceR);
            for (int i = wrapStart + 1; i < n; i++)
            {
                theta = Math.Min(5.0f, theta + restLengths[i] / safeR);
                SpringVec3 radial = radial0 * (float)Math.Cos(theta) + tangent0 * (float)Math.Sin(theta);
                SpringVec3 helixPitch = wrapAxis * (0.06f * reachWrapDirection * (theta / 3.14159265f));
                float pulse = 1f + 0.04f * (float)Math.Sin(elapsedTime * 3.5f + theta);
                fabrik[i] = target + radial * (surfaceR * pulse) + helixPitch;
            }

            float distalBlend = Clamp01(blend * 1.6f);
            for (int i = 1; i < n; i++)
            {
                SpringVec3 blended = SpringVec3.Lerp(current[i], fabrik[i], i >= wrapStart ? distalBlend : blend);
                SpringVec3 offset = blended - target;
                float dist = offset.Length;
                if (dist < surfaceR * 0.96f && dist > 1e-5f)
                {
                    blended = target + offset * (surfaceR / dist);
                }

                current[i] = blended;
            }
        }

        private void RunFabrikSubchain(int startIdx, int endIdx, SpringVec3 target)
        {
            fabrik[endIdx] = target;
            for (int i = endIdx - 1; i >= startIdx + 1; i--)
            {
                SpringVec3 dir = (fabrik[i] - fabrik[i + 1]).Normalized;
                if (dir.LengthSq < 0.5f)
                {
                    dir = new SpringVec3(0f, 1f, 0f);
                }

                fabrik[i] = fabrik[i + 1] + dir * restLengths[i + 1];
            }

            fabrik[startIdx] = current[startIdx];
            for (int i = startIdx + 1; i <= endIdx; i++)
            {
                SpringVec3 dir = (fabrik[i] - fabrik[i - 1]).Normalized;
                if (dir.LengthSq < 0.5f)
                {
                    dir = new SpringVec3(0f, 0f, 1f);
                }

                fabrik[i] = fabrik[i - 1] + dir * restLengths[i];
            }
        }

        private void ApplyCollisions(SpringCapsule[] colliders, int colliderCount, SpringBox[] boxes, int boxCount, float floorY)
        {
            float minY = floorY + Config.NodeRadius;
            float bounce = Clamp(Config.CollisionBounce, 0f, 0.9f);
            float keepTangent = 1f - Clamp(Config.CollisionFriction, 0f, 1f);

            for (int i = 1; i < current.Length; i++)
            {
                SpringVec3 before = current[i];
                SpringVec3 prev = previous[i];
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
                    current[i] = p;
                    previous[i] = p - vOut;
                }
                else
                {
                    current[i] = p;
                }
            }
        }

        private void RelaxSegmentLengths(SpringVec3[] restNodes)
        {
            for (int i = 1; i < current.Length; i++)
            {
                SpringVec3 seg = current[i] - current[i - 1];
                float len = seg.Length;
                SpringVec3 dir = len > 1e-6f
                    ? seg * (1f / len)
                    : (restNodes[i] - restNodes[i - 1]).Normalized;
                float diff = len - restLengths[i];
                if (i == 1)
                {
                    current[1] = current[0] + dir * restLengths[1];
                }
                else
                {
                    SpringVec3 corr = dir * (diff * 0.5f);
                    current[i - 1] = current[i - 1] + corr;
                    current[i] = current[i] - corr;
                }
            }
        }

        private void ApplySegmentLengths(SpringVec3[] restNodes)
        {
            for (int i = 1; i < current.Length; i++)
            {
                SpringVec3 seg = current[i] - current[i - 1];
                SpringVec3 dir = seg.Length > 1e-6f
                    ? seg.Normalized
                    : (restNodes[i] - restNodes[i - 1]).Normalized;
                current[i] = current[i - 1] + dir * restLengths[i];
            }
        }

        private static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);
        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }
}

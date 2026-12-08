using System;
using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Character-agnostic coordinator for multi-tentacle clusters.
    /// Keeps idle tentacles slithering out-of-phase while peeling off the closest members
    /// to reach toward and alternatingly whip-crack at a target.
    /// </summary>
    [DefaultExecutionOrder(10050)]
    public sealed class SoftTentacleClusterController : MonoBehaviour
    {
        public Transform Target;
        public bool AllowStrikes = true;
        public float SlitherAmplitude = 0.18f;

        [Header("Cluster Behavior Config")]
        public float ReachRangeMeters = 2.6f;
        public float StrikeRangeMeters = 2.0f;
        public int MaxSimultaneousReachers = 2;
        public float StrikeCooldownSeconds = 1.4f;
        public float PerTentacleStrikeCooldownSeconds = 3.0f;
        public float StrikeDurationSeconds = 0.65f;
        public float HitRadiusMeters = 0.35f;
        public float ReachStrength = 0.88f;
        public float TargetWrapRadius = 0.18f;

        public event Action<int, Vector3> OnTentacleStrikeTriggered;
        public event Action<int, Vector3> OnTentacleStrikeHit;

        public SoftTentacleClusterLogic Logic { get; private set; }
        public IReadOnlyList<ActiveSoftChain> BoundChains => chains;

        private readonly List<ActiveSoftChain> chains = new List<ActiveSoftChain>();
        private float[] slitherFreqs = Array.Empty<float>();
        private float[] slitherPhases = Array.Empty<float>();
        private SpringVec3[] rootBuf = Array.Empty<SpringVec3>();
        private SpringVec3[] tipBuf = Array.Empty<SpringVec3>();
        private Vector3? manualTargetPos;

        public void SetTargetPosition(Vector3? worldPos)
        {
            manualTargetPos = worldPos;
        }

        public void BindChains(
            IReadOnlyList<ActiveSoftChain> activeChains,
            float[] slitherFrequencies = null,
            float[] slitherPhases = null)
        {
            chains.Clear();
            if (activeChains != null)
            {
                for (int i = 0; i < activeChains.Count; i++)
                {
                    if (activeChains[i] != null)
                    {
                        chains.Add(activeChains[i]);
                    }
                }
            }

            int n = chains.Count;
            slitherFreqs = new float[n];
            this.slitherPhases = new float[n];
            rootBuf = new SpringVec3[n];
            tipBuf = new SpringVec3[n];

            for (int i = 0; i < n; i++)
            {
                slitherFreqs[i] = slitherFrequencies != null && i < slitherFrequencies.Length
                    ? slitherFrequencies[i]
                    : 2.0f + 0.5f * (n > 1 ? i / (float)(n - 1) : 0f);
                this.slitherPhases[i] = slitherPhases != null && i < slitherPhases.Length
                    ? slitherPhases[i]
                    : (n > 0 ? i * (2f * Mathf.PI / n) : 0f);
            }

            Logic = new SoftTentacleClusterLogic(n, BuildConfig());
        }

        public void BindFromRig(SoftAttachmentRig rig)
        {
            if (rig == null)
            {
                BindChains(null);
                return;
            }

            var matching = new List<ActiveSoftChain>();
            IReadOnlyList<ActiveSoftChain> all = rig.MountedChains;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] != null && all[i].gameObject.name.IndexOf("Tentacle", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    matching.Add(all[i]);
                }
            }

            BindChains(matching.Count > 0 ? matching : all);
        }

        private void LateUpdate()
        {
            if (Logic == null || chains.Count == 0)
            {
                return;
            }

            if (GrayboxGame.Instance != null && !GrayboxGame.Instance.IsSimulationRunning)
            {
                return;
            }

            Logic.Config = BuildConfig();

            for (int i = 0; i < chains.Count; i++)
            {
                ActiveSoftChain c = chains[i];
                if (c == null)
                {
                    continue;
                }

                Vector3 rootPos = c.transform.position;
                Vector3 tipPos = c.TipWorldPosition;
                rootBuf[i] = new SpringVec3(rootPos.x, rootPos.y, rootPos.z);
                tipBuf[i] = new SpringVec3(tipPos.x, tipPos.y, tipPos.z);
            }

            Vector3? targetPos = manualTargetPos ?? (Target != null ? Target.position : (Vector3?)null);
            SpringVec3? coreTarget = targetPos.HasValue
                ? new SpringVec3(targetPos.Value.x, targetPos.Value.y, targetPos.Value.z)
                : (SpringVec3?)null;

            Logic.Step(Time.deltaTime, rootBuf, tipBuf, coreTarget, AllowStrikes);

            for (int i = 0; i < chains.Count; i++)
            {
                ActiveSoftChain c = chains[i];
                if (c == null)
                {
                    continue;
                }

                TentacleMemberState s = Logic.GetState(i);
                if (s.JustTriggeredStrike && targetPos.HasValue)
                {
                    c.SetReachTarget(null);
                    Vector3 dir = targetPos.Value - c.transform.position;
                    c.TriggerWhipCrack(
                        dir.sqrMagnitude > 1e-4f ? dir.normalized : c.transform.forward,
                        Vector3.up,
                        StrikeDurationSeconds,
                        0.46f);
                    OnTentacleStrikeTriggered?.Invoke(i, targetPos.Value);
                }
                else if (s.Role == TentacleRole.ReachTrack)
                {
                    float wrapDir = (i % 2 == 0) ? 1f : -1f;
                    c.SetReachTarget(
                        new Vector3(s.AssignedTarget.X, s.AssignedTarget.Y, s.AssignedTarget.Z),
                        ReachStrength,
                        TargetWrapRadius,
                        wrapDir);
                }
                else if (s.Role == TentacleRole.IdleSlither)
                {
                    c.SetReachTarget(null);
                    if (c.Solver != null && c.Solver.Mode != ActiveSoftMode.TentacleSlither)
                    {
                        c.SetTentacleSlither(true, SlitherAmplitude, slitherFreqs[i], 1.6f, slitherPhases[i]);
                    }
                }

                if (s.JustHitTarget)
                {
                    OnTentacleStrikeHit?.Invoke(i, c.TipWorldPosition);
                }
            }
        }

        private TentacleClusterConfig BuildConfig() => new TentacleClusterConfig
        {
            ReachRangeMeters = ReachRangeMeters,
            StrikeRangeMeters = StrikeRangeMeters,
            MaxSimultaneousReachers = MaxSimultaneousReachers,
            StrikeCooldownSeconds = StrikeCooldownSeconds,
            PerTentacleStrikeCooldownSeconds = PerTentacleStrikeCooldownSeconds,
            StrikeDurationSeconds = StrikeDurationSeconds,
            HitRadiusMeters = HitRadiusMeters,
            ReachStrength = ReachStrength
        };
    }
}

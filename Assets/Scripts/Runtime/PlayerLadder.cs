using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    public enum LadderState
    {
        None = 0,
        Mounting = 1,
        Climbing = 2,
        ClimbingTop = 3
    }

    /// <summary>
    /// Handles Plan E-1 / Module A vertical ladder climbing: smooth 0.22s mount alignment,
    /// vertical-displacement-driven climb cycle, rung micro-sway &amp; audio/noise feedback,
    /// constrained look-around, smooth 0.45s ClimbTop or vent handoff, and EmergencyDrop.
    /// </summary>
    public sealed class PlayerLadder : MonoBehaviour
    {
        private PlayerController controller;
        private float currentHeight;
        private bool wasGravity = true;

        private float mountElapsed;
        private Vector3 mountStartPos;
        private float mountStartYaw;
        private float ladderFacingYaw;

        private float climbTopElapsed;
        private Vector3 climbTopStartPos;
        private Vector3 climbTopEndPos;

        private int lastRungIndex = -1;
        private bool trackingEmergencyDrop;
        private float emergencyDropStartY;

        public LadderState State { get; private set; }
        public bool IsOnLadder { get; private set; }
        public bool IsMounting => State == LadderState.Mounting;
        public bool IsClimbingTop => State == LadderState.ClimbingTop;
        public LadderVolume CurrentLadder { get; private set; }
        public float CurrentNoiseLevel { get; private set; } = 0.05f;

        /// <summary>Normalized climb cycle phase driven by vertical displacement (1.0 = 2 rungs).</summary>
        public float ClimbCyclePhase { get; private set; }

        /// <summary>Animator LadderRate: signed vertical speed / NormalSpeed, 0 when stationary on rung.</summary>
        public float ClimbRate { get; private set; }

        /// <summary>Horizontal look offset relative to the ladder normal, clamped to ±115°.</summary>
        public float LookYawOffset { get; private set; }

        /// <summary>Alternating rung micro-sway roll (±1.4°), read by <see cref="PlayerCameraBob"/>.</summary>
        public float SwayRoll { get; private set; }

        /// <summary>Alternating rung vertical micro-bob (±0.035m), read by <see cref="PlayerCameraBob"/>.</summary>
        public float SwayBobY { get; private set; }

        /// <summary>Incremented each time a ClimbTop step-out starts so <see cref="PlayerBodyView"/> fires LadderTopOut.</summary>
        public int TopOutCount { get; private set; }

        /// <summary>True after an EmergencyDrop until the player touches the ground.</summary>
        public bool TrackingEmergencyDrop => trackingEmergencyDrop;

        private void Awake()
        {
            controller = GetComponent<PlayerController>();
        }

        public LadderVolume FindNearest(float maxDistance = 1.35f)
        {
            if (controller == null)
            {
                return null;
            }

            Vector3 feet = controller.PhysicalPosition;
            LadderVolume best = null;
            float bestDistSq = maxDistance * maxDistance;

            for (int i = 0; i < LadderVolume.All.Count; i++)
            {
                LadderVolume ladder = LadderVolume.All[i];
                if (ladder == null || !ladder.isActiveAndEnabled)
                {
                    continue;
                }

                Vector3 bottom = ladder.BottomWorld;
                float dy = feet.y - bottom.y;
                if (dy < -0.5f || dy > (ladder.Spec.TopY - ladder.Spec.BottomY) + 0.5f)
                {
                    continue;
                }

                float dx = feet.x - bottom.x;
                float dz = feet.z - bottom.z;
                float dSq = dx * dx + dz * dz;
                if (dSq <= bestDistSq)
                {
                    bestDistSq = dSq;
                    best = ladder;
                }
            }

            return best;
        }

        public bool TryMountNearest(float maxDistance = 1.35f)
        {
            if (IsOnLadder || controller == null || controller.Rigid == null)
            {
                return false;
            }

            LadderVolume best = FindNearest(maxDistance);
            if (best == null)
            {
                return false;
            }

            Vector3 feet = controller.PhysicalPosition;
            CurrentLadder = best;
            IsOnLadder = true;
            State = LadderState.Mounting;

            float maxH = Mathf.Max(0.1f, best.Spec.TopY - best.Spec.BottomY);
            currentHeight = Mathf.Clamp(feet.y - best.BottomWorld.y, 0f, maxH);
            lastRungIndex = Mathf.FloorToInt(currentHeight / LadderRules.RungSpacing);

            mountElapsed = 0f;
            mountStartPos = feet;
            mountStartYaw = controller.transform.eulerAngles.y;

            Vector3 faceDir = best.FacingForward;
            faceDir.y = 0f;
            ladderFacingYaw = faceDir.sqrMagnitude > 1e-4f
                ? Quaternion.LookRotation(faceDir.normalized, Vector3.up).eulerAngles.y
                : mountStartYaw;

            LookYawOffset = 0f;
            ClimbRate = 0f;
            SwayRoll = 0f;
            SwayBobY = 0f;
            trackingEmergencyDrop = false;

            wasGravity = controller.Rigid.useGravity;
            controller.Rigid.useGravity = false;
            controller.Rigid.linearVelocity = Vector3.zero;
            CurrentNoiseLevel = 0.05f;

            // Subtle metal grip sound on mount
            if (GrayboxAudio.Instance != null)
            {
                GrayboxAudio.Instance.PlayFootstep(false, SurfaceKind.MetalGrating);
            }

            return true;
        }

        /// <summary>Applies horizontal look delta while on ladder, clamped to ±115° from ladder facing.</summary>
        public void ApplyLookYaw(float deltaYaw)
        {
            LookYawOffset = LadderRules.ClampLookYaw(LookYawOffset + deltaYaw);
        }

        public void Dismount(bool jumpOff)
        {
            if (!IsOnLadder)
            {
                return;
            }

            Vector3 backDir = CurrentLadder != null ? -CurrentLadder.FacingForward : (controller != null ? -controller.transform.forward : -Vector3.forward);
            backDir.y = 0f;
            if (backDir.sqrMagnitude > 1e-4f)
            {
                backDir.Normalize();
            }

            float savedYawOffset = LookYawOffset;
            float dropY = controller != null && controller.Rigid != null ? controller.Rigid.position.y : transform.position.y;

            IsOnLadder = false;
            State = LadderState.None;
            CurrentLadder = null;
            CurrentNoiseLevel = 0.05f;
            ClimbRate = 0f;
            SwayRoll = 0f;
            SwayBobY = 0f;
            LookYawOffset = 0f;

            if (controller != null)
            {
                // Preserve where the player was looking when leaving the ladder so view never snaps.
                if (Mathf.Abs(savedYawOffset) > 0.01f)
                {
                    controller.transform.Rotate(Vector3.up * savedYawOffset, Space.World);
                }

                if (controller.Rigid != null)
                {
                    controller.Rigid.useGravity = wasGravity;
                    if (jumpOff)
                    {
                        Vector3 pushOff = Vector3.up * LadderRules.EmergencyDropUpSpeed + backDir * LadderRules.EmergencyDropBackSpeed;
                        controller.Rigid.linearVelocity = pushOff;
                        trackingEmergencyDrop = true;
                        emergencyDropStartY = dropY;
                    }
                }
            }
        }

        /// <summary>
        /// Checks whether an emergency ladder drop just landed from above <see cref="LadderRules.HardLandingHeight"/>.
        /// </summary>
        public bool ConsumeHardLanding(float currentY, bool grounded, out float dropHeight)
        {
            dropHeight = 0f;
            if (!trackingEmergencyDrop || !grounded)
            {
                return false;
            }

            trackingEmergencyDrop = false;
            dropHeight = Mathf.Max(0f, emergencyDropStartY - currentY);
            return LadderRules.IsHardLanding(dropHeight);
        }

        public void ClearEmergencyDropTracking()
        {
            trackingEmergencyDrop = false;
        }

        public void Step(PlayerInputFrame frame, float dt)
        {
            if (!IsOnLadder || CurrentLadder == null || controller == null || controller.Rigid == null)
            {
                Dismount(false);
                return;
            }

            if (State == LadderState.ClimbingTop)
            {
                StepClimbTop(dt);
                return;
            }

            if (frame.Jump)
            {
                Dismount(jumpOff: true);
                return;
            }

            float inputY = frame.MoveY;
            bool moving = Mathf.Abs(inputY) > 0.05f;
            bool quiet = frame.Walk || frame.Crouch;
            bool slideDown = moving && inputY < 0f && frame.Sprint;

            float speed = LadderRules.SpeedFor(quiet, slideDown);
            CurrentNoiseLevel = LadderRules.NoiseFor(moving, quiet, slideDown);

            float maxH = Mathf.Max(0.1f, CurrentLadder.Spec.TopY - CurrentLadder.Spec.BottomY);
            float prevHeight = currentHeight;
            currentHeight = Mathf.Clamp(currentHeight + inputY * speed * dt, 0f, maxH);
            float deltaH = currentHeight - prevHeight;

            ClimbRate = dt > 1e-5f ? (deltaH / dt) / LadderRules.NormalSpeed : 0f;
            ClimbCyclePhase += deltaH / (LadderRules.RungSpacing * 2f);

            // Alternating rung micro-sway in first-person camera
            if (moving && !slideDown && Mathf.Abs(deltaH) > 1e-5f)
            {
                float rad = ClimbCyclePhase * Mathf.PI * 2f;
                float targetRoll = Mathf.Sin(rad) * LadderRules.SwayRollDegrees;
                float targetBob = Mathf.Sin(rad * 2f) * LadderRules.SwayBobMeters;
                float blend = 1f - Mathf.Exp(-14f * dt);
                SwayRoll = Mathf.Lerp(SwayRoll, targetRoll, blend);
                SwayBobY = Mathf.Lerp(SwayBobY, targetBob, blend);
            }
            else
            {
                float decay = 1f - Mathf.Exp(-12f * dt);
                SwayRoll = Mathf.Lerp(SwayRoll, 0f, decay);
                SwayBobY = Mathf.Lerp(SwayBobY, 0f, decay);
            }

            // Rung crossing audio & noise log
            int currRung = Mathf.FloorToInt(currentHeight / LadderRules.RungSpacing);
            if (currRung != lastRungIndex)
            {
                lastRungIndex = currRung;
                EmitRungFeedback(quiet, slideDown);
            }

            // Smooth 0.22s mount interpolation toward ladder axis & normal (no teleport snap)
            Vector3 ladderAxisPos = CurrentLadder.BottomWorld + Vector3.up * currentHeight;
            if (State == LadderState.Mounting)
            {
                mountElapsed += dt;
                float t = Mathf.Clamp01(mountElapsed / LadderRules.MountDuration);
                float smooth = t * t * (3f - 2f * t);

                Vector3 startAtHeight = new Vector3(mountStartPos.x, ladderAxisPos.y, mountStartPos.z);
                Vector3 blendedPos = Vector3.Lerp(startAtHeight, ladderAxisPos, smooth);
                controller.Rigid.position = blendedPos;
                controller.Rigid.linearVelocity = Vector3.zero;

                float yaw = Mathf.LerpAngle(mountStartYaw, ladderFacingYaw, smooth);
                controller.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

                if (t >= 1f)
                {
                    State = LadderState.Climbing;
                }
            }
            else
            {
                controller.Rigid.position = ladderAxisPos;
                controller.Rigid.linearVelocity = Vector3.zero;
                controller.transform.rotation = Quaternion.Euler(0f, ladderFacingYaw, 0f);
            }

            if (moving && inputY > 0f && currentHeight >= maxH - LadderRules.ClimbTopTriggerMargin)
            {
                VentDuctVolume vent = VentDuctVolume.FindNearestTo(ladderAxisPos, 2.2f);
                if (vent != null && controller.VentCrawl != null)
                {
                    Dismount(jumpOff: false);
                    controller.VentCrawl.TryEnter(vent);
                }
                else
                {
                    BeginClimbTop();
                }
            }
            else if (moving && inputY < 0f && currentHeight <= 0.05f)
            {
                Dismount(jumpOff: false);
            }
        }

        private void BeginClimbTop()
        {
            State = LadderState.ClimbingTop;
            climbTopElapsed = 0f;
            climbTopStartPos = controller.Rigid.position;
            climbTopEndPos = CurrentLadder.ClimbOutPosition;
            ClimbRate = 1f;
            TopOutCount++;
        }

        private void StepClimbTop(float dt)
        {
            climbTopElapsed += dt;
            float t = Mathf.Clamp01(climbTopElapsed / LadderRules.ClimbTopDuration);
            float smooth = t * t * (3f - 2f * t);

            Vector3 pos = Vector3.Lerp(climbTopStartPos, climbTopEndPos, smooth);
            // Slight upward arc to clear the platform lip
            pos.y += Mathf.Sin(smooth * Mathf.PI) * 0.14f;
            controller.Rigid.position = pos;
            controller.Rigid.linearVelocity = Vector3.zero;
            CurrentNoiseLevel = LadderRules.NormalNoise;

            float decay = 1f - Mathf.Exp(-10f * dt);
            SwayRoll = Mathf.Lerp(SwayRoll, 0f, decay);
            SwayBobY = Mathf.Lerp(SwayBobY, 0f, decay);

            if (t >= 1f)
            {
                if (GrayboxAudio.Instance != null)
                {
                    GrayboxAudio.Instance.PlayFootstep(false, SurfaceKind.MetalGrating);
                }
                Dismount(jumpOff: false);
            }
        }

        private void EmitRungFeedback(bool quiet, bool slideDown)
        {
            if (GrayboxAudio.Instance != null)
            {
                GrayboxAudio.Instance.PlayFootstep(slideDown, SurfaceKind.MetalGrating);
            }

            if (!quiet && CurrentLadder != null && CurrentLadder.Room != null)
            {
                GrayboxGame game = GrayboxGame.Instance;
                if (game != null && game.Map != null)
                {
                    RoomId id = RoomMap.ToId(CurrentLadder.Room);
                    game.Map.NoiseLog.Add(id, id, CurrentNoiseLevel, controller.PhysicalPosition, controller);
                }
            }
        }
    }
}

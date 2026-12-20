using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    public enum VentCrawlState
    {
        None = 0,
        Entering = 1,
        Crawling = 2,
        OpeningGrateQuiet = 3,
        Exiting = 4
    }

    /// <summary>
    /// Handles Plan E-2 / Module A overhead vent duct crawling: smooth 0.28s entry/exit height &amp; FOV transition,
    /// 3-state crawl locomotion (LowCrawl / CrawlFast / CrawlBack), claustrophobic FOV squeeze (72° → 64°),
    /// low-frequency hand-crawl roll (±1.8°), metallic duct scrape audio, and grate peek with quiet [E] vs loud [Space] exit.
    /// </summary>
    public sealed class PlayerVentCrawl : MonoBehaviour
    {
        private PlayerController controller;
        private bool wasGravity = true;
        private float progress01;

        private float enterElapsed;
        private Vector3 enterStartPos;
        private float quietGrateElapsed;
        private float crawlPhase;
        private float scrapeDistanceAccum;
        private bool fovApplied;

        public VentCrawlState State { get; private set; }
        public bool IsCrawling { get; private set; }
        public VentDuctVolume CurrentVent { get; private set; }
        public float CurrentNoiseLevel { get; private set; } = 0.05f;

        /// <summary>0 = standing/outside, 1 = full vent crouch/FOV; smoothly transitions over 0.28s.</summary>
        public float TransitionBlend01 { get; private set; }

        /// <summary>Normalized 0..1 position along the duct from EntryWorld to GrateWorld.</summary>
        public float Progress01 => progress01;

        /// <summary>True when near the drop grate where the player can peek down and choose quiet vs loud exit.</summary>
        public bool IsAtGrate => IsCrawling && CurrentVent != null && CurrentVent.Spec.HasDropGrate
            && progress01 >= VentCrawlRules.GratePeekThreshold01;

        public bool IsQuietOpeningGrate => State == VentCrawlState.OpeningGrateQuiet;
        public float QuietGrateProgress01 => IsQuietOpeningGrate
            ? Mathf.Clamp01(quietGrateElapsed / VentCrawlRules.QuietGrateOpenDuration)
            : 0f;

        public bool IsMovingFast { get; private set; }
        public bool IsMovingBackward { get; private set; }
        public float CrawlRate { get; private set; }
        public float CrawlRoll { get; private set; }

        /// <summary>Target camera FOV driven by <see cref="TransitionBlend01"/> (72° → 64°).</summary>
        public float TargetFov => Mathf.Lerp(VentCrawlRules.DefaultFov, VentCrawlRules.VentFov, TransitionBlend01);

        private void Awake()
        {
            controller = GetComponent<PlayerController>();
        }

        public bool TryEnter(VentDuctVolume vent)
        {
            if (IsCrawling || vent == null || controller == null || controller.Rigid == null)
            {
                return false;
            }

            CurrentVent = vent;
            IsCrawling = true;
            State = VentCrawlState.Entering;
            progress01 = 0f;
            enterElapsed = 0f;
            enterStartPos = controller.Rigid.position;
            quietGrateElapsed = 0f;
            crawlPhase = 0f;
            scrapeDistanceAccum = 0f;
            IsMovingFast = false;
            IsMovingBackward = false;
            CrawlRate = 0f;
            CrawlRoll = 0f;

            wasGravity = controller.Rigid.useGravity;
            controller.Rigid.useGravity = false;
            controller.Rigid.linearVelocity = Vector3.zero;
            controller.PostureState.Set(Posture.Crouch);
            CurrentNoiseLevel = 0.05f;
            return true;
        }

        public void Exit()
        {
            if (!IsCrawling)
            {
                return;
            }

            IsCrawling = false;
            CurrentVent = null;
            CurrentNoiseLevel = 0.05f;
            IsMovingFast = false;
            IsMovingBackward = false;
            CrawlRate = 0f;
            quietGrateElapsed = 0f;
            State = TransitionBlend01 > 0.001f ? VentCrawlState.Exiting : VentCrawlState.None;

            if (controller != null && controller.Rigid != null)
            {
                controller.Rigid.useGravity = wasGravity;
            }
        }

        /// <summary>Immediately clears crawling state and restores FOV/blend (used on Teleport/Reset).</summary>
        public void ResetImmediate()
        {
            if (IsCrawling)
            {
                IsCrawling = false;
                CurrentVent = null;
                if (controller != null && controller.Rigid != null)
                {
                    controller.Rigid.useGravity = wasGravity;
                }
            }

            State = VentCrawlState.None;
            TransitionBlend01 = 0f;
            CurrentNoiseLevel = 0.05f;
            IsMovingFast = false;
            IsMovingBackward = false;
            CrawlRate = 0f;
            CrawlRoll = 0f;
            quietGrateElapsed = 0f;

            if (fovApplied && controller != null && controller.Cam != null)
            {
                controller.Cam.fieldOfView = VentCrawlRules.DefaultFov;
            }
            fovApplied = false;
        }

        /// <summary>
        /// Called when the player presses [E] while crawling: quietly unlatches the grate when at the exit,
        /// or drops out quietly if the grate is already open.
        /// </summary>
        public bool TryInteractGrate()
        {
            if (!IsCrawling || CurrentVent == null || !CurrentVent.Spec.HasDropGrate)
            {
                return false;
            }

            if (CurrentVent.IsGrateOpen)
            {
                Exit();
                return true;
            }

            if (State == VentCrawlState.OpeningGrateQuiet)
            {
                return true;
            }

            // At the grate: begin quiet latch unfastening (0.65s, low noise)
            if (IsAtGrate)
            {
                State = VentCrawlState.OpeningGrateQuiet;
                quietGrateElapsed = 0f;
                CrawlRate = 0f;
                CurrentNoiseLevel = VentCrawlRules.QuietCrawlNoise;
                return true;
            }

            // Fallback when toggling grate from anywhere else in duct (legacy compatibility)
            return CurrentVent.TryToggleGrate(controller != null ? controller.Rig : null, quiet: true);
        }

        /// <summary>
        /// Immediately kicks open the grate (loud) and drops out of the vent.
        /// </summary>
        public void KickOpenAndDrop()
        {
            if (!IsCrawling || CurrentVent == null)
            {
                Exit();
                return;
            }

            if (!CurrentVent.IsGrateOpen && CurrentVent.Spec.HasDropGrate)
            {
                CurrentVent.TryToggleGrate(controller != null ? controller.Rig : null, quiet: false);
                if (controller != null)
                {
                    controller.EmitNoise(0.6f);
                    controller.Jolt(0.45f, 0.2f, 2.8f);
                }
            }

            Exit();
        }

        /// <summary>
        /// Advances visual transition blend (entry &amp; exit FOV/height/roll) every Update frame.
        /// </summary>
        public void TickVisualTransition(float dt)
        {
            if (State == VentCrawlState.Exiting)
            {
                TransitionBlend01 = Mathf.MoveTowards(TransitionBlend01, 0f, dt / VentCrawlRules.TransitionDuration);
                CrawlRoll = Mathf.Lerp(CrawlRoll, 0f, 1f - Mathf.Exp(-14f * dt));
                if (TransitionBlend01 <= 0.001f)
                {
                    TransitionBlend01 = 0f;
                    CrawlRoll = 0f;
                    State = VentCrawlState.None;
                    if (controller != null && controller.Cam != null)
                    {
                        controller.Cam.fieldOfView = VentCrawlRules.DefaultFov;
                    }
                    fovApplied = false;
                    return;
                }
            }

            if (TransitionBlend01 > 0.001f || State == VentCrawlState.Entering || IsCrawling)
            {
                if (controller != null && controller.Cam != null)
                {
                    controller.Cam.fieldOfView = TargetFov;
                    fovApplied = true;
                }
            }
            else if (fovApplied)
            {
                if (controller != null && controller.Cam != null)
                {
                    controller.Cam.fieldOfView = VentCrawlRules.DefaultFov;
                }
                fovApplied = false;
            }
        }

        public void Step(PlayerInputFrame frame, float dt)
        {
            if (!IsCrawling || CurrentVent == null || controller == null || controller.Rigid == null)
            {
                Exit();
                return;
            }

            if (frame.Jump)
            {
                KickOpenAndDrop();
                return;
            }

            // Quiet latch unfastening at the grate
            if (State == VentCrawlState.OpeningGrateQuiet)
            {
                TransitionBlend01 = 1f;
                CrawlRate = 0f;
                IsMovingFast = false;
                IsMovingBackward = false;
                CurrentNoiseLevel = VentCrawlRules.QuietCrawlNoise;
                CrawlRoll = Mathf.Lerp(CrawlRoll, 0f, 1f - Mathf.Exp(-12f * dt));
                controller.Rigid.linearVelocity = Vector3.zero;
                controller.PostureState.Set(Posture.Crouch);

                quietGrateElapsed += dt;
                if (quietGrateElapsed >= VentCrawlRules.QuietGrateOpenDuration)
                {
                    CurrentVent.TryToggleGrate(controller.Rig, quiet: true);
                    Exit();
                }
                return;
            }

            Vector3 start = CurrentVent.EntryWorld;
            Vector3 end = CurrentVent.GrateWorld;
            float ductLength = Mathf.Max(0.5f, Vector3.Distance(start, end));

            float inputY = frame.MoveY;
            bool moving = Mathf.Abs(inputY) > 0.05f;
            bool backward = moving && inputY < 0f;
            bool quiet = frame.Walk || frame.Crouch;
            bool fast = moving && !backward && !quiet && frame.Sprint;

            IsMovingFast = fast;
            IsMovingBackward = backward;

            float speed = VentCrawlRules.SpeedFor(quiet, fast);
            CurrentNoiseLevel = VentCrawlRules.NoiseFor(moving, quiet, fast);

            float prevProgress = progress01;
            progress01 = Mathf.Clamp01(progress01 + (inputY * speed * dt) / ductLength);
            float movedMeters = Mathf.Abs(progress01 - prevProgress) * ductLength;

            CrawlRate = moving && movedMeters > 1e-5f ? (speed / VentCrawlRules.NormalCrawlSpeed) : 0f;

            // Low-frequency hand-crawl camera roll (±1.8°) and metallic duct scrape feedback
            if (moving && movedMeters > 1e-5f)
            {
                crawlPhase += movedMeters * 1.35f;
                float targetRoll = Mathf.Sin(crawlPhase * Mathf.PI) * VentCrawlRules.CrawlRollDegrees;
                CrawlRoll = Mathf.Lerp(CrawlRoll, targetRoll, 1f - Mathf.Exp(-10f * dt));

                scrapeDistanceAccum += movedMeters;
                float scrapeInterval = fast ? 0.55f : 0.85f;
                if (scrapeDistanceAccum >= scrapeInterval)
                {
                    scrapeDistanceAccum = 0f;
                    if (!quiet && GrayboxAudio.Instance != null)
                    {
                        GrayboxAudio.Instance.PlayVentClawScrape();
                    }
                    if (!quiet && CurrentVent.Room != null)
                    {
                        GrayboxGame game = GrayboxGame.Instance;
                        if (game != null && game.Map != null)
                        {
                            RoomId id = RoomMap.ToId(CurrentVent.Room);
                            game.Map.NoiseLog.Add(id, id, CurrentNoiseLevel, controller.PhysicalPosition, controller);
                        }
                    }
                }
            }
            else
            {
                CrawlRoll = Mathf.Lerp(CrawlRoll, 0f, 1f - Mathf.Exp(-10f * dt));
            }

            Vector3 ductPos = Vector3.Lerp(start, end, progress01);

            if (State == VentCrawlState.Entering)
            {
                enterElapsed += dt;
                float t = Mathf.Clamp01(enterElapsed / VentCrawlRules.TransitionDuration);
                float smooth = t * t * (3f - 2f * t);
                TransitionBlend01 = smooth;

                controller.Rigid.position = Vector3.Lerp(enterStartPos, ductPos, smooth);
                if (t >= 1f)
                {
                    State = VentCrawlState.Crawling;
                    TransitionBlend01 = 1f;
                }
            }
            else
            {
                TransitionBlend01 = 1f;
                controller.Rigid.position = ductPos;
            }

            controller.Rigid.linearVelocity = Vector3.zero;
            controller.PostureState.Set(Posture.Crouch);
        }
    }
}

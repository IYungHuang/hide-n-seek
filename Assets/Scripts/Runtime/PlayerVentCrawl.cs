using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Handles Plan E-2 overhead vent duct crawling, quiet stealth crawl, grate opening, and drop-out.
    /// </summary>
    public sealed class PlayerVentCrawl : MonoBehaviour
    {
        private PlayerController controller;
        private bool wasGravity = true;
        private float progress01;

        public bool IsCrawling { get; private set; }
        public VentDuctVolume CurrentVent { get; private set; }
        public float CurrentNoiseLevel { get; private set; } = 0.05f;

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
            progress01 = 0f;
            wasGravity = controller.Rigid.useGravity;
            controller.Rigid.useGravity = false;
            controller.Rigid.linearVelocity = Vector3.zero;
            controller.PostureState.Set(Posture.Crouch);
            controller.Rigid.position = vent.EntryWorld;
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
            if (controller != null && controller.Rigid != null)
            {
                controller.Rigid.useGravity = wasGravity;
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
                if (!CurrentVent.IsGrateOpen && CurrentVent.Spec.HasDropGrate)
                {
                    CurrentVent.TryToggleGrate(controller.Rig);
                }
                Exit();
                return;
            }

            Vector3 start = CurrentVent.EntryWorld;
            Vector3 end = CurrentVent.GrateWorld;
            float ductLength = Mathf.Max(0.5f, Vector3.Distance(start, end));

            bool moving = Mathf.Abs(frame.MoveY) > 0.05f;
            bool quiet = frame.Walk || frame.Crouch;
            float speed = VentCrawlRules.SpeedFor(quiet);
            CurrentNoiseLevel = VentCrawlRules.NoiseFor(moving, quiet);

            progress01 = Mathf.Clamp01(progress01 + (frame.MoveY * speed * dt) / ductLength);
            Vector3 pos = Vector3.Lerp(start, end, progress01);
            controller.Rigid.position = pos;
            controller.Rigid.linearVelocity = Vector3.zero;
            controller.PostureState.Set(Posture.Crouch);
        }
    }
}

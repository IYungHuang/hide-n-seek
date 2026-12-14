using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Handles Plan E-1 vertical ladder climbing, quiet slow climb, emergency slide down, and top vent transition.
    /// </summary>
    public sealed class PlayerLadder : MonoBehaviour
    {
        private PlayerController controller;
        private float currentHeight;
        private bool wasGravity = true;

        public bool IsOnLadder { get; private set; }
        public LadderVolume CurrentLadder { get; private set; }
        public float CurrentNoiseLevel { get; private set; } = 0.05f;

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
            if (IsOnLadder || controller == null)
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
            currentHeight = Mathf.Clamp(feet.y - best.BottomWorld.y, 0f, best.Spec.TopY - best.Spec.BottomY);
            wasGravity = controller.Rigid.useGravity;
            controller.Rigid.useGravity = false;
            controller.Rigid.linearVelocity = Vector3.zero;
            CurrentNoiseLevel = 0.05f;
            return true;
        }

        public void Dismount(bool jumpOff)
        {
            if (!IsOnLadder)
            {
                return;
            }

            IsOnLadder = false;
            CurrentLadder = null;
            CurrentNoiseLevel = 0.05f;
            if (controller != null && controller.Rigid != null)
            {
                controller.Rigid.useGravity = wasGravity;
                if (jumpOff)
                {
                    controller.Rigid.linearVelocity = Vector3.up * 2.5f;
                }
            }
        }

        public void Step(PlayerInputFrame frame, float dt)
        {
            if (!IsOnLadder || CurrentLadder == null || controller == null || controller.Rigid == null)
            {
                Dismount(false);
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

            float maxH = CurrentLadder.Spec.TopY - CurrentLadder.Spec.BottomY;
            currentHeight = Mathf.Clamp(currentHeight + inputY * speed * dt, 0f, maxH);

            Vector3 target = CurrentLadder.BottomWorld + Vector3.up * currentHeight;
            controller.Rigid.position = target;
            controller.Rigid.linearVelocity = Vector3.zero;

            if (moving && inputY > 0f && currentHeight >= maxH - 0.05f)
            {
                VentDuctVolume vent = VentDuctVolume.FindNearestTo(target, 2.2f);
                Dismount(jumpOff: false);
                if (vent != null && controller.VentCrawl != null)
                {
                    controller.VentCrawl.TryEnter(vent);
                }
            }
            else if (moving && inputY < 0f && currentHeight <= 0.05f)
            {
                Dismount(jumpOff: false);
            }
        }
    }
}

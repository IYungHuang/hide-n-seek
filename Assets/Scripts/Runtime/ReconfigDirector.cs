using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Runs a floor's reconfiguration (moving rooms, D-075): the clock is Core <see cref="ReconfigSchedule"/>, ticked only while the
    /// simulation runs (pause, the map preview and a finished round freeze it, and the warning and the move are not counted in the
    /// time between). While the rooms are moving every room is moved by the same rule: away from the middle of the floor (the mean
    /// of the rooms that exist, so a floor with carved-out cells spreads evenly too) by <see cref="ReconfigRules.SpreadGap"/> /
    /// <see cref="ReconfigRules.RoomWidth"/> times its distance from it, so two rooms that touch end <see cref="ReconfigRules.SpreadGap"/>
    /// apart along the line between them. The doors are not locked; what is outside is the abyss.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class ReconfigDirector : MonoBehaviour
    {
        private readonly List<RoomPlatform> platforms = new List<RoomPlatform>();
        private ReconfigSchedule schedule;
        private int floor;
        private Vector3 middle;
        private ReconfigPhase lastPhase;
        private float nextShakeAt;
        private float lastSpread;

        public static ReconfigDirector Create(Transform parent, int floorNumber, IEnumerable<Room> rooms)
        {
            GameObject host = new GameObject("ReconfigDirector");
            host.transform.SetParent(parent, false);
            ReconfigDirector director = host.AddComponent<ReconfigDirector>();
            director.floor = floorNumber;
            Vector3 sum = Vector3.zero;
            foreach (Room room in rooms)
            {
                if (room.Platform != null)
                {
                    director.platforms.Add(room.Platform);
                    sum += room.Platform.Home;
                }
            }

            director.middle = director.platforms.Count > 0 ? sum / director.platforms.Count : Vector3.zero;
            director.schedule = new ReconfigSchedule(floorNumber);
            director.lastPhase = director.schedule.Phase;
            return director;
        }

        public ReconfigPhase Phase => schedule.Phase;

        public bool IsMoving => schedule.IsMoving;

        /// <summary>The rooms are not all where they belong (anything between the start of the spread and the end of the close).</summary>
        public bool IsApart => schedule.IsApart;

        /// <summary>0 = rooms touch, 1 = fully apart.</summary>
        public float Spread01 => schedule.Spread01;

        /// <summary>Moves that have closed again on this floor.</summary>
        public int Done => schedule.Done;

        /// <summary>Test hook and debug key: jump straight to the warning of the next move.</summary>
        public void TriggerNow() => schedule.TriggerNow();

        /// <summary>The round restarts or the floor changes: every room back home at rest and the clock from the start.</summary>
        public void ResetFloor()
        {
            foreach (RoomPlatform platform in platforms)
            {
                if (platform != null)
                {
                    platform.SnapHome();
                }
            }

            schedule = new ReconfigSchedule(floor);
            lastPhase = schedule.Phase;
            lastSpread = 0f;
            SetMovingSound(false);
        }

        private void FixedUpdate()
        {
            GrayboxGame game = GrayboxGame.Instance;
            if (game == null || !game.IsSimulationRunning)
            {
                SetMovingSound(false);
                return;
            }

            schedule.Tick(Time.fixedDeltaTime);
            ReconfigPhase phase = schedule.Phase;
            if (phase != lastPhase)
            {
                OnPhaseChanged(game, lastPhase, phase);
                lastPhase = phase;
            }

            // Rooms at home are left alone (nothing else is told where they stand); once apart it sets them every step until home.
            float spread = schedule.Spread01;
            if (spread > 0f || lastSpread > 0f)
            {
                ApplySpread(spread);
            }

            lastSpread = spread;
            SetMovingSound(schedule.IsMoving);
            ShakeViews(game, phase);
        }

        private void ApplySpread(float spread01)
        {
            float scale = ReconfigRules.SpreadGap / ReconfigRules.RoomWidth * spread01;
            foreach (RoomPlatform platform in platforms)
            {
                if (platform == null)
                {
                    continue;
                }

                Vector3 away = platform.Home - middle;
                away.y = 0f;
                platform.MoveTo(away * scale);
            }
        }

        /// <summary>The engine leaves a sleeping body where it hangs when the floor moves from under it, so nothing may sleep through a move.</summary>
        private static void WakeEverything()
        {
            foreach (Rigidbody body in FindObjectsByType<Rigidbody>(FindObjectsSortMode.None))
            {
                if (!body.isKinematic)
                {
                    body.WakeUp();
                }
            }
        }

        private void OnPhaseChanged(GrayboxGame game, ReconfigPhase from, ReconfigPhase to)
        {
            if (to == ReconfigPhase.Spreading || to == ReconfigPhase.Closing)
            {
                WakeEverything();
            }

            if (to == ReconfigPhase.Warning)
            {
                GrayboxAudio.Instance?.PlayReconfigAlarm();
            }
            else if ((from == ReconfigPhase.Spreading && to == ReconfigPhase.Holding) || (from == ReconfigPhase.Closing && to == ReconfigPhase.Idle))
            {
                // The rooms dock: a clunk, the whole view jolts.
                GrayboxAudio.Instance?.PlayRoomDock();
                foreach (PlayerRig rig in game.Players)
                {
                    if (rig != null && rig.Controller != null && rig.IsActive)
                    {
                        rig.Controller.Jolt(0.5f, 0.45f);
                    }
                }

                if (to == ReconfigPhase.Idle)
                {
                    // Home exactly: no creep left from the steps.
                    foreach (RoomPlatform platform in platforms)
                    {
                        if (platform != null)
                        {
                            platform.SnapHome();
                        }
                    }
                }
            }
        }

        /// <summary>A faint tremor under the warning, a steady one while the rooms move.</summary>
        private void ShakeViews(GrayboxGame game, ReconfigPhase phase)
        {
            if (phase == ReconfigPhase.Idle || phase == ReconfigPhase.Holding || Time.time < nextShakeAt)
            {
                return;
            }

            nextShakeAt = Time.time + 0.2f;
            float strength = phase == ReconfigPhase.Warning ? 0.12f : 0.3f;
            foreach (PlayerRig rig in game.Players)
            {
                PlayerCameraBob bob = rig != null ? rig.GetComponent<PlayerCameraBob>() : null;
                if (bob != null && rig.IsActive)
                {
                    bob.Shake(strength, 0.35f);
                }
            }
        }

        private bool movingSound;

        private void SetMovingSound(bool on)
        {
            if (on == movingSound)
            {
                return;
            }

            movingSound = on;
            GrayboxAudio.Instance?.SetRoomsMoving(on);
        }

        private void OnDestroy()
        {
            if (movingSound)
            {
                GrayboxAudio.Instance?.SetRoomsMoving(false);
            }
        }
    }
}

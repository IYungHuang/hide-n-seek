using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    public class PlayerPressure : MonoBehaviour
    {
        public float SafeSeconds = 16f;
        public float RaisedSeconds = 2f;
        public float DamageInterval = 1.5f;
        public int DamagePerTick = 1;

        public Room CurrentRoom { get; private set; }

        public float CurrentRoomTime => CurrentRoom == null ? 0f : Cycle.StayTime;

        /// <summary>True while the spikes under the player are raised; the oni can hear it.</summary>
        public bool IsOverstay => CurrentRoom != null && Cycle.Raised;

        private SpikeCycle cycle;
        private PlayerHealth health;
        private PlayerStamina stamina;
        private float nextDamageAt;

        private SpikeCycle Cycle => cycle ?? (cycle = new SpikeCycle(SafeSeconds, RaisedSeconds));

        private void Awake()
        {
            health = GetComponent<PlayerHealth>();
            stamina = GetComponent<PlayerStamina>();
        }

        public void EnterRoom(Room room)
        {
            if (room == null || CurrentRoom == room || !enabled)
            {
                return;
            }

            // Triggers overlap at doorways, so the old room's exit event can arrive after this one (or never).
            ReleaseCurrentRoom();

            CurrentRoom = room;
            Cycle.Reset();
            nextDamageAt = 0f;
        }

        public void ExitRoom(Room room)
        {
            if (room == null)
            {
                return;
            }

            if (CurrentRoom != room)
            {
                SetHazard(room, false);
                return;
            }

            ReleaseCurrentRoom();
        }

        public void ResetAll()
        {
            ReleaseCurrentRoom();
        }

        public void SetSafeSeconds(float seconds)
        {
            SafeSeconds = seconds;
            cycle = new SpikeCycle(SafeSeconds, RaisedSeconds);
        }

        private void ReleaseCurrentRoom()
        {
            if (CurrentRoom != null)
            {
                SetHazard(CurrentRoom, false);
            }

            CurrentRoom = null;
            Cycle.Reset();
            nextDamageAt = 0f;
        }

        private void SetHazard(Room room, bool raised)
        {
            if (room.Hazard != null)
            {
                room.Hazard.Request(this, raised);
            }
        }

        private void Update()
        {
            if (CurrentRoom == null ||
                (GrayboxGame.Instance != null && (!GrayboxGame.Instance.IsPlaying || GrayboxGame.Instance.IsPaused)))
            {
                return;
            }

            if (Cycle.Tick(Time.deltaTime))
            {
                nextDamageAt = 0f;
            }

            SetHazard(CurrentRoom, Cycle.Raised);

            if (!Cycle.Raised || Time.time < nextDamageAt || health == null)
            {
                return;
            }

            if (health.TakeDamage(DamagePerTick, "spikes"))
            {
                nextDamageAt = Time.time + DamageInterval;
                if (stamina != null)
                {
                    stamina.ApplyInjury("spikes");
                }
            }
        }
    }
}

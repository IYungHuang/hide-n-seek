using System.Collections.Generic;
using UnityEngine;

namespace HideNSeek
{
    public class PlayerPressure : MonoBehaviour
    {
        public float SafeSeconds = 5f;
        public float DamageInterval = 1.5f;
        public int DamagePerTick = 1;

        public Room CurrentRoom { get; private set; }

        public float CurrentRoomTime
        {
            get
            {
                if (CurrentRoom == null)
                {
                    return 0f;
                }

                return roomTimes.TryGetValue(CurrentRoom, out float time) ? time : 0f;
            }
        }

        public bool IsOverstay => CurrentRoom != null && CurrentRoomTime >= SafeSeconds;

        private readonly Dictionary<Room, float> roomTimes = new Dictionary<Room, float>();
        private PlayerHealth health;
        private float nextDamageAt;

        private void Awake()
        {
            health = GetComponent<PlayerHealth>();
        }

        public void EnterRoom(Room room)
        {
            if (room == null || CurrentRoom == room)
            {
                return;
            }

            CurrentRoom = room;
            if (!roomTimes.ContainsKey(room))
            {
                roomTimes[room] = 0f;
            }

            nextDamageAt = 0f;
            if (room.Hazard != null)
            {
                room.Hazard.SetActiveState(roomTimes[room] >= SafeSeconds);
            }
        }

        public void ExitRoom(Room room)
        {
            if (room == null || CurrentRoom != room)
            {
                return;
            }

            if (room.Hazard != null)
            {
                room.Hazard.SetActiveState(false);
            }

            CurrentRoom = null;
            nextDamageAt = 0f;
        }

        public float GetRoomTime(Room room)
        {
            if (room == null)
            {
                return 0f;
            }

            return roomTimes.TryGetValue(room, out float time) ? time : 0f;
        }

        public void ResetAll()
        {
            if (CurrentRoom != null && CurrentRoom.Hazard != null)
            {
                CurrentRoom.Hazard.SetActiveState(false);
            }

            roomTimes.Clear();
            CurrentRoom = null;
            nextDamageAt = 0f;
        }

        private void Update()
        {
            if (CurrentRoom == null ||
                (GrayboxGame.Instance != null && GrayboxGame.Instance.IsPaused))
            {
                return;
            }

            float time = CurrentRoomTime + Time.deltaTime;
            roomTimes[CurrentRoom] = time;

            bool overstay = time >= SafeSeconds;
            if (CurrentRoom.Hazard != null)
            {
                CurrentRoom.Hazard.SetActiveState(overstay);
            }

            if (!overstay || Time.time < nextDamageAt || health == null)
            {
                return;
            }

            if (health.TakeDamage(DamagePerTick, "spikes"))
            {
                nextDamageAt = Time.time + DamageInterval;
            }
        }
    }
}

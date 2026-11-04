using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    public class PlayerPressure : MonoBehaviour
    {
        public float SafeSeconds = 16f;
        public float RaisedSeconds = 2f;
        public float DamageInterval = 1.5f;
        public int DamagePerTick = 15;

        public Room CurrentRoom { get; private set; }

        public float CurrentRoomTime => CurrentRoom == null ? 0f : Cycle.StayTime;

        /// <summary>True while the spikes under the player are raised; the oni can hear it.</summary>
        public bool IsOverstay => CurrentRoom != null && Cycle.Raised;

        /// <summary>True if the player's feet are actually touching the ground floor where the spikes hit.</summary>
        public bool IsStandingOnSpikeFloor => IsTouchingFloorSpikes();

        public bool IsTouchingFloorSpikes()
        {
            PlayerController controller = GetComponent<PlayerController>();
            if (controller != null && controller.Rigid != null && !controller.Rigid.isKinematic && !controller.IsGrounded)
            {
                // In air (jumped / airborne): feet left the ground, immune to floor spikes
                return false;
            }

            float roomFloorY = CurrentRoom != null ? CurrentRoom.Center.y : 0f;
            float feetY = controller != null && controller.Capsule != null ? controller.Capsule.bounds.min.y : transform.position.y;

            // If feet are elevated above floor level (standing on a prop / crate / obstacle)
            if (feetY > roomFloorY + 0.25f)
            {
                return false;
            }

            // Raycast down to verify whether standing on a prop vs floor
            Vector3 origin = transform.position + Vector3.up * 0.2f;
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 0.6f, GrayboxLayers.Queries, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.name.StartsWith("Prop") || hit.collider.gameObject.layer == GrayboxLayers.TallWall)
                {
                    return false;
                }

                if (hit.point.y > roomFloorY + 0.25f)
                {
                    return false;
                }
            }

            return true;
        }

        private SpikeCycle cycle;
        private PlayerHealth health;
        private PlayerStamina stamina;
        private PlayerRig rig;
        private float nextDamageAt;

        private SpikeCycle Cycle => cycle ?? (cycle = new SpikeCycle(SafeSeconds, RaisedSeconds));

        private void Awake()
        {
            health = GetComponent<PlayerHealth>();
            stamina = GetComponent<PlayerStamina>();
            rig = GetComponent<PlayerRig>();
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
            if (GrayboxGame.Instance != null)
            {
                GrayboxGame.Instance.Stats.EnterRoom(room.Coord.x * 10007 + room.Coord.y);
            }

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

            if (rig == null)
            {
                rig = GetComponent<PlayerRig>();
            }

            // If we have a map, verify whether we are actually still closest to this room
            if (rig != null && rig.Map != null)
            {
                Room actualRoom = rig.Map.Nearest(transform.position);
                if (actualRoom == room)
                {
                    // False exit event from trigger boundary / doorway edge; ignore
                    return;
                }
                else if (actualRoom != null)
                {
                    EnterRoom(actualRoom);
                    return;
                }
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
            if (rig == null)
            {
                rig = GetComponent<PlayerRig>();
            }

            if (rig != null && rig.Map != null)
            {
                Room actualRoom = rig.Map.Nearest(transform.position);
                if (actualRoom != null && actualRoom != CurrentRoom)
                {
                    EnterRoom(actualRoom);
                }
            }

            if (CurrentRoom == null ||
                (GrayboxGame.Instance != null && !GrayboxGame.Instance.IsSimulationRunning))
            {
                return;
            }

            // The rooms are moving or apart: the stay clock and the spikes wait where they are (the floor has other dangers).
            if (GrayboxGame.Instance != null && GrayboxGame.Instance.Reconfig != null && GrayboxGame.Instance.Reconfig.IsApart)
            {
                return;
            }

            // Watching an oni through the observe camera: the stay clock and the spikes' damage wait where they are.
            if (rig != null && rig.Observing)
            {
                return;
            }

            // During extraction holdout / lockpicking in the exit room, environmental floor spikes
            // are suppressed so the climax focuses purely on the encroaching onis.
            if (ExitGate.Instance != null &&
                ExitGate.Instance.State != null &&
                ExitGate.Instance.State.Stage != Core.ExtractionStage.Locked &&
                (ExitGate.Instance.transform.position - CurrentRoom.Center).sqrMagnitude < CurrentRoom.Size * CurrentRoom.Size)
            {
                Cycle.Reset();
                SetHazard(CurrentRoom, false);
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

            // Spikes come from the floor: if player jumped or climbed onto an elevated object, no spike damage
            if (!IsTouchingFloorSpikes())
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

                if (GrayboxGame.Instance != null)
                {
                    GrayboxGame.Instance.Stats.AddSpikeHit();
                }
            }
        }
    }
}

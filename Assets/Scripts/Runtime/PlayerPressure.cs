using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    public class PlayerPressure : MonoBehaviour
    {
        private readonly SpikeTiming timing = new SpikeTiming(20f, 2f);

        /// <summary>Seconds in a room before the spikes rise, with every source's change. Setting it sets the base.</summary>
        public float SafeSeconds
        {
            get => timing.SafeSeconds;
            set
            {
                timing.BaseSafeSeconds = value;
                ApplyTiming();
            }
        }

        /// <summary>Seconds the spikes stay up, with every source's change. Setting it sets the base.</summary>
        public float RaisedSeconds
        {
            get => timing.RaisedSeconds;
            set
            {
                timing.BaseRaisedSeconds = value;
                ApplyTiming();
            }
        }

        public float DamageInterval = 1.5f;
        public int DamagePerTick = 15;
        public bool Disabled { get; set; }

        public Room CurrentRoom { get; private set; }

        public float CurrentRoomTime => CurrentRoom == null ? 0f : Cycle.StayTime;

        /// <summary>True while the spikes under the player are raised; the oni can hear it.</summary>
        public bool IsOverstay => CurrentRoom != null && Cycle.Raised;

        /// <summary>True if the player's feet are actually touching the ground floor where the spikes hit.</summary>
        public bool IsStandingOnSpikeFloor => IsTouchingFloorSpikes();

        public bool IsTouchingFloorSpikes()
        {
            PlayerController controller = GetComponent<PlayerController>();
            if (controller != null && controller.VentCrawl.IsCrawling)
            {
                // Plan E VentPurge (anti-camping): when spikes rise, overhead vents inside the room purge with scalding steam.
                return true;
            }

            if (controller != null && controller.Rigid != null && !controller.Rigid.isKinematic && !controller.IsGrounded)
            {
                // In air (jumped / airborne): feet left the ground, immune to floor spikes
                return false;
            }

            // No spikes rise here (the strip in front of a cracked wall, D-082); the stay clock and the noise go on.
            if (CurrentRoom != null && CurrentRoom.IsDeadZone(transform.position))
            {
                return false;
            }

            float roomFloorY = CurrentRoom != null ? CurrentRoom.Center.y : 0f;
            float feetY = controller != null && controller.Capsule != null ? controller.Capsule.bounds.min.y : transform.position.y;

            // A-4 inspection platforms carry linked floor spikes (Plan A decision #1), so standing on them still counts.
            Vector3 feetOrigin = new Vector3(transform.position.x, feetY + 0.2f, transform.position.z);
            if (Physics.Raycast(feetOrigin, Vector3.down, out RaycastHit floorHit, 0.55f, GrayboxLayers.Queries, QueryTriggerInteraction.Ignore)
                && floorHit.collider.TryGetComponent(out InteriorStructureBlock structure)
                && structure.HasFloorSpikes)
            {
                return true;
            }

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

        /// <summary>The round is over: the clock stops and every source's change ends with it (what lasts a run comes back through GrayboxGame.ApplyFloorStart, D-016).</summary>
        public void ResetAll()
        {
            ReleaseCurrentRoom();
            timing.ClearAll();
            ApplyTiming();
        }

        /// <summary>
        /// The way for the game to change the room timer (a card, an item, a room's state): <paramref name="source"/> adds these seconds
        /// (negative to take away) until <see cref="ClearTiming"/> or the round's end. The running clock keeps its place.
        /// </summary>
        public void AdjustTiming(object source, float safeDelta, float raisedDelta = 0f)
        {
            timing.Adjust(source, safeDelta, raisedDelta);
            ApplyTiming();
        }

        public void ClearTiming(object source)
        {
            timing.Clear(source);
            ApplyTiming();
        }

        private void ApplyTiming() => cycle?.SetDurations(timing.SafeSeconds, timing.RaisedSeconds);

        public void SetSafeSeconds(float seconds)
        {
            timing.BaseSafeSeconds = seconds;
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

            if (Disabled)
            {
                if (CurrentRoom != null)
                {
                    SetHazard(CurrentRoom, false);
                }

                Cycle.Reset();
                nextDamageAt = 0f;
                return;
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

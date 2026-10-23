using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>Engine adapter for <see cref="OniBrain"/>: measures the world, executes the brain's intent, applies catch damage.</summary>
    public class OniController : MonoBehaviour, IDoorBody
    {
        public float PatrolSpeed = 2.8f;
        public float InvestigateSpeed = 3.6f;
        public float ChaseSpeed = 5.1f;
        public float CatchDistance = 1.4f;
        public float CatchCooldown = 1.3f;
        public float DetectionInterval = 0.1f;
        public float EyeHeight = 0.8f;
        public float PlayerHeadHeight = 1.5f;
        public float JammedDoorSpeedFactor = 0.25f;

        /// <summary>Sight, hearing and scan numbers. Public so tests and tuning can adjust them per oni.</summary>
        public OniTuning Tuning = new OniTuning();

        public PlayerController Player;
        public PlayerHealth PlayerHealth;
        public PlayerPressure PlayerPressure;

        public Room CurrentRoom { get; private set; }
        public OniState State => brain != null ? brain.State : OniState.Patrol;
        public bool IsChasing => State == OniState.Chase;
        public bool CanSeePlayer => canSeePlayer;
        public bool IsScanning { get; private set; }

        /// <summary>Standing still on purpose at an ambush spot.</summary>
        public bool IsHolding { get; private set; }

        public OniIntent LastIntent { get; private set; }

        /// <summary>True once the oni stands at its exact ambush spot (the hold timer runs from then).</summary>
        public bool IsAtAmbushSpot { get; private set; }

        public Vector3 Velocity { get; private set; }

        Vector3 IDoorBody.Position => transform.position;
        Vector3 IDoorBody.Velocity => Velocity;
        float IDoorBody.PushLoudness => State == OniState.Chase ? 1f : 0.35f;
        float IDoorBody.Radius => 0.45f;

        public void ApplyPushDrag(float speedMultiplier, float seconds)
        {
            pushDragMultiplier = speedMultiplier;
            pushDragUntil = Time.time + seconds;
        }

        private readonly List<PlayerObservation> observations = new List<PlayerObservation>(1);
        private readonly List<DoorNoise> doorNoises = new List<DoorNoise>();
        private float scanBaseYaw;
        private CapsuleCollider bodyShape;
        private readonly Collider[] sceneryHits = new Collider[16];
        private float scanTime;
        private RoomMap map;
        private OniBrain brain;
        private Room startingRoom;
        private float nextCatchAt;
        private float nextVisionAt;
        private bool canSeePlayer;
        private Vector3 lastPosition;
        private float pushDragMultiplier = 1f;
        private float pushDragUntil;

        public void Setup(
            PlayerController player,
            PlayerHealth playerHealth,
            PlayerPressure playerPressure,
            RoomMap roomMap,
            Room startRoom,
            IRandom random,
            OniIntel intel,
            int oniId)
        {
            Player = player;
            PlayerHealth = playerHealth;
            PlayerPressure = playerPressure;
            map = roomMap;
            startingRoom = startRoom;
            brain = new OniBrain(roomMap.Layout, random, Tuning, intel, oniId);

            // A trigger shape used only to measure and undo overlap with walls; it never blocks the player or rays.
            bodyShape = gameObject.AddComponent<CapsuleCollider>();
            bodyShape.isTrigger = true;
            bodyShape.radius = 0.5f;
            bodyShape.height = 2f;
            ResetOni();
        }

        public void ResetOni()
        {
            CurrentRoom = startingRoom;
            IsHolding = false;
            IsScanning = false;
            IsAtAmbushSpot = false;
            LastIntent = default;
            nextCatchAt = 0f;
            nextVisionAt = 0f;
            canSeePlayer = false;

            if (startingRoom != null)
            {
                brain.Reset(RoomMap.ToId(startingRoom));
                transform.position = startingRoom.Center + Vector3.up * 1f;
            }

            lastPosition = transform.position;
            Velocity = Vector3.zero;
        }

        private void Update()
        {
            if (brain == null || Player == null || PlayerHealth == null || PlayerPressure == null)
            {
                return;
            }

            if (GrayboxGame.Instance != null &&
                (GrayboxGame.Instance.RoundOver || GrayboxGame.Instance.IsPaused))
            {
                return;
            }

            // The room comes from where the oni actually is, never from which waypoint it last reached.
            CurrentRoom = map.Nearest(transform.position);
            Observe();
            map.NoiseLog.Collect(transform.position, this, doorNoises);
            brain.AtAmbushSpot = IsAtAmbushSpot;
            OniIntent intent = brain.Tick(Time.deltaTime, RoomMap.ToId(CurrentRoom), observations, doorNoises);

            if (brain.TakeAlert() && GrayboxAudio.Instance != null)
            {
                GrayboxAudio.Instance.PlayAlert();
            }

            LastIntent = intent;
            if (!intent.Hold)
            {
                IsAtAmbushSpot = false;
            }

            bool wasScanning = IsScanning;
            IsScanning = intent.Scan;
            IsHolding = intent.Hold;
            if (intent.Scan)
            {
                Sweep(wasScanning);
            }
            else if (intent.Hold)
            {
                Ambush(intent);
            }
            else
            {
                Move(intent);
            }

            ResolveScenery();
            TryCatch();

            if (Time.deltaTime > 0f)
            {
                Velocity = (transform.position - lastPosition) / Time.deltaTime;
            }

            lastPosition = transform.position;
        }

        private void Observe()
        {
            if (Time.time >= nextVisionAt)
            {
                nextVisionAt = Time.time + DetectionInterval;
                canSeePlayer = EvaluateSight();
            }

            observations.Clear();
            observations.Add(new PlayerObservation
            {
                PlayerId = 0,
                Room = RoomMap.ToId(map.Nearest(Player.transform.position)),
                Distance = FlatDistance(Player.transform.position),
                Visible = canSeePlayer,
                Moving = Player.IsMoving,
                // Walking is silent: it must not trigger the moving-nearby senses that running does.
                MovingRecently = (Player.IsMoving && Player.CurrentGait != Gait.Walk) || Player.WasMovingRecently,
                Sprinting = Player.IsSprinting,
                LandingNoisy = Player.IsLandingNoisy,
                Overstay = PlayerPressure.IsOverstay,
                NoiseLevel = Player.NoiseLevel
            });
        }

        private float FlatDistance(Vector3 other)
        {
            float dx = other.x - transform.position.x;
            float dz = other.z - transform.position.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>One rule for seeing: the player is inside the vision cone and nothing (wall, door leaf) is in the way.</summary>
        public bool EvaluateSight()
        {
            Vector3 eye = transform.position + Vector3.up * EyeHeight;
            Vector3 head = Player.transform.position + Vector3.up * PlayerHeadHeight;
            Vector3 facing = transform.forward;

            if (!VisionCone.Contains(
                    eye.x, eye.z, facing.x, facing.z, head.x, head.z,
                    Tuning.VisionHalfAngleDegrees, Tuning.VisionRange))
            {
                return false;
            }

            if (Physics.Linecast(eye, head, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore))
            {
                return hit.collider.GetComponentInParent<PlayerController>() != null;
            }

            return true;
        }

        /// <summary>Looking around at a search spot: swing the head left and right instead of standing like a post.</summary>
        private void Sweep(bool continuing)
        {
            if (!continuing)
            {
                scanBaseYaw = transform.eulerAngles.y;
                scanTime = 0f;
            }

            scanTime += Time.deltaTime;
            float yaw = scanBaseYaw + Mathf.Sin(scanTime * (2f * Mathf.PI / Tuning.ScanSeconds)) * 70f;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        /// <summary>
        /// The oni moves by transform, so a straight chase can cut corners through walls and door posts. Push it back out
        /// along the shortest way; it then slides along the wall instead of sinking into it.
        /// </summary>
        private void ResolveScenery()
        {
            if (bodyShape == null)
            {
                return;
            }

            for (int pass = 0; pass < 2; pass++)
            {
                Vector3 position = transform.position;
                int count = Physics.OverlapCapsuleNonAlloc(
                    position + Vector3.up * -0.65f, position + Vector3.up * 0.65f, 0.45f, sceneryHits, ~0, QueryTriggerInteraction.Ignore);
                bool moved = false;
                for (int i = 0; i < count; i++)
                {
                    Collider other = sceneryHits[i];
                    if (!other.name.StartsWith("Wall") && !other.name.StartsWith("DoorPost"))
                    {
                        continue;
                    }

                    if (Physics.ComputePenetration(
                            bodyShape, transform.position, transform.rotation,
                            other, other.transform.position, other.transform.rotation,
                            out Vector3 direction, out float distance))
                    {
                        direction.y = 0f;
                        if (direction.sqrMagnitude > 0.0001f)
                        {
                            transform.position += direction.normalized * distance;
                            moved = true;
                        }
                    }
                }

                if (!moved)
                {
                    break;
                }
            }
        }

        /// <summary>
        /// In the ambush room: walk to the spot just inside the door being watched, then stand still facing it.
        /// The spot is 1.2 m inside the room from the door's midpoint and 1 m to one side of the doorway.
        /// </summary>
        private void Ambush(OniIntent intent)
        {
            Vector3 roomCenter = map.Get(intent.AmbushRoom).Center;
            Vector3 doorMid = (roomCenter + map.Get(intent.AmbushWatch).Center) * 0.5f;
            Vector3 inward = roomCenter - doorMid;
            inward.y = 0f;
            inward.Normalize();
            Vector3 beside = Vector3.Cross(Vector3.up, inward).normalized;
            Vector3 spot = doorMid + inward * 1.2f + beside * 1.0f;
            spot.y = transform.position.y;

            Vector3 toSpot = spot - transform.position;
            toSpot.y = 0f;
            if (toSpot.magnitude > 0.25f)
            {
                IsAtAmbushSpot = false;
                MoveToward(spot, PatrolSpeed * SpeedFactor());
                return;
            }

            IsAtAmbushSpot = true;

            Vector3 toDoor = doorMid - transform.position;
            toDoor.y = 0f;
            if (toDoor.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation, Quaternion.LookRotation(toDoor.normalized, Vector3.up), 240f * Time.deltaTime);
            }
        }

        private float SpeedFactor()
        {
            float factor = Time.time < pushDragUntil ? pushDragMultiplier : 1f;
            foreach (Door door in map.Doors)
            {
                if (!door.IsJammed)
                {
                    continue;
                }

                float dx = door.Midpoint.x - transform.position.x;
                float dz = door.Midpoint.z - transform.position.z;
                if (dx * dx + dz * dz <= 1.3f * 1.3f)
                {
                    factor *= JammedDoorSpeedFactor;
                    break;
                }
            }

            return factor;
        }

        private void Move(OniIntent intent)
        {
            if (intent.PursueDirect)
            {
                MoveToward(Player.transform.position, ChaseSpeed * SpeedFactor());
                return;
            }

            Room next = map.Get(intent.NextRoom);
            Vector3 target = next.Center;

            // Leave through the shared door instead of cutting across the wall toward the next room's center.
            if (next != CurrentRoom)
            {
                Vector3 door = (CurrentRoom.Center + next.Center) * 0.5f;
                Vector3 axis = next.Center - CurrentRoom.Center;
                Vector3 toDoor = door - transform.position;
                toDoor.y = 0f;
                axis.y = 0f;
                if (toDoor.magnitude > 0.6f && Vector3.Dot(toDoor, axis) > 0f)
                {
                    target = door;
                }
            }

            float speed = intent.State == OniState.Chase
                ? ChaseSpeed
                : (intent.State == OniState.Investigate ? InvestigateSpeed : PatrolSpeed);
            MoveToward(target, speed * SpeedFactor());
        }

        private void MoveToward(Vector3 target, float speed)
        {
            if (speed <= 0f)
            {
                return;
            }

            Vector3 flatTarget = new Vector3(target.x, transform.position.y, target.z);
            Vector3 direction = flatTarget - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.001f)
            {
                return;
            }

            transform.position = Vector3.MoveTowards(transform.position, flatTarget, speed * Time.deltaTime);
            transform.rotation = Quaternion.Slerp(
                transform.rotation,
                Quaternion.LookRotation(direction.normalized),
                12f * Time.deltaTime
            );
        }

        private void TryCatch()
        {
            if (Time.time < nextCatchAt || FlatDistance(Player.transform.position) > CatchDistance)
            {
                return;
            }

            if (PlayerHealth.TakeDamage(1, "oni"))
            {
                nextCatchAt = Time.time + CatchCooldown;
            }
        }
    }
}

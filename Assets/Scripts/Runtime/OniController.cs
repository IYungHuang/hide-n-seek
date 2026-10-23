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
        public float DetectionInterval = 0.2f;
        public float SightRange = 32f;

        public PlayerController Player;
        public PlayerHealth PlayerHealth;
        public PlayerPressure PlayerPressure;

        public Room CurrentRoom { get; private set; }
        public OniState State => brain != null ? brain.State : OniState.Patrol;
        public bool IsChasing => State == OniState.Chase;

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
            IRandom random)
        {
            Player = player;
            PlayerHealth = playerHealth;
            PlayerPressure = playerPressure;
            map = roomMap;
            startingRoom = startRoom;
            brain = new OniBrain(roomMap.Layout, random, new OniTuning());
            ResetOni();
        }

        public void ResetOni()
        {
            CurrentRoom = startingRoom;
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
            OniIntent intent = brain.Tick(Time.deltaTime, RoomMap.ToId(CurrentRoom), observations);

            if (brain.TakeAlert() && GrayboxAudio.Instance != null)
            {
                GrayboxAudio.Instance.PlayAlert();
            }

            Move(intent);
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
                canSeePlayer = HasLineOfSight();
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

        private bool HasLineOfSight()
        {
            if (Vector3.Distance(transform.position, Player.transform.position) > SightRange)
            {
                return false;
            }

            Vector3 origin = transform.position + Vector3.up * 1.2f;
            Vector3 target = Player.transform.position + Vector3.up * 1.2f;

            if (Physics.Linecast(origin, target, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore))
            {
                return hit.collider.GetComponentInParent<PlayerController>() != null;
            }

            return true;
        }

        private void Move(OniIntent intent)
        {
            if (intent.PursueDirect)
            {
                MoveToward(Player.transform.position, ChaseSpeed);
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
            MoveToward(target, speed * (Time.time < pushDragUntil ? pushDragMultiplier : 1f));
        }

        private void MoveToward(Vector3 target, float speed)
        {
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

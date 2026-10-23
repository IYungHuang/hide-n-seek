using System.Collections.Generic;
using UnityEngine;

namespace HideNSeek
{
    public class OniController : MonoBehaviour
    {
        public float PatrolSpeed = 2.7f;
        public float ChaseSpeed = 5.1f;
        public float CatchDistance = 1.4f;
        public float CatchCooldown = 1.3f;
        public float DetectionInterval = 0.2f;

        public PlayerController Player;
        public PlayerHealth PlayerHealth;
        public PlayerPressure PlayerPressure;

        public Room CurrentRoom { get; private set; }
        public bool IsChasing { get; private set; }

        private Room startingRoom;
        private Room targetRoom;
        private float nextCatchAt;
        private float nextDetectionAt;
        private float nextAlertAt;
        private bool wasChasing;

        public void Setup(PlayerController player, PlayerHealth playerHealth, PlayerPressure playerPressure, Room startRoom)
        {
            Player = player;
            PlayerHealth = playerHealth;
            PlayerPressure = playerPressure;
            startingRoom = startRoom;
            ResetOni();
        }

        public void ResetOni()
        {
            CurrentRoom = startingRoom;
            targetRoom = null;
            IsChasing = false;
            nextCatchAt = 0f;
            nextDetectionAt = 0f;
            nextAlertAt = 0f;
            wasChasing = false;

            if (startingRoom != null)
            {
                transform.position = startingRoom.Center + Vector3.up * 1f;
            }
        }

        private void Update()
        {
            if (Player == null || PlayerHealth == null || PlayerPressure == null)
            {
                return;
            }

            if (GrayboxGame.Instance != null &&
                (GrayboxGame.Instance.RoundOver || GrayboxGame.Instance.IsPaused))
            {
                return;
            }

            if (Time.time >= nextDetectionAt)
            {
                nextDetectionAt = Time.time + DetectionInterval;
                UpdateDetection();
            }

            Move();
            TryCatch();
        }

        private void UpdateDetection()
        {
            float distance = Vector3.Distance(transform.position, Player.transform.position);
            Room playerRoom = PlayerPressure.CurrentRoom;

            bool sameRoom = playerRoom != null && playerRoom == CurrentRoom;
            bool adjacent = playerRoom != null && CurrentRoom != null && CurrentRoom.Neighbors.Contains(playerRoom);
            bool visible = HasLineOfSight(distance);

            float hearingRange = Player.IsSprinting || Player.IsLandingNoisy
                ? 24f
                : (Player.NoiseLevel > 0.2f ? 9f : 4f);
            bool heard = distance <= hearingRange;
            bool nearbyMovement = adjacent && Player.IsMoving && distance <= 12f;

            IsChasing = distance <= 32f && (sameRoom || visible || heard || nearbyMovement);

            if (IsChasing && !wasChasing && Time.time >= nextAlertAt)
            {
                nextAlertAt = Time.time + 2.5f;
                if (GrayboxAudio.Instance != null)
                {
                    GrayboxAudio.Instance.PlayAlert();
                }
            }

            wasChasing = IsChasing;

            if (IsChasing)
            {
                if (playerRoom == null || CurrentRoom == null || playerRoom == CurrentRoom)
                {
                    targetRoom = null;
                }
                else
                {
                    targetRoom = NextRoomToward(CurrentRoom, playerRoom);
                }

                return;
            }

            if (targetRoom == null || targetRoom == CurrentRoom)
            {
                targetRoom = ChoosePatrolRoom();
            }
        }

        private bool HasLineOfSight(float distance)
        {
            if (distance > 32f)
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

        private Room ChoosePatrolRoom()
        {
            if (CurrentRoom == null || CurrentRoom.Neighbors.Count == 0)
            {
                return null;
            }

            int index = Random.Range(0, CurrentRoom.Neighbors.Count);
            return CurrentRoom.Neighbors[index];
        }

        private void Move()
        {
            Vector3 targetPosition;
            if (IsChasing)
            {
                targetPosition = targetRoom != null ? targetRoom.Center : Player.transform.position;
            }
            else if (targetRoom != null)
            {
                targetPosition = targetRoom.Center;
            }
            else
            {
                return;
            }
            if (targetRoom != null && Vector3.Distance(transform.position, targetRoom.Center) < 0.3f)
            {
                CurrentRoom = targetRoom;
                targetRoom = null;
                return;
            }
            Vector3 flatTarget = new Vector3(targetPosition.x, transform.position.y, targetPosition.z);
            Vector3 direction = flatTarget - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.001f)
            {
                return;
            }
            float speed = IsChasing ? ChaseSpeed : PatrolSpeed;
            transform.position = Vector3.MoveTowards(transform.position, flatTarget, speed * Time.deltaTime);
            transform.rotation = Quaternion.Slerp(
                transform.rotation,
                Quaternion.LookRotation(direction.normalized),
                12f * Time.deltaTime
            );
        }

        private void TryCatch()
        {
            if (Time.time < nextCatchAt)
            {
                return;
            }

            float distance = Vector3.Distance(transform.position, Player.transform.position);
            if (distance > CatchDistance)
            {
                return;
            }

            if (PlayerHealth.TakeDamage(1, "oni"))
            {
                nextCatchAt = Time.time + CatchCooldown;
            }
        }

        private Room NextRoomToward(Room from, Room to)
        {
            if (from == null || to == null || from == to)
            {
                return null;
            }

            Queue<Room> queue = new Queue<Room>();
            Dictionary<Room, Room> previous = new Dictionary<Room, Room>();

            queue.Enqueue(from);
            previous[from] = null;

            while (queue.Count > 0)
            {
                Room current = queue.Dequeue();
                if (current == to)
                {
                    break;
                }

                foreach (Room neighbor in current.Neighbors)
                {
                    if (!previous.ContainsKey(neighbor))
                    {
                        previous[neighbor] = current;
                        queue.Enqueue(neighbor);
                    }
                }
            }

            if (!previous.ContainsKey(to))
            {
                return null;
            }

            Room step = to;
            while (previous[step] != null && previous[step] != from)
            {
                step = previous[step];
            }

            return step;
        }
    }
}

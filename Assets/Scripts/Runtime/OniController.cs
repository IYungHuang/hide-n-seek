using System.Collections.Generic;
using UnityEngine;

namespace HideNSeek
{
    public class OniController : MonoBehaviour
    {
        public enum OniState
        {
            Patrol,
            Investigate,
            Chase
        }

        public float PatrolSpeed = 2.8f;
        public float InvestigateSpeed = 3.6f;
        public float ChaseSpeed = 5.1f;
        public float CatchDistance = 1.4f;
        public float CatchCooldown = 1.3f;
        public float DetectionInterval = 0.2f;

        public float SightRange = 32f;
        public float ChaseMemorySeconds = 5f;
        public float SearchSeconds = 7f;
        public float PredictionChance = 0.45f;
        public float PredictionInterval = 1.2f;

        public PlayerController Player;
        public PlayerHealth PlayerHealth;
        public PlayerPressure PlayerPressure;

        public Room CurrentRoom { get; private set; }
        public OniState State { get; private set; }
        public bool IsChasing => State == OniState.Chase;

        private Room startingRoom;
        private Room moveGoal;
        private Room chaseGoal;
        private Room chaseGoalForPlayerRoom;
        private Room lastKnownPlayerRoom;
        private Room previousPlayerRoom;
        private Room searchCenter;

        private float nextCatchAt;
        private float nextDetectionAt;
        private float nextAlertAt;
        private float nextChaseDecisionAt;
        private float lastKnownAt = -999f;
        private float searchUntil;
        private bool canSeePlayer;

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
            State = OniState.Patrol;
            moveGoal = null;
            chaseGoal = null;
            chaseGoalForPlayerRoom = null;
            lastKnownPlayerRoom = null;
            previousPlayerRoom = null;
            searchCenter = null;

            nextCatchAt = 0f;
            nextDetectionAt = 0f;
            nextAlertAt = 0f;
            nextChaseDecisionAt = 0f;
            lastKnownAt = -999f;
            searchUntil = 0f;
            canSeePlayer = false;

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
            Room playerRoom = PlayerPressure.CurrentRoom;
            float distance = Vector3.Distance(transform.position, Player.transform.position);
            bool sameRoom = playerRoom != null && playerRoom == CurrentRoom;
            bool adjacent = playerRoom != null && CurrentRoom != null && CurrentRoom.Neighbors.Contains(playerRoom);
            bool visible = HasLineOfSight(distance);
            bool overstayNoise = PlayerPressure.IsOverstay;
            bool loud = Player.IsSprinting || Player.IsLandingNoisy || overstayNoise;
            bool movingRecently = Player.IsMoving || Player.WasMovingRecently;

            float hearingRange = loud ? 26f : ((Player.NoiseLevel > 0.2f || movingRecently) ? 16f : 5f);
            bool heard = distance <= hearingRange &&
                         (sameRoom || Player.NoiseLevel > 0.2f || movingRecently || overstayNoise);
            if (overstayNoise && distance <= 40f)
            {
                heard = true;
            }

            bool nearbyMovement = adjacent && movingRecently && distance <= 18f;
            bool recentlyAlerted = State == OniState.Chase ||
                                   (lastKnownPlayerRoom != null && Time.time - lastKnownAt <= 2f);
            bool keepChasing = recentlyAlerted && (heard || nearbyMovement);
            bool sensed = visible || sameRoom || heard || nearbyMovement;
            canSeePlayer = visible;

            if (sensed)
            {
                NotePlayerSensed(playerRoom);

                if (visible || sameRoom || loud || keepChasing)
                {
                    SetState(OniState.Chase);
                    if (playerRoom == null)
                    {
                        if (visible)
                        {
                            moveGoal = null;
                        }
                        else
                        {
                            moveGoal = moveGoal ?? lastKnownPlayerRoom;
                        }
                    }
                    else if (playerRoom == CurrentRoom)
                    {
                        moveGoal = null;
                    }
                    else
                    {
                        moveGoal = ChooseChaseGoal(playerRoom);
                    }
                }
                else
                {
                    SetState(OniState.Investigate);
                    moveGoal = lastKnownPlayerRoom;
                }

                return;
            }

            if (searchCenter != null && Time.time < searchUntil)
            {
                SetState(OniState.Investigate);
                UpdateSearchGoal();
                return;
            }

            float memoryAge = Time.time - lastKnownAt;
            if (lastKnownPlayerRoom != null && memoryAge <= ChaseMemorySeconds)
            {
                Room memoryTarget = lastKnownPlayerRoom;
                if (chaseGoal != null &&
                    chaseGoalForPlayerRoom == lastKnownPlayerRoom &&
                    chaseGoal != lastKnownPlayerRoom)
                {
                    memoryTarget = chaseGoal;
                }

                if (CurrentRoom == memoryTarget && memoryAge > 0.8f)
                {
                    SetState(OniState.Investigate);
                    if (searchCenter == null || Time.time >= searchUntil)
                    {
                        BeginSearch(memoryTarget);
                    }

                    UpdateSearchGoal();
                }
                else
                {
                    SetState(OniState.Chase);
                    moveGoal = memoryTarget;
                }

                return;
            }

            if (searchCenter != null)
            {
                searchCenter = null;
                searchUntil = 0f;
            }

            SetState(OniState.Patrol);
            UpdatePatrolGoal();
        }

        private void NotePlayerSensed(Room playerRoom)
        {
            if (playerRoom == null)
            {
                return;
            }

            if (lastKnownPlayerRoom != null && lastKnownPlayerRoom != playerRoom)
            {
                previousPlayerRoom = lastKnownPlayerRoom;
            }

            lastKnownPlayerRoom = playerRoom;
            lastKnownAt = Time.time;
            searchCenter = null;
            searchUntil = 0f;
        }

        private void SetState(OniState nextState)
        {
            if (State == nextState)
            {
                return;
            }

            State = nextState;

            if (nextState == OniState.Chase && Time.time >= nextAlertAt)
            {
                nextAlertAt = Time.time + 2.5f;
                if (GrayboxAudio.Instance != null)
                {
                    GrayboxAudio.Instance.PlayAlert();
                }
            }
        }

        private bool HasLineOfSight(float distance)
        {
            if (distance > SightRange)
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

        private Room ChooseChaseGoal(Room playerRoom)
        {
            if (playerRoom == null)
            {
                return lastKnownPlayerRoom;
            }

            if (chaseGoalForPlayerRoom != playerRoom || Time.time >= nextChaseDecisionAt)
            {
                chaseGoalForPlayerRoom = playerRoom;
                nextChaseDecisionAt = Time.time + PredictionInterval;

                Room nextGoal = playerRoom;
                float distance = Vector3.Distance(transform.position, Player.transform.position);
                if (Player.IsMoving && distance > 14f && Random.value < PredictionChance)
                {
                    Room predicted = PredictNextRoom();
                    if (predicted != null)
                    {
                        nextGoal = predicted;
                    }
                }

                chaseGoal = nextGoal;
            }

            return chaseGoal ?? playerRoom;
        }

        private Room PredictNextRoom()
        {
            if (lastKnownPlayerRoom == null ||
                previousPlayerRoom == null ||
                Time.time - lastKnownAt > 2f)
            {
                return null;
            }

            Vector3 movement = lastKnownPlayerRoom.Center - previousPlayerRoom.Center;
            movement.y = 0f;
            if (movement.sqrMagnitude < 0.01f)
            {
                return null;
            }

            Room best = null;
            float bestDot = 0.25f;
            foreach (Room neighbor in lastKnownPlayerRoom.Neighbors)
            {
                if (neighbor == previousPlayerRoom)
                {
                    continue;
                }

                Vector3 direction = neighbor.Center - lastKnownPlayerRoom.Center;
                direction.y = 0f;
                float dot = Vector3.Dot(direction.normalized, movement.normalized);
                if (dot > bestDot)
                {
                    bestDot = dot;
                    best = neighbor;
                }
            }

            return best;
        }

        private void BeginSearch(Room center)
        {
            searchCenter = center;
            searchUntil = Time.time + SearchSeconds;
            moveGoal = ChooseSearchGoal();
        }

        private void UpdateSearchGoal()
        {
            if (searchCenter == null)
            {
                return;
            }

            if (moveGoal == null || CurrentRoom == moveGoal)
            {
                moveGoal = ChooseSearchGoal();
            }
        }

        private Room ChooseSearchGoal()
        {
            if (searchCenter == null)
            {
                return null;
            }

            List<Room> nearby = new List<Room> { searchCenter };
            foreach (Room neighbor in searchCenter.Neighbors)
            {
                nearby.Add(neighbor);
                foreach (Room secondRing in neighbor.Neighbors)
                {
                    nearby.Add(secondRing);
                }
            }

            List<Room> candidates = new List<Room>();
            foreach (Room room in nearby)
            {
                if (room != CurrentRoom && !candidates.Contains(room))
                {
                    candidates.Add(room);
                }
            }

            if (candidates.Count == 0)
            {
                return CurrentRoom;
            }

            return candidates[Random.Range(0, candidates.Count)];
        }

        private void UpdatePatrolGoal()
        {
            if (moveGoal == null || CurrentRoom == moveGoal)
            {
                moveGoal = ChoosePatrolRoom();
            }
        }

        private Room ChoosePatrolRoom()
        {
            if (CurrentRoom == null)
            {
                return null;
            }

            List<Room> candidates = new List<Room>();
            Queue<Room> queue = new Queue<Room>();
            Dictionary<Room, int> distance = new Dictionary<Room, int>();

            queue.Enqueue(CurrentRoom);
            distance[CurrentRoom] = 0;

            while (queue.Count > 0)
            {
                Room room = queue.Dequeue();
                int roomDistance = distance[room];

                if (roomDistance >= 2 && roomDistance <= 6)
                {
                    candidates.Add(room);
                }

                if (roomDistance >= 6)
                {
                    continue;
                }

                foreach (Room neighbor in room.Neighbors)
                {
                    if (!distance.ContainsKey(neighbor))
                    {
                        distance[neighbor] = roomDistance + 1;
                        queue.Enqueue(neighbor);
                    }
                }
            }

            if (candidates.Count == 0)
            {
                if (CurrentRoom.Neighbors.Count == 0)
                {
                    return null;
                }

                return CurrentRoom.Neighbors[Random.Range(0, CurrentRoom.Neighbors.Count)];
            }

            return candidates[Random.Range(0, candidates.Count)];
        }

        private void Move()
        {
            Room playerRoom = PlayerPressure.CurrentRoom;
            bool directChase = State == OniState.Chase &&
                               (playerRoom == CurrentRoom || (canSeePlayer && playerRoom == null));
            if (directChase)
            {
                MoveToward(Player.transform.position, ChaseSpeed);
                return;
            }

            if (moveGoal == null)
            {
                return;
            }

            if (CurrentRoom == moveGoal)
            {
                if (State == OniState.Patrol)
                {
                    moveGoal = ChoosePatrolRoom();
                }
                else if (State == OniState.Investigate)
                {
                    moveGoal = ChooseSearchGoal();
                }

                if (moveGoal == null || CurrentRoom == moveGoal)
                {
                    return;
                }
            }

            Room step = NextRoomToward(CurrentRoom, moveGoal);
            if (step == null)
            {
                return;
            }

            if (Vector3.Distance(transform.position, step.Center) < 0.3f)
            {
                CurrentRoom = step;
                return;
            }

            float speed = State == OniState.Chase
                ? ChaseSpeed
                : (State == OniState.Investigate ? InvestigateSpeed : PatrolSpeed);
            MoveToward(step.Center, speed);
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

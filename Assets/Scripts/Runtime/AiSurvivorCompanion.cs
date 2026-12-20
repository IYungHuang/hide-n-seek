using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>High-level autonomous behavior state of the third-person AI companion survivor.</summary>
    public enum CompanionState
    {
        Follow,
        Explore,
        Evade,
        Struggle,
        KnockedDown,
        Disabled
    }

    /// <summary>
    /// Autonomous third-person AI Companion / Observer Survivor driven through a real <see cref="PlayerRig"/>,
    /// <see cref="PlayerController"/>, <see cref="PlayerBodyView"/>, and <see cref="AiSurvivorInputSource"/>.
    /// Allows single-player users to observe third-person survivor animations, Oni locomotion, doorway pushing,
    /// and real Oni grab/struggle/release cycles without enabling split-screen or altering single-player rules.
    ///
    /// Runtime hotkeys (single-player):
    /// - [F7]: Toggle companion visibility & active simulation.
    /// - [F8]: Summon companion to a clear spot near Player 1.
    /// </summary>
    [DefaultExecutionOrder(-10)]
    public sealed class AiSurvivorCompanion : MonoBehaviour
    {
        /// <summary>Distance at which the companion detects an active Oni and enters Evade.</summary>
        public const float ThreatDetectRadius = 12.0f;

        /// <summary>Hysteresis distance at which an evading companion considers the threat cleared.</summary>
        public const float ThreatClearRadius = 15.0f;

        /// <summary>Comfortable follow spacing from Player 1 so the companion never crowds the camera.</summary>
        public const float MinFollowSpacing = 2.8f;
        public const float MaxFollowSpacing = 4.5f;

        /// <summary>Seconds before a downed companion auto-revives near Player 1 so observation can continue.</summary>
        public const float RespawnDelaySeconds = 4.5f;

        public PlayerRig Rig { get; private set; }
        public AiSurvivorInputSource InputSource { get; private set; }
        public CompanionState State { get; private set; } = CompanionState.Follow;
        public OniController NearestThreat { get; private set; }
        public float NearestThreatDistance { get; private set; } = float.MaxValue;
        public bool CompanionActive { get; private set; } = true;

        private Vector3 currentWaypoint;
        private bool hasWaypoint;
        private float waypointPauseUntil;
        private float nextExplorePickAt;
        private float p1IdleSeconds;
        private float crouchUntil;
        private bool wantCrouch;
        private float struggleJumpCooldown;
        private float glancePhase;
        private float respawnTimer;

        // Anti-stuck state
        private Vector3 stuckCheckPos;
        private float stuckCheckTime;
        private float unstuckUntil;
        private float unstuckSide = 1f;
        private int consecutiveStucks;

        private System.Random rng;

        public void Setup(PlayerRig rig, AiSurvivorInputSource inputSource, int seed = 1337)
        {
            Rig = rig;
            InputSource = inputSource;
            rng = new System.Random(seed);
            stuckCheckPos = transform.position;
            stuckCheckTime = Time.time;
            CompanionActive = true;
            State = CompanionState.Follow;
        }

        /// <summary>Resets internal AI timers and waypoints after a round/floor reset.</summary>
        public void ResetBrain()
        {
            hasWaypoint = false;
            waypointPauseUntil = 0f;
            nextExplorePickAt = Time.time + 1.0f;
            p1IdleSeconds = 0f;
            crouchUntil = 0f;
            wantCrouch = false;
            unstuckUntil = 0f;
            consecutiveStucks = 0;
            respawnTimer = 0f;
            stuckCheckPos = transform.position;
            stuckCheckTime = Time.time;
            State = CompanionActive ? CompanionState.Follow : CompanionState.Disabled;
            InputSource?.Clear();
        }

        private void Update()
        {
            GrayboxGame game = GrayboxGame.Instance;
            if (game == null || Rig == null || Rig.Controller == null || InputSource == null)
            {
                return;
            }

            // Runtime hotkeys (only in single-player during active unpaused play)
            if (game.Players.Count == 1 && game.IsPlaying && !game.IsPaused)
            {
                if (Input.GetKeyDown(KeyCode.F7))
                {
                    ToggleCompanion();
                }
                else if (Input.GetKeyDown(KeyCode.F8))
                {
                    SummonNearPlayer();
                }
            }

            if (!CompanionActive)
            {
                State = CompanionState.Disabled;
                InputSource.Clear();
                return;
            }

            if (!game.IsSimulationRunning)
            {
                InputSource.Clear();
                return;
            }

            // Auto-revive if downed by an Oni or fall so the user can keep observing interactions
            if (!Rig.IsActive)
            {
                State = CompanionState.KnockedDown;
                InputSource.Clear();
                respawnTimer += Time.deltaTime;
                if (respawnTimer >= RespawnDelaySeconds)
                {
                    respawnTimer = 0f;
                    ReviveNearPlayer();
                }
                return;
            }

            respawnTimer = 0f;

            // 1. Grab / Struggle state (highest priority — drives real GrabStruggle animation & physics)
            if (Rig.Grab != null && Rig.Grab.IsBusy)
            {
                if (Rig.Grab.IsHolding && Rig.Grab.GrabbedBy != null)
                {
                    State = CompanionState.Struggle;
                    TickStruggle(Rig.Grab.GrabbedBy);
                }
                else
                {
                    State = CompanionState.KnockedDown;
                    InputSource.Clear();
                }
                return;
            }

            // 2. Scan for nearby Oni threats
            EvaluateThreat(game);
            float threatRadius = State == CompanionState.Evade ? ThreatClearRadius : ThreatDetectRadius;
            if (NearestThreat != null && NearestThreatDistance <= threatRadius)
            {
                State = CompanionState.Evade;
                TickEvade(game);
                return;
            }

            // 3. Follow / Explore relative to P1
            PlayerRig p1 = game.Players.Count > 0 ? game.Players[0] : null;
            if (p1 == null || p1.Controller == null)
            {
                InputSource.Clear();
                return;
            }

            TickFollowOrExplore(game, p1);
        }

        /// <summary>Toggles the AI companion on/off at runtime ([F7]).</summary>
        public void ToggleCompanion()
        {
            SetCompanionActive(!CompanionActive);
            GrayboxHUD hud = FindObjectOfType<GrayboxHUD>();
            hud?.ShowStatusToast(CompanionActive ? "[F7] 伴行倖存者：開啟" : "[F7] 伴行倖存者：隱藏");
        }

        /// <summary>Enables or disables the companion's body, physics, door registration, and Oni targeting.</summary>
        public void SetCompanionActive(bool active)
        {
            CompanionActive = active;
            if (Rig == null || Rig.Controller == null)
            {
                return;
            }

            GrayboxGame game = GrayboxGame.Instance;
            if (!active)
            {
                State = CompanionState.Disabled;
                InputSource?.Clear();
                Rig.Grab?.Clear();
                Rig.Controller.Frozen = true;
                Rig.Controller.SetBodyActive(false);
                SetVisualsVisible(false);
                if (Rig.Map != null)
                {
                    Rig.Map.RemoveDoorBody(Rig.Controller);
                }
                game?.SyncOniTargets();
            }
            else
            {
                Rig.Controller.Frozen = false;
                Rig.Controller.SetBodyActive(true);
                SetVisualsVisible(true);
                if (Rig.Map != null)
                {
                    Rig.Map.AddDoorBody(Rig.Controller);
                }
                if (!Rig.IsActive)
                {
                    ReviveNearPlayer();
                }
                ResetBrain();
                game?.SyncOniTargets();
            }
        }

        /// <summary>Teleports the companion to a clear spot near Player 1 ([F8]).</summary>
        public void SummonNearPlayer()
        {
            if (!CompanionActive)
            {
                SetCompanionActive(true);
            }

            ReviveNearPlayer();
            GrayboxHUD hud = FindObjectOfType<GrayboxHUD>();
            hud?.ShowStatusToast("[F8] 已召喚伴行倖存者到身邊");
        }

        /// <summary>Revives and places the companion at a clear spot 2.8–3.5 m from Player 1.</summary>
        public void ReviveNearPlayer()
        {
            GrayboxGame game = GrayboxGame.Instance;
            if (game == null || Rig == null || Rig.Controller == null)
            {
                return;
            }

            PlayerRig p1 = game.Players.Count > 0 ? game.Players[0] : null;
            Vector3 targetPos = p1 != null ? FindClearSpotNear(p1, game.Map) : Rig.Spawn;
            Rig.Spawn = targetPos;
            Rig.ResetForRound();
            // Ensure companion camera stays off after ResetForRound
            if (Rig.Camera != null)
            {
                Rig.Camera.enabled = false;
            }
            SetVisualsVisible(true);
            ResetBrain();
            game.SyncOniTargets();
        }

        private void SetVisualsVisible(bool visible)
        {
            if (Rig == null)
            {
                return;
            }

            if (Rig.BodyView != null)
            {
                Rig.BodyView.gameObject.SetActive(visible);
            }
            else if (Rig.Body != null)
            {
                Rig.Body.SetActive(visible);
            }
        }

        private void EvaluateThreat(GrayboxGame game)
        {
            NearestThreat = null;
            NearestThreatDistance = float.MaxValue;
            if (game.Onis == null)
            {
                return;
            }

            Vector3 myPos = Rig.Controller.PhysicalPosition;
            for (int i = 0; i < game.Onis.Count; i++)
            {
                OniController oni = game.Onis[i];
                if (oni == null || !oni.isActiveAndEnabled)
                {
                    continue;
                }

                float d = FlatDistance(myPos, oni.transform.position);
                if (d < NearestThreatDistance)
                {
                    NearestThreatDistance = d;
                    NearestThreat = oni;
                }
            }
        }

        private void TickStruggle(OniController oni)
        {
            Vector3 myPos = Rig.Controller.PhysicalPosition;
            Vector3 away = myPos - oni.transform.position;
            away.y = 0f;
            if (away.sqrMagnitude < 0.001f)
            {
                away = -transform.forward;
            }
            else
            {
                away.Normalize();
            }

            PlayerInputFrame frame = default;
            frame.MoveX = Mathf.Clamp(Vector3.Dot(away, transform.right), -1f, 1f);
            frame.MoveY = Mathf.Clamp(Vector3.Dot(away, transform.forward), -1f, 1f);
            frame.Sprint = true;

            struggleJumpCooldown -= Time.deltaTime;
            if (struggleJumpCooldown <= 0f)
            {
                frame.Jump = true;
                struggleJumpCooldown = 0.25f;
            }

            // Slight frantic head sway while struggling
            float lookYaw = Mathf.Sin(Time.time * 9f) * 35f * Time.deltaTime;
            frame.LookX = lookYaw / Mathf.Max(0.01f, Rig.Controller.MouseSensitivity);
            InputSource.SetFrame(in frame);
        }

        private void TickEvade(GrayboxGame game)
        {
            Vector3 myPos = Rig.Controller.PhysicalPosition;
            Vector3 oniPos = NearestThreat.transform.position;

            // Stand up immediately if crouched while evading
            bool needUncrouch = Rig.Controller.Posture == Posture.Crouch;
            wantCrouch = false;

            Vector3 fleeTarget = PickEvadeDestination(game.Map, myPos, oniPos);
            Vector3 moveDir = ComputeSteeredDirection(myPos, fleeTarget, out bool blocked);
            if (blocked)
            {
                // Fallback direct away vector
                Vector3 away = myPos - oniPos;
                away.y = 0f;
                if (away.sqrMagnitude > 0.01f)
                {
                    moveDir = away.normalized;
                }
            }

            bool hasStamina = Rig.Stamina == null || Rig.Stamina.EnsurePool().Ratio > 0.12f;
            bool sprint = NearestThreatDistance < 10.0f && hasStamina;

            // Glance slightly toward the Oni when at medium distance, otherwise look ahead
            Vector3 lookDir = moveDir;
            if (NearestThreatDistance > 5.5f)
            {
                glancePhase += Time.deltaTime;
                if (Mathf.Sin(glancePhase * 1.4f) > 0.72f)
                {
                    Vector3 toOni = oniPos - myPos;
                    toOni.y = 0f;
                    if (toOni.sqrMagnitude > 0.01f)
                    {
                        lookDir = Vector3.Slerp(moveDir, toOni.normalized, 0.45f);
                    }
                }
            }

            BuildAndSendLocomotionFrame(moveDir, lookDir, walk: false, sprint: sprint, toggleCrouch: needUncrouch, maxTurnDegPerSec: 240f);
        }

        private void TickFollowOrExplore(GrayboxGame game, PlayerRig p1)
        {
            Vector3 myPos = Rig.Controller.PhysicalPosition;
            Vector3 p1Pos = p1.Controller.PhysicalPosition;
            float distToP1 = FlatDistance(myPos, p1Pos);
            bool p1Moving = p1.Controller.PlanarVelocity.magnitude > 0.65f;

            if (p1Moving)
            {
                p1IdleSeconds = 0f;
            }
            else
            {
                p1IdleSeconds += Time.deltaTime;
            }

            // Case A: Too far from P1 -> Follow back toward P1's room
            if (distToP1 > 9.5f || (p1Moving && distToP1 > MaxFollowSpacing))
            {
                State = CompanionState.Follow;
                wantCrouch = false;
                hasWaypoint = false;

                Vector3 followTarget = ComputeRoomSteppedTarget(game.Map, myPos, p1Pos);
                Vector3 moveDir = ComputeSteeredDirection(myPos, followTarget, out _);
                bool catchUpSprint = distToP1 > 14.0f && (Rig.Stamina == null || Rig.Stamina.EnsurePool().Ratio > 0.25f);
                bool walk = distToP1 < 5.5f;
                bool needUncrouch = Rig.Controller.Posture == Posture.Crouch;
                BuildAndSendLocomotionFrame(moveDir, moveDir, walk: walk, sprint: catchUpSprint, toggleCrouch: needUncrouch, maxTurnDegPerSec: 170f);
                return;
            }

            // Case B: Too close to P1 -> Gently step aside so we never crowd P1's camera
            if (distToP1 < MinFollowSpacing - 0.5f)
            {
                State = CompanionState.Follow;
                Vector3 awayFromP1 = myPos - p1Pos;
                awayFromP1.y = 0f;
                if (awayFromP1.sqrMagnitude < 0.01f)
                {
                    awayFromP1 = p1.transform.right;
                }
                else
                {
                    awayFromP1.Normalize();
                }

                Vector3 lookAtP1 = (p1Pos - myPos);
                lookAtP1.y = 0f;
                if (lookAtP1.sqrMagnitude < 0.01f)
                {
                    lookAtP1 = transform.forward;
                }

                bool needUncrouch = Rig.Controller.Posture == Posture.Crouch;
                BuildAndSendLocomotionFrame(awayFromP1, lookAtP1.normalized, walk: true, sprint: false, toggleCrouch: needUncrouch, maxTurnDegPerSec: 130f);
                return;
            }

            // Case C: Comfortable observation distance -> Explore nearby points/doorways when P1 pauses
            State = CompanionState.Explore;

            if (!hasWaypoint || Time.time >= nextExplorePickAt)
            {
                PickExploreWaypoint(game.Map, myPos, p1Pos);
            }

            float distToWp = FlatDistance(myPos, currentWaypoint);
            if (distToWp < 0.9f)
            {
                // Reached waypoint: pause briefly and look around naturally
                if (waypointPauseUntil <= 0f)
                {
                    waypointPauseUntil = Time.time + RandomRange(1.2f, 2.4f);
                    // Occasionally crouch-inspect while paused so the user can observe crouch posture
                    if (rng != null && rng.NextDouble() < 0.35)
                    {
                        wantCrouch = true;
                        crouchUntil = Time.time + RandomRange(2.0f, 3.5f);
                    }
                }

                if (Time.time >= waypointPauseUntil)
                {
                    waypointPauseUntil = 0f;
                    PickExploreWaypoint(game.Map, myPos, p1Pos);
                }
                else
                {
                    // Idle look-around toward P1 or adjacent doorway
                    if (wantCrouch && Time.time >= crouchUntil)
                    {
                        wantCrouch = false;
                    }

                    bool toggleCrouch = (Rig.Controller.Posture == Posture.Crouch) != wantCrouch;
                    Vector3 scanDir = Quaternion.Euler(0f, Mathf.Sin(Time.time * 0.9f) * 35f, 0f) * (p1Pos - myPos);
                    scanDir.y = 0f;
                    if (scanDir.sqrMagnitude < 0.01f) scanDir = transform.forward;

                    BuildAndSendLocomotionFrame(Vector3.zero, scanDir.normalized, walk: true, sprint: false, toggleCrouch: toggleCrouch, maxTurnDegPerSec: 95f);
                    return;
                }
            }

            if (wantCrouch && Time.time >= crouchUntil)
            {
                wantCrouch = false;
            }

            bool crouchToggle = (Rig.Controller.Posture == Posture.Crouch) != wantCrouch;
            Vector3 navTarget = ComputeRoomSteppedTarget(game.Map, myPos, currentWaypoint);
            Vector3 dir = ComputeSteeredDirection(myPos, navTarget, out _);
            bool stroll = !wantCrouch && distToWp < 4.5f;
            BuildAndSendLocomotionFrame(dir, dir, walk: stroll, sprint: false, toggleCrouch: crouchToggle, maxTurnDegPerSec: 140f);
        }

        private void PickExploreWaypoint(RoomMap map, Vector3 myPos, Vector3 p1Pos)
        {
            waypointPauseUntil = 0f;
            nextExplorePickAt = Time.time + RandomRange(4.5f, 7.5f);
            hasWaypoint = true;

            if (map != null)
            {
                Room p1Room = map.Nearest(p1Pos);
                if (p1Room != null)
                {
                    // 45% chance to inspect a passable adjacent doorway / edge of neighboring room (within ~1 room of P1)
                    if (rng != null && rng.NextDouble() < 0.45 && p1Room.Neighbors.Count > 0)
                    {
                        List<Vector3> doorTargets = new List<Vector3>();
                        RoomId p1Id = RoomMap.ToId(p1Room);
                        for (int i = 0; i < p1Room.Neighbors.Count; i++)
                        {
                            Room neighbor = p1Room.Neighbors[i];
                            if (neighbor == null) continue;
                            Door door = map.GetDoorBetween(p1Id, RoomMap.ToId(neighbor));
                            if (IsPassableDoor(door))
                            {
                                // Step just through the doorway toward the neighbor room
                                Vector3 through = Vector3.Lerp(door.transform.position, neighbor.Center, 0.35f);
                                doorTargets.Add(through);
                            }
                        }

                        if (doorTargets.Count > 0)
                        {
                            currentWaypoint = doorTargets[rng.Next(doorTargets.Count)];
                            return;
                        }
                    }

                    // Otherwise pick an open spot inside P1's room at 2.8–4.8 m from P1
                    for (int attempt = 0; attempt < 6; attempt++)
                    {
                        float angle = RandomRange(0f, Mathf.PI * 2f);
                        float radius = RandomRange(2.0f, 4.6f);
                        Vector3 candidate = p1Room.Center + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                        if (FlatDistance(candidate, p1Pos) >= MinFollowSpacing && FlatDistance(candidate, myPos) >= 1.8f)
                        {
                            currentWaypoint = candidate;
                            return;
                        }
                    }
                }
            }

            // Fallback: ring around P1
            float fallbackAngle = RandomRange(0f, Mathf.PI * 2f);
            currentWaypoint = p1Pos + new Vector3(Mathf.Cos(fallbackAngle) * 3.5f, 0f, Mathf.Sin(fallbackAngle) * 3.5f);
        }

        private Vector3 PickEvadeDestination(RoomMap map, Vector3 myPos, Vector3 oniPos)
        {
            if (map != null)
            {
                Room myRoom = map.Nearest(myPos);
                if (myRoom != null && myRoom.Neighbors.Count > 0)
                {
                    RoomId myId = RoomMap.ToId(myRoom);
                    Room bestNeighbor = null;
                    Door bestDoor = null;
                    float bestScore = float.MinValue;

                    for (int i = 0; i < myRoom.Neighbors.Count; i++)
                    {
                        Room neighbor = myRoom.Neighbors[i];
                        if (neighbor == null) continue;
                        Door door = map.GetDoorBetween(myId, RoomMap.ToId(neighbor));
                        if (door != null && !IsPassableDoor(door))
                        {
                            continue;
                        }

                        float neighborDistFromOni = FlatDistance(neighbor.Center, oniPos);
                        float doorDistFromOni = door != null ? FlatDistance(door.transform.position, oniPos) : neighborDistFromOni;
                        float score = neighborDistFromOni + doorDistFromOni * 0.4f;
                        if (score > bestScore)
                        {
                            bestScore = score;
                            bestNeighbor = neighbor;
                            bestDoor = door;
                        }
                    }

                    if (bestNeighbor != null)
                    {
                        // Aim through the connecting door first if we haven't crossed it yet
                        if (bestDoor != null && FlatDistance(myPos, bestDoor.transform.position) > 1.3f)
                        {
                            return bestDoor.transform.position + (bestNeighbor.Center - bestDoor.transform.position).normalized * 1.2f;
                        }
                        return bestNeighbor.Center;
                    }
                }
            }

            Vector3 away = myPos - oniPos;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f)
            {
                away = transform.forward;
            }
            return myPos + away.normalized * 6.0f;
        }

        /// <summary>
        /// If the target is in a different room than the companion, returns the doorway leading toward that room
        /// (BFS over <see cref="Room.Neighbors"/>) so the companion walks cleanly through doorways instead of into walls.
        /// </summary>
        private Vector3 ComputeRoomSteppedTarget(RoomMap map, Vector3 myPos, Vector3 finalTarget)
        {
            if (map == null)
            {
                return finalTarget;
            }

            Room myRoom = map.Nearest(myPos);
            Room targetRoom = map.Nearest(finalTarget);
            if (myRoom == null || targetRoom == null || myRoom == targetRoom)
            {
                return finalTarget;
            }

            Room nextRoom = FindNextRoomStep(map, myRoom, targetRoom);
            if (nextRoom == null)
            {
                return finalTarget;
            }

            Door door = map.GetDoorBetween(RoomMap.ToId(myRoom), RoomMap.ToId(nextRoom));
            if (door != null && IsPassableDoor(door))
            {
                Vector3 doorPos = door.transform.position;
                Vector3 through = (nextRoom.Center - myRoom.Center);
                through.y = 0f;
                if (through.sqrMagnitude > 0.01f)
                {
                    through.Normalize();
                }
                return doorPos + through * 1.1f;
            }

            return nextRoom.Center;
        }

        private static Room FindNextRoomStep(RoomMap map, Room start, Room goal)
        {
            Queue<Room> queue = new Queue<Room>();
            Dictionary<Room, Room> firstStep = new Dictionary<Room, Room>();
            HashSet<Room> visited = new HashSet<Room> { start };

            RoomId startId = RoomMap.ToId(start);
            for (int i = 0; i < start.Neighbors.Count; i++)
            {
                Room n = start.Neighbors[i];
                if (n == null || visited.Contains(n)) continue;
                Door d = map.GetDoorBetween(startId, RoomMap.ToId(n));
                if (d != null && !IsPassableDoor(d)) continue;

                visited.Add(n);
                firstStep[n] = n;
                if (n == goal) return n;
                queue.Enqueue(n);
            }

            while (queue.Count > 0)
            {
                Room curr = queue.Dequeue();
                RoomId currId = RoomMap.ToId(curr);
                Room step = firstStep[curr];
                for (int i = 0; i < curr.Neighbors.Count; i++)
                {
                    Room n = curr.Neighbors[i];
                    if (n == null || visited.Contains(n)) continue;
                    Door d = map.GetDoorBetween(currId, RoomMap.ToId(n));
                    if (d != null && !IsPassableDoor(d)) continue;

                    visited.Add(n);
                    firstStep[n] = step;
                    if (n == goal) return step;
                    queue.Enqueue(n);
                }
            }

            return null;
        }

        private static bool IsPassableDoor(Door door)
        {
            return door != null && door.gameObject.activeSelf && !door.FacesNothing && !door.TutorialLocked;
        }

        private Vector3 ComputeSteeredDirection(Vector3 myPos, Vector3 target, out bool blocked)
        {
            blocked = false;
            Vector3 toTarget = target - myPos;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude < 0.04f)
            {
                return Vector3.zero;
            }

            Vector3 desired = toTarget.normalized;

            // Update anti-stuck timer
            if (Time.time - stuckCheckTime >= 0.6f)
            {
                float moved = FlatDistance(myPos, stuckCheckPos);
                stuckCheckPos = myPos;
                stuckCheckTime = Time.time;

                if (moved < 0.18f && State != CompanionState.Disabled)
                {
                    consecutiveStucks++;
                    unstuckSide = (consecutiveStucks % 2 == 0) ? 1f : -1f;
                    unstuckUntil = Time.time + 0.75f;
                    if (consecutiveStucks >= 3 && State == CompanionState.Explore)
                    {
                        hasWaypoint = false;
                        consecutiveStucks = 0;
                    }
                }
                else
                {
                    consecutiveStucks = 0;
                }
            }

            // Feeler obstacle avoidance (ignores Door.LeafLayer so we intentionally push through swing doors)
            int obstacleMask = GrayboxLayers.Queries & ~(1 << Door.LeafLayer);
            Vector3 eyeOrigin = myPos + Vector3.up * 0.9f;
            Vector3 leftDir = Quaternion.Euler(0f, -28f, 0f) * desired;
            Vector3 rightDir = Quaternion.Euler(0f, 28f, 0f) * desired;

            bool leftHit = ProbeObstacle(eyeOrigin, leftDir, 1.15f, obstacleMask);
            bool rightHit = ProbeObstacle(eyeOrigin, rightDir, 1.15f, obstacleMask);
            bool centerHit = ProbeObstacle(eyeOrigin, desired, 0.95f, obstacleMask);

            if (Time.time < unstuckUntil)
            {
                Vector3 lateral = Vector3.Cross(Vector3.up, desired) * unstuckSide;
                desired = (desired * 0.35f + lateral * 0.95f).normalized;
            }
            else if (leftHit && !rightHit)
            {
                desired = (desired + Vector3.Cross(Vector3.up, desired) * 0.75f).normalized;
            }
            else if (rightHit && !leftHit)
            {
                desired = (desired - Vector3.Cross(Vector3.up, desired) * 0.75f).normalized;
            }
            else if (centerHit && leftHit && rightHit)
            {
                blocked = true;
                desired = (Vector3.Cross(Vector3.up, desired) * unstuckSide).normalized;
            }

            return desired;
        }

        private bool ProbeObstacle(Vector3 origin, Vector3 direction, float distance, int mask)
        {
            if (!Physics.Raycast(origin, direction, out RaycastHit hit, distance, mask, QueryTriggerInteraction.Ignore))
            {
                return false;
            }

            if (hit.collider == null || hit.collider.transform.IsChildOf(transform))
            {
                return false;
            }

            // Do not treat doors or players as hard walls to steer away from
            if (hit.collider.GetComponentInParent<Door>() != null)
            {
                return false;
            }

            return true;
        }

        private void BuildAndSendLocomotionFrame(
            Vector3 worldMoveDir,
            Vector3 worldLookDir,
            bool walk,
            bool sprint,
            bool toggleCrouch,
            float maxTurnDegPerSec)
        {
            PlayerInputFrame frame = default;

            if (worldMoveDir.sqrMagnitude > 0.001f)
            {
                Vector3 flatMove = new Vector3(worldMoveDir.x, 0f, worldMoveDir.z).normalized;
                frame.MoveX = Mathf.Clamp(Vector3.Dot(flatMove, transform.right), -1f, 1f);
                frame.MoveY = Mathf.Clamp(Vector3.Dot(flatMove, transform.forward), -1f, 1f);
            }

            if (worldLookDir.sqrMagnitude > 0.001f)
            {
                Vector3 flatLook = new Vector3(worldLookDir.x, 0f, worldLookDir.z).normalized;
                float signedAngle = Vector3.SignedAngle(transform.forward, flatLook, Vector3.up);
                float maxStep = maxTurnDegPerSec * Time.deltaTime;
                float stepYaw = Mathf.Clamp(signedAngle, -maxStep, maxStep);
                float sens = Mathf.Max(0.01f, Rig.Controller.MouseSensitivity);
                frame.LookX = stepYaw / sens;
            }

            frame.Walk = walk && !sprint;
            frame.Sprint = sprint;
            frame.Crouch = toggleCrouch;

            InputSource.SetFrame(in frame);
        }

        private Vector3 FindClearSpotNear(PlayerRig p1, RoomMap map)
        {
            Vector3 p1Pos = p1.Controller.PhysicalPosition;
            Vector3 forward = p1.transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            forward.Normalize();

            float[] angles = { 0f, 35f, -35f, 75f, -75f, 120f, -120f, 180f };
            float radius = 3.0f;
            int mask = GrayboxLayers.Queries & ~(1 << Door.LeafLayer);

            for (int i = 0; i < angles.Length; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, angles[i], 0f) * forward;
                Vector3 candidate = p1Pos + dir * radius;
                candidate.y = p1Pos.y;

                // Ensure line from P1 to candidate isn't blocked by a wall
                if (Physics.Raycast(p1Pos + Vector3.up * 0.9f, dir, radius, mask, QueryTriggerInteraction.Ignore))
                {
                    continue;
                }

                // Ensure capsule space at candidate is clear
                Vector3 bot = candidate + Vector3.up * 0.45f;
                Vector3 top = candidate + Vector3.up * 1.55f;
                if (!Physics.CheckCapsule(bot, top, 0.35f, mask, QueryTriggerInteraction.Ignore))
                {
                    return candidate;
                }
            }

            // Fallback: P1's current room center or right next to P1
            if (map != null)
            {
                Room r = map.Nearest(p1Pos);
                if (r != null)
                {
                    return r.Center + Vector3.up * 0.1f;
                }
            }

            return p1Pos + forward * 2.0f;
        }

        private float RandomRange(float min, float max)
        {
            if (rng == null)
            {
                return (min + max) * 0.5f;
            }
            return min + (float)rng.NextDouble() * (max - min);
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}

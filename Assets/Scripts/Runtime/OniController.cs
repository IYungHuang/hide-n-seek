using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>Engine adapter for <see cref="OniBrain"/>: measures the world, executes the brain's intent, applies catch damage.</summary>
    public class OniController : MonoBehaviour, IDoorBody
    {
        // Speeds are 10% under the original 2.8 / 3.6 / 5.1, so a player who keeps running (4.6 m/s) is not caught up with.
        public float PatrolSpeed = 2.52f;
        public float InvestigateSpeed = 3.24f;
        public float ChaseSpeed = 4.59f;
        public float CatchCooldown = 1.3f;
        public float DetectionInterval = 0.1f;
        public float JammedDoorSpeedFactor = 0.25f;

        /// <summary>How quickly the oni turns toward where it wants to go, moving or not (per second; 0 freezes its facing).</summary>
        public float TurnSharpness = 12f;

        /// <summary>Sight, hearing and scan numbers. Public so tests and tuning can adjust them per oni.</summary>
        public OniTuning Tuning = new OniTuning();

        /// <summary>The numbers the rules use for this character. A model swap changes these, not the code.</summary>
        public BodySpec Body = BodySpec.Oni();

        /// <summary>How tall the body is right now; it crouches to get under low things.</summary>
        public PostureState PostureState => posture ?? (posture = new PostureState(Body));

        public float CurrentHeight => PostureState.Height;

        /// <summary>Where the oni looks from.</summary>
        public Vector3 EyePosition =>
            transform.position + Vector3.up * (Body.EyeHeight * Body.Scale(CurrentHeight)) + transform.forward * Body.EyeForward;

        public Room CurrentRoom { get; private set; }
        public OniState State => brain != null ? brain.State : OniState.Patrol;
        public bool IsChasing => State == OniState.Chase;
        /// <summary>The oni currently sees at least one player.</summary>
        public bool CanSeePlayer => canSeePlayer;
        public bool IsScanning { get; private set; }

        /// <summary>Standing still on purpose at an ambush spot.</summary>
        public bool IsHolding { get; private set; }

        public OniIntent LastIntent { get; private set; }

        /// <summary>True once the oni stands at its exact ambush spot (the hold timer runs from then).</summary>
        public bool IsAtAmbushSpot { get; private set; }

        /// <summary>The oni's wind: a long chase leaves it spent and slow.</summary>
        public OniStamina Stamina { get; } = new OniStamina();

        /// <summary>How much the oni can still give: a spent oni has nothing left (it drops to its walk).</summary>
        public float CurrentEffort => Stamina.IsExhausted ? 0f : 1f;

        /// <summary>Chase speed right now: a spent oni only manages a patrol walk.</summary>
        public float CurrentChaseSpeed => Effort.TopSpeed(PatrolSpeed, ChaseSpeed, CurrentEffort);

        public Vector3 Velocity { get; private set; }

        /// <summary>The horizontal speed the body is carrying (y is 0); inertia changes it a little each frame.</summary>
        public Vector3 PlanarVelocity => new Vector3(planar.X, 0f, planar.Z);

        /// <summary>What the views were last told this oni is doing.</summary>
        public CharacterPose Pose { get; private set; }

        Vector3 IDoorBody.Position => transform.position;
        Vector3 IDoorBody.Velocity => Velocity;

        // A wedged oni that only presses must let the door relax (see D-040), so it counts by what it achieves.
        Vector3 IDoorBody.Pressing => Velocity;
        float IDoorBody.PushLoudness => DoorImpact.Loudness(Body.Mass * planar.Length);
        float IDoorBody.Radius => Body.Radius;

        public void TakeDoorImpulse(float newtonSeconds)
        {
            float speed = planar.Length;
            float loss = DoorImpact.SpeedLoss(newtonSeconds, Body.Mass, speed);
            if (speed > 0f && loss > 0f)
            {
                float scale = (speed - loss) / speed;
                planar = new Planar(planar.X * scale, planar.Z * scale);
            }
        }

        private readonly List<PlayerObservation> observations = new List<PlayerObservation>(2);
        private IReadOnlyList<PlayerRig> players;
        private bool[] seen = new bool[0];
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
        private ICharacterView[] views;
        private float lastYaw;
        private Planar planar;
        private Vector3 pressing;
        private PostureState posture;
        private readonly Dictionary<Room, RoomNavGrid> grids = new Dictionary<Room, RoomNavGrid>();
        private int gridVersion = -1;
        private float gridRadius;
        private float gridStand;
        private float gridCrouch;
        private Vector3 waypoint;
        private Vector3 waypointFor;
        private Room waypointRoom;
        private float nextReplanAt;

        /// <summary>Seconds between route updates while props are in the way.</summary>
        public float ReplanInterval = 0.2f;

        /// <summary>Crouched, the oni creeps at this share of the speed it wants.</summary>
        public float CrouchSpeedFactor = 0.4f;

        /// <summary>How far ahead (beyond its radius) the oni starts ducking for a low way: a full bend at chase speed covers about 2.3 m.</summary>
        public float CrouchLookAhead = 3f;

        /// <summary>Still too tall this close (beyond its radius) to a low way, the oni stops pushing and waits for its bend.</summary>
        public float CrouchBrakeDistance = 1f;

        /// <summary>The oni only straightens up with this much spare headroom, so it does not bob at a passage mouth.</summary>
        public float StandMargin = 0.3f;

        private float appliedHeight = -1f;
        private Vector3 steerPoint;

        public void Setup(
            IReadOnlyList<PlayerRig> playerRigs,
            RoomMap roomMap,
            Room startRoom,
            IRandom random,
            OniIntel intel,
            int oniId)
        {
            players = playerRigs;
            seen = new bool[playerRigs.Count];
            map = roomMap;
            startingRoom = startRoom;
            brain = new OniBrain(roomMap.Layout, random, Tuning, intel, oniId);

            // A trigger shape used only to measure and undo overlap with walls; it never blocks the player or rays.
            bodyShape = gameObject.AddComponent<CapsuleCollider>();
            bodyShape.isTrigger = true;
            bodyShape.radius = Body.Radius;
            bodyShape.height = Body.Height;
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
            PostureState.Snap(Posture.Stand);
            appliedHeight = CurrentHeight;
            Stamina.Reset();
            System.Array.Clear(seen, 0, seen.Length);

            if (startingRoom != null)
            {
                brain.Reset(RoomMap.ToId(startingRoom));
                transform.position = startingRoom.Center + Vector3.up * 1f;
            }

            lastPosition = transform.position;
            Velocity = Vector3.zero;
            planar = default;
            pressing = Vector3.zero;
        }

        private void Update()
        {
            if (brain == null || players == null || players.Count == 0)
            {
                return;
            }

            if (GrayboxGame.Instance != null && !GrayboxGame.Instance.IsSimulationRunning)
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
            Stamina.Tick(Time.deltaTime, intent.State == OniState.Chase);
            if (!intent.Hold)
            {
                IsAtAmbushSpot = false;
            }

            pressing = Vector3.zero;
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

            UpdatePosture(intent);
            Drive();
            Vector3 beforeScenery = transform.position;
            ResolveScenery();
            KeepOnlyWhatMoved(beforeScenery);
            TryCatch();

            if (Time.deltaTime > 0f)
            {
                Velocity = (transform.position - lastPosition) / Time.deltaTime;
            }

            lastPosition = transform.position;
            SendPose();
        }

        /// <summary>Finds the views under this oni again, e.g. after one was added or removed.</summary>
        public void RefreshViews()
        {
            views = GetComponentsInChildren<ICharacterView>(true);
        }

        private void SendPose()
        {
            if (views == null)
            {
                RefreshViews();
            }

            float yaw = transform.eulerAngles.y;
            float dt = Time.deltaTime;
            Vector3 flat = new Vector3(Velocity.x, 0f, Velocity.z);
            Pose = new CharacterPose
            {
                Mode = CharacterPoses.ForOni(State, Stamina.IsExhausted),
                Speed01 = CharacterPoses.Speed01(flat.magnitude, ChaseSpeed),
                TurnRate = dt > 0f ? Mathf.DeltaAngle(lastYaw, yaw) / dt : 0f,
                Posture = PostureState.Target,
                Height = CurrentHeight
            };
            lastYaw = yaw;

            CharacterPose pose = Pose;
            for (int i = 0; i < views.Length; i++)
            {
                views[i].Apply(in pose, dt);
            }
        }

        private void Observe()
        {
            if (Time.time >= nextVisionAt)
            {
                nextVisionAt = Time.time + DetectionInterval;
                canSeePlayer = false;
                for (int i = 0; i < players.Count; i++)
                {
                    seen[i] = players[i].IsActive && EvaluateSight(players[i]);
                    canSeePlayer |= seen[i];
                }
            }

            // Out and escaped players are not in the maze any more: the brain only hears about the ones still in it.
            observations.Clear();
            for (int i = 0; i < players.Count; i++)
            {
                PlayerRig rig = players[i];
                if (!rig.IsActive)
                {
                    continue;
                }

                PlayerController player = rig.Controller;
                observations.Add(new PlayerObservation
                {
                    PlayerId = rig.Id,
                    Room = RoomMap.ToId(map.Nearest(rig.transform.position)),
                    Distance = FlatDistance(rig.transform.position),
                    Visible = seen[i],
                    Walled = IsWalledOff(rig),
                    Moving = player.IsMoving,
                    MovingRecently = MovesAudibly(player),
                    Sprinting = player.IsSprinting,
                    LandingNoisy = IsLoudMoment(player),
                    Overstay = rig.Pressure.IsOverstay,
                    NoiseLevel = player.NoiseLevel
                });
            }
        }

        /// <summary>
        /// Moving in a way the oni can hear nearby. Walking and creeping crouched are silent: they must not trigger the
        /// senses running does. A slide is heard.
        /// </summary>
        public static bool MovesAudibly(PlayerController player) =>
            (player.IsMoving && player.CurrentGait != Gait.Walk && player.CurrentGait != Gait.Crouch) ||
            player.IsSliding || player.WasMovingRecently;

        /// <summary>A sudden loud moment that carries far: a landing, or the start of a slide.</summary>
        public static bool IsLoudMoment(PlayerController player) => player.IsLandingNoisy || player.IsSlideNoisy;

        private float FlatDistance(Vector3 other)
        {
            float dx = other.x - transform.position.x;
            float dz = other.z - transform.position.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Something solid (a wall, a closed door leaf) lies between the oni's eyes and this player's chest.</summary>
        private bool IsWalledOff(PlayerRig target)
        {
            Vector3 eye = EyePosition;
            Vector3 chest = target.Controller.ChestPoint;
            return Physics.Linecast(eye, chest, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore) &&
                   hit.collider.GetComponentInParent<PlayerRig>() != target;
        }

        /// <summary>Whether the oni sees the first player still in the maze.</summary>
        public bool EvaluateSight()
        {
            foreach (PlayerRig rig in players)
            {
                if (rig.IsActive)
                {
                    return EvaluateSight(rig);
                }
            }

            return false;
        }

        /// <summary>One rule for seeing: the player is inside the vision cone and nothing (wall, door leaf, another player) is in the way.</summary>
        public bool EvaluateSight(PlayerRig target)
        {
            Vector3 eye = EyePosition;
            Vector3 head = target.Controller.SightPoint;
            Vector3 facing = transform.forward;

            if (!VisionCone.Contains(
                    eye.x, eye.z, facing.x, facing.z, head.x, head.z,
                    Tuning.VisionHalfAngleDegrees, Tuning.VisionRange))
            {
                return false;
            }

            if (Physics.Linecast(eye, head, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore))
            {
                return hit.collider.GetComponentInParent<PlayerRig>() == target;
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
        private static bool OpenedWide(Collider leaf)
        {
            Door door = leaf.GetComponentInParent<Door>();
            return door != null && Mathf.Abs(door.Angle) >= 30f;
        }

        private void ResolveScenery()
        {
            if (bodyShape == null)
            {
                return;
            }

            if (bodyShape.radius != Body.Radius || bodyShape.height != CurrentHeight)
            {
                bodyShape.radius = Body.Radius;
                bodyShape.height = CurrentHeight;
            }

            for (int pass = 0; pass < 2; pass++)
            {
                Vector3 position = transform.position;
                float half = Mathf.Max(0f, CurrentHeight * 0.5f - Body.Radius);
                int count = Physics.OverlapCapsuleNonAlloc(
                    position + Vector3.up * -half, position + Vector3.up * half, Body.Radius, sceneryHits, ~0, QueryTriggerInteraction.Ignore);
                bool moved = false;
                for (int i = 0; i < count; i++)
                {
                    Collider other = sceneryHits[i];
                    // Walls and posts always stop the oni; a door leaf only does while it is solid (jammed by something behind it).
                    // An already swung-open leaf is a plank sticking out of the doorway: the oni slides along it. A closed one it still has to push.
                    bool solidLeaf = other.name.StartsWith("Leaf") &&
                                     (other.gameObject.layer != Door.LeafLayer || OpenedWide(other));
                    if (!other.name.StartsWith("Wall") && !other.name.StartsWith("DoorPost") && !other.name.StartsWith("Prop") && !solidLeaf)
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
                float arrive = BodyMotion.ApproachSpeed(PatrolSpeed * SpeedFactor(), toSpot.magnitude - 0.2f, 180f, Body.BrakeForce / Body.Mass);
                MoveToward(spot, arrive);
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
            float factor = 1f;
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
                PlayerRig pursued = PursuedPlayer(intent.TargetPlayerId);
                if (pursued != null)
                {
                    MoveToward(pursued.transform.position, CurrentChaseSpeed * SpeedFactor());
                }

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
                ? CurrentChaseSpeed
                : Effort.TopSpeed(PatrolSpeed, intent.State == OniState.Investigate ? InvestigateSpeed : PatrolSpeed, CurrentEffort);
            speed *= SpeedFactor();
            if (target != next.Center)
            {
                // Heading for a doorway: arrive no faster than the turn into the next room allows.
                Vector3 toDoor = target - transform.position;
                Vector3 onward = next.Center - target;
                toDoor.y = 0f;
                onward.y = 0f;
                speed = BodyMotion.ApproachSpeed(speed, toDoor.magnitude, Vector3.Angle(toDoor, onward), Body.BrakeForce / Body.Mass);
            }

            MoveToward(target, speed);
        }

        /// <summary>Wants to head for <paramref name="target"/> at <paramref name="speed"/>; <see cref="Drive"/> does the moving.</summary>
        private void MoveToward(Vector3 target, float speed)
        {
            target = Steer(target);
            Vector3 direction = target - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.001f)
            {
                return;
            }

            // A body that cannot (or need not) move still turns to face where it wants to go.
            if (speed > 0f)
            {
                pressing = direction.normalized * speed;
            }

            transform.rotation = Quaternion.Slerp(
                transform.rotation,
                Quaternion.LookRotation(direction.normalized),
                TurnSharpness * Time.deltaTime
            );
        }

        /// <summary>
        /// The point to head for on the way to <paramref name="target"/>: the target itself unless props in this room are
        /// in the way. An empty room never builds a grid, so it moves exactly as it always has.
        /// </summary>
        private Vector3 Steer(Vector3 target)
        {
            RoomNavGrid grid = GridFor(CurrentRoom);
            steerPoint = target;
            if (grid == null)
            {
                return target;
            }

            Vector3 flatTarget = new Vector3(target.x, 0f, target.z);
            if (CurrentRoom != waypointRoom || Time.time >= nextReplanAt || (flatTarget - waypointFor).sqrMagnitude > 0.25f)
            {
                waypointRoom = CurrentRoom;
                waypointFor = flatTarget;
                nextReplanAt = Time.time + ReplanInterval;
                grid.NextWaypoint(transform.position.x, transform.position.z, target.x, target.z, out float wx, out float wz);
                waypoint = new Vector3(wx, 0f, wz);
            }

            // Passing the waypoint before the next replan: aim straight once the way is clear.
            steerPoint = grid.StraightClear(transform.position.x, transform.position.z, target.x, target.z)
                ? target
                : new Vector3(waypoint.x, target.y, waypoint.z);
            return steerPoint;
        }

        /// <summary>
        /// Ducks for low ways ahead and for a target below its standing grab, straightens up only with spare headroom, and
        /// keeps its feet where they are while the height changes. A body still too tall at a low way stops pushing.
        /// </summary>
        private void UpdatePosture(OniIntent intent)
        {
            RoomNavGrid grid = GridFor(CurrentRoom);
            Vector3 position = transform.position;
            float overhead = grid != null ? grid.ClearanceAt(position.x, position.z) : float.MaxValue;
            bool lowAhead = grid != null && LowAhead(grid, Body.Radius + CrouchLookAhead);
            bool lowTarget = false;
            if (intent.PursueDirect)
            {
                PlayerRig pursued = PursuedPlayer(intent.TargetPlayerId);
                lowTarget = pursued != null &&
                            FlatDistance(pursued.transform.position) <= Body.CatchReach + 0.5f &&
                            !IsWalledOff(pursued) &&
                            pursued.Controller.CurrentHeight < Body.GrabLow;
            }

            if (lowAhead || lowTarget || overhead < Body.Height)
            {
                PostureState.Set(Posture.Crouch);
            }
            else if (overhead >= Body.Height + StandMargin && (grid == null || !grid.NeedsCrouch(position.x, position.z, Body.Radius + StandMargin)))
            {
                PostureState.Set(Posture.Stand);
            }

            PostureState.Tick(Time.deltaTime, overhead);
            ApplyHeight();

            if (PostureState.IsLow)
            {
                pressing *= CrouchSpeedFactor;
            }

            if (grid != null && CurrentHeight > Body.CrouchHeight + 0.05f && LowAhead(grid, Body.Radius + CrouchBrakeDistance))
            {
                pressing = Vector3.zero;
            }
        }

        /// <summary>A cell too low to stand in lies on the way to where the oni is heading, within <paramref name="distance"/>.</summary>
        private bool LowAhead(RoomNavGrid grid, float distance)
        {
            Vector3 position = transform.position;
            Vector3 way = steerPoint - position;
            way.y = 0f;
            float length = Mathf.Min(distance, way.magnitude);
            Vector3 direction = way.sqrMagnitude > 0.0001f ? way.normalized : transform.forward;
            for (float along = 0f; along <= length; along += 0.25f)
            {
                Vector3 point = position + direction * along;
                if (grid.NeedsCrouch(point.x, point.z, Body.Radius))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The pivot is the body's centre: moving it with the height keeps the feet where they were.</summary>
        private void ApplyHeight()
        {
            float height = CurrentHeight;
            if (appliedHeight < 0f)
            {
                appliedHeight = height;
            }

            if (Mathf.Abs(height - appliedHeight) > 0.0001f)
            {
                transform.position += Vector3.up * ((height - appliedHeight) * 0.5f);
                appliedHeight = height;
            }
        }

        /// <summary>This body's grid for a room with props, rebuilt when props or the body change; null for an empty room.</summary>
        private RoomNavGrid GridFor(Room room)
        {
            if (room == null || map == null)
            {
                return null;
            }

            if (gridVersion != map.PropVersion || gridRadius != Body.Radius || gridStand != Body.Height || gridCrouch != Body.CrouchHeight)
            {
                grids.Clear();
                gridVersion = map.PropVersion;
                gridRadius = Body.Radius;
                gridStand = Body.Height;
                gridCrouch = Body.CrouchHeight;
                waypointRoom = null;
            }

            if (grids.TryGetValue(room, out RoomNavGrid grid))
            {
                return grid;
            }

            IReadOnlyList<PropBox> props = map.PropsIn(RoomMap.ToId(room));
            grid = props.Count == 0
                ? null
                : new RoomNavGrid(room.Center.x, room.Center.z, room.Size + 1f, props, Body.Radius, Body.Height, Body.CrouchHeight);
            grids[room] = grid;
            return grid;
        }

        /// <summary>Inertia: the carried speed chases what the oni wants, and the oni moves by what it carries.</summary>
        private void Drive()
        {
            planar = BodyMotion.Step(
                planar, new Planar(pressing.x, pressing.z), Body.Mass,
                Effort.DriveForce(Body.DriveForce, CurrentEffort), Body.BrakeForce, Time.deltaTime);
            transform.position += PlanarVelocity * Time.deltaTime;
        }

        /// <summary>A wall that pushed the oni back also took the speed it was carrying into it.</summary>
        private void KeepOnlyWhatMoved(Vector3 beforeScenery)
        {
            if (Time.deltaTime <= 0f || (transform.position - beforeScenery).sqrMagnitude < 1e-8f)
            {
                return;
            }

            Vector3 start = beforeScenery - PlanarVelocity * Time.deltaTime;
            Vector3 moved = (transform.position - start) / Time.deltaTime;
            Planar actual = new Planar(moved.x, moved.z);
            float carried = planar.Length;
            if (actual.Length > carried && actual.Length > 0f)
            {
                float scale = carried / actual.Length;
                actual = new Planar(actual.X * scale, actual.Z * scale);
            }

            planar = actual;
        }

        /// <summary>The brain's target if it is still in the maze, otherwise the nearest player that is.</summary>
        private PlayerRig PursuedPlayer(int targetId)
        {
            PlayerRig nearest = null;
            float nearestDistance = float.MaxValue;
            foreach (PlayerRig rig in players)
            {
                if (!rig.IsActive)
                {
                    continue;
                }

                if (rig.Id == targetId)
                {
                    return rig;
                }

                float distance = FlatDistance(rig.transform.position);
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearest = rig;
                }
            }

            return nearest;
        }

        /// <summary>
        /// Whether a grab would land on this player: within reach, and the body overlaps the heights the grab sweeps.
        /// Both are measured from the floor. The grab only drops once the oni has (nearly) finished crouching, so a fast
        /// slide gets under an oni that has only started to bend.
        /// </summary>
        private bool GrabReaches(PlayerRig rig)
        {
            bool crouched = CurrentHeight <= Body.CrouchHeight + 0.1f;
            float scale = crouched ? Body.Scale(CurrentHeight) : 1f;
            return CatchRules.InReach(
                FlatDistance(rig.transform.position), Body.CatchReach,
                Body.GrabLow * scale, Body.GrabHigh * scale,
                0f, rig.Controller.CurrentHeight);
        }

        private void TryCatch()
        {
            if (Time.time < nextCatchAt)
            {
                return;
            }

            foreach (PlayerRig rig in players)
            {
                if (!rig.IsActive || !GrabReaches(rig) || IsWalledOff(rig))
                {
                    continue;
                }

                if (rig.Health.TakeDamage(1, "oni"))
                {
                    nextCatchAt = Time.time + CatchCooldown;
                    return;
                }
            }
        }
    }
}

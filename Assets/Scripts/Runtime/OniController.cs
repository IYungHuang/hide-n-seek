using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>Engine adapter for <see cref="OniBrain"/>: measures the world, executes the brain's intent, applies catch damage.</summary>
    public class OniController : MonoBehaviour, IPushSource, IDoorBody, IPhysicalBody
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

        /// <summary>The numbers of the low-passage game: how long to wait at a far mouth, how far outside it to stand.</summary>
        public PassageTuning Passage = new PassageTuning();

        /// <summary>This oni's own passage plan for the player it last found in a crawl; null until setup.</summary>
        public PassageGame PassagePlay { get; private set; }

        /// <summary>The numbers the rules use for this character. A model swap changes these, not the code.</summary>
        public BodySpec Body = BodySpec.Oni();
        public DamageTuning DamageTuning = new DamageTuning();
        public ContactTuning ContactTuning = new ContactTuning();
        public GrabStyleTuning GrabStyleTuning = new GrabStyleTuning();
        public ShoveTuning Shove = new ShoveTuning();

        /// <summary>Seconds after a graze before the next reach (a full grab uses <see cref="CatchCooldown"/>).</summary>
        public float GrazeCooldown = 1.0f;

        /// <summary>How tall the body is right now; it crouches to get under low things.</summary>
        public PostureState PostureState => posture ?? (posture = new PostureState(Body));

        public float CurrentHeight => PostureState.Height;

        /// <summary>Where the oni looks from.</summary>
        public Vector3 EyePosition =>
            PhysicalPosition + Vector3.up * (Body.EyeHeight * Body.Scale(CurrentHeight)) + transform.forward * Body.EyeForward;

        public Room CurrentRoom { get; private set; }

        /// <summary>This oni's own memory of the run (belief, habits, passage habits); never shared with another oni.</summary>
        public OniIntel Intel => brain?.Intel;

        /// <summary>This oni's own cognitive map of the floor (complete until a reconfiguration, then explored live).</summary>
        public OniCognitiveMap CognitiveMap => cognitiveMap;

        public OniState State => brain != null ? brain.State : OniState.Patrol;
        public bool IsChasing => State == OniState.Chase;
        public bool IsExploring => brain != null && brain.IsExploring;
        /// <summary>The oni currently sees at least one player.</summary>
        public bool CanSeePlayer => canSeePlayer;
        public int OniId { get; private set; }
        public OniArchetype Archetype { get; private set; } = OniArchetype.Standard;
        /// <summary>How much harder one bash on a cracked wall hits than a survivor's kick: data of the kind (<see cref="OniArchetypeDefinition.CrackBlowFactor"/>).</summary>
        public float CrackBlowFactor => OniArchetypeCatalog.For(Archetype).CrackBlowFactor;

        public int BarricadeBashDamage => OniArchetypeCatalog.For(Archetype).BarricadeBashDamage;
        public float DoorBashCooldown => OniArchetypeCatalog.For(Archetype).DoorBashCooldown;
        public bool CanEnterPassages => Body != null && Body.CrouchHeight <= 1.2f;
        public bool IsScanning { get; private set; }

        /// <summary>Standing still on purpose at an ambush spot.</summary>
        public bool IsHolding { get; private set; }

        /// <summary>What the brain last asked for (a grab reads its next room for the drag; tests may set it).</summary>
        public OniIntent LastIntent { get; set; }

        /// <summary>True once the oni stands at its exact ambush spot (the hold timer runs from then).</summary>
        public bool IsAtAmbushSpot { get; private set; }

        /// <summary>How this oni tires (its kind's, <see cref="OniArchetypeDefinition.Endurance"/>): the breathing kinds are left spent and slow by a long chase. Settable for tests.</summary>
        public IEndurance Endurance { get; set; } = new OniStamina();

        /// <summary>The player this oni has in its hands (through the struggle and the knockdown); it stands still meanwhile.</summary>
        public PlayerRig Holding { get; private set; }

        public bool IsGrabbing => Holding != null;

        /// <summary>The velocity the oni walks with while it holds a player (a drag toward the next room); zero when it only holds.</summary>
        public Vector3 HoldWanted { get; set; }

        /// <summary>Called by <see cref="PlayerGrab.Begin"/>: this oni now holds <paramref name="rig"/> and does nothing else.</summary>
        public void BeginHolding(PlayerRig rig)
        {
            Holding = rig;
            nextCatchAt = Time.time + CatchCooldown;
            legWanted = default;
            pressing = Vector3.zero;
            // No attack swing here: the heavy model's attack sweeps an arm through the 1 m in front of it, straight through the
            // held player's view (measured 2026-10-31: mesh 1.17 m out at eye height against a 1.0 m hold).
        }

        /// <summary>The teammate who last shoved this oni while it held someone, and when.</summary>
        public PlayerRig LastShover { get; private set; }

        public float LastShoveAt { get; private set; } = -999f;

        private readonly Dictionary<int, float> nextShoveAt = new Dictionary<int, float>();
        private const float ShoveSlack = 0.2f;

        /// <summary>
        /// The held player got free: if a teammate shoved this oni a moment ago, the oni felt that body and turns on them.
        /// Its own evidence only (the shover's room at this moment), and only while the shover is still in the maze.
        /// </summary>
        public void NoteHeldEscaped()
        {
            PlayerRig shover = LastShover;
            LastShover = null;
            if (shover == null || !shover.IsInPlay || brain == null || map == null ||
                Time.time - LastShoveAt > Shove.RetargetWindowSeconds)
            {
                return;
            }

            brain.FeelContact(shover.Id, RoomMap.ToId(map.Nearest(shover.transform.position)));
        }

        /// <summary>The room the oni was heading for (its own next step), or null when that is the room it stands in.</summary>
        public Room DragRoom()
        {
            if (map == null || CurrentRoom == null)
            {
                return null;
            }

            Room next = map.Get(LastIntent.NextRoom);
            return next == null || next == CurrentRoom ? null : next;
        }

        /// <summary>Teammates running into the oni while it holds someone else shove it: it never frees by itself.</summary>
        private void DetectShoves()
        {
            if (players == null || Holding == null || Holding.Grab == null)
            {
                return;
            }

            for (int i = 0; i < players.Count; i++)
            {
                PlayerRig rig = players[i];
                if (rig == Holding || !rig.IsInPlay || (rig.Grab != null && rig.Grab.IsBusy) ||
                    (nextShoveAt.TryGetValue(rig.Id, out float readyAt) && Time.time < readyAt))
                {
                    continue;
                }

                Vector3 toOni = transform.position - rig.transform.position;
                toOni.y = 0f;
                float distance = toOni.magnitude;
                if (distance < 1e-4f || distance > Mathf.Max(Body.Radius, Body.ArmourReach) + rig.Controller.Body.Radius + ShoveSlack)
                {
                    continue;
                }

                // The contact cancels the speed into the oni on the frame it lands: the impact speed is what the shover carried.
                float closing = Vector3.Dot(rig.Controller.PlanarVelocity, toOni / distance);
                if (rig.Controller.LastOniImpact == this && Time.time - rig.Controller.LastOniImpactAt <= 0.1f)
                {
                    closing = Mathf.Max(closing, rig.Controller.LastOniImpactSpeed);
                }

                float progress = ShoveRules.Progress(rig.Controller.Body.Mass, closing, Body.Mass, Shove);
                if (progress <= 0f)
                {
                    continue;
                }

                nextShoveAt[rig.Id] = Time.time + Shove.CooldownSeconds;
                LastShover = rig;
                LastShoveAt = Time.time;
                rig.Stamina.EnsurePool().Drain(Shove.StaminaCost);
                rig.Controller.Stagger(Shove.StaggerSeconds, 0.5f);
                (rig.Controller.InputSource as PadSlotInput)?.Rumble(0.6f, 0.3f, 0.2f);
                GrayboxGame.Instance?.Stats.AddShove();
                Holding.Grab.OnShoved(rig, progress);
            }
        }

        /// <summary>Beyond this the alert scream startles nobody.</summary>
        public float ScareRange = 15f;

        /// <summary>The alert scream startles every active player in range, the nearer the harder. Not used for the stun roar.</summary>
        private void ScarePlayersNearby()
        {
            if (players == null)
            {
                return;
            }

            for (int i = 0; i < players.Count; i++)
            {
                PlayerRig rig = players[i];
                if (rig == null || !rig.IsInPlay || rig.Controller == null)
                {
                    continue;
                }

                float distance = FlatDistance(rig.transform.position);
                if (distance < ScareRange)
                {
                    rig.Controller.Scare(1f - distance / ScareRange);
                }
            }
        }

        /// <summary>On its guard: it has thrown this body or knocked it down and walks slowly around it, eyes on it, until it may touch it again.</summary>
        public void WatchFor(PlayerRig target, float seconds)
        {
            HoldOff(seconds);
            watchTarget = target;
            watchUntil = Time.time + seconds;
            Holding = null;
            Vector3 to = target.Controller.PhysicalPosition - PhysicalPosition;
            watchSide = Vector3.Cross(transform.forward, to).y >= 0f ? 1 : -1;
            nextWatchTurnAt = 0f;
        }

        /// <summary>It is on its guard (<see cref="WatchFor"/>).</summary>
        public bool IsWatching => watchTarget != null && watchTarget.IsInPlay && Time.time < watchUntil;

        private PlayerRig watchTarget;
        private float watchUntil;
        private int watchSide = 1;
        private float nextWatchTurnAt;

        /// <summary>How far ahead a wall or prop turns it back the other way round (m).</summary>
        private const float WatchLookAhead = 1.2f;

        private void Watch()
        {
            Vector3 to = watchTarget.Controller.PhysicalPosition - PhysicalPosition;
            to.y = 0f;
            Planar way = WatchRules.Heading(to.x, to.z, watchSide);
            Vector3 heading = new Vector3(way.X, 0f, way.Z);
            if (Time.time >= nextWatchTurnAt && SomethingFixedAhead(heading))
            {
                watchSide = -watchSide;
                nextWatchTurnAt = Time.time + 1f;
                way = WatchRules.Heading(to.x, to.z, watchSide);
                heading = new Vector3(way.X, 0f, way.Z);
            }

            pressing = heading * WatchRules.Speed;
            // Getting out from too near it backs away, facing the body; round the circle it faces the way it walks, its head on the body.
            Vector3 face = Vector3.Dot(heading, to) < -0.3f * to.magnitude && to.sqrMagnitude > 1e-4f ? to : heading;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(face), TurnSharpness * Time.deltaTime);
        }

        private bool SomethingFixedAhead(Vector3 heading)
        {
            RaycastHit[] hits = Physics.SphereCastAll(PhysicalPosition, Body.Radius * 0.8f, heading, WatchLookAhead, GrayboxLayers.Queries, QueryTriggerInteraction.Ignore);
            foreach (RaycastHit hit in hits)
            {
                // Characters and what they can shove are no reason to turn back; walls, posts and bolted-down props are.
                if (hit.rigidbody == null || hit.rigidbody.isKinematic)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>No catch and no graze for <paramref name="seconds"/> (it is steadying itself after a throw).</summary>
        public void HoldOff(float seconds)
        {
            nextCatchAt = Mathf.Max(nextCatchAt, Time.time + seconds);
        }

        public void ReleaseHolding(PlayerRig rig)
        {
            if (Holding == rig)
            {
                Holding = null;
            }
        }

        public float SpikeSlowTimer { get; private set; }
        public float StunTimer { get; private set; }
        public bool IsSpikeSlowed => SpikeSlowTimer > 0f;
        public bool IsStunned => StunTimer > 0f;
        public SurfaceKind CurrentSurface { get; private set; } = SurfaceKind.Concrete;

        private float lastDoorBashTime = -999f;

        /// <summary>How much the oni can still give now (its endurance's effort).</summary>
        public float CurrentEffort => Endurance.Effort;

        /// <summary>Chase speed right now: a spent oni only manages a patrol walk.</summary>
        /// <summary>The half angle of its cone now: narrower the faster it runs (<see cref="VisionRules"/>).</summary>
        public float VisionHalfAngle => VisionRules.HalfAngle(Tuning.VisionHalfAngleDegrees, PlanarVelocity.magnitude, PatrolSpeed, ChaseSpeed);

        public float CurrentChaseSpeed => Effort.TopSpeed(PatrolSpeed, ChaseSpeed, CurrentEffort);

        public void ApplyStun(float duration)
        {
            StunTimer = Mathf.Max(StunTimer, duration);
            TriggerRoar();
        }

        public void TriggerAttack()
        {
            GetComponentInChildren<HeavyOniCharacterView>()?.TriggerAttack();
        }

        public void TriggerRoar()
        {
            GetComponentInChildren<HeavyOniCharacterView>()?.TriggerRoar();
        }

        /// <summary>Where the body really is this physics step; the transform is the interpolated look, up to one step behind.</summary>
        public Vector3 PhysicalPosition => Rigid != null ? Rigid.position : transform.position;

        /// <summary>The body's real velocity, as the physics engine has it.</summary>
        public Vector3 Velocity => Rigid != null ? Rigid.linearVelocity : Vector3.zero;

        /// <summary>The horizontal speed the body is carrying (y is 0); the legs, the floor and every contact change it.</summary>
        public Vector3 PlanarVelocity => new Vector3(planar.X, 0f, planar.Z);

        /// <summary>The body's planar velocity in its own frame: x to its right, z ahead (m/s). The locomotion blend and the sight rule read this one.</summary>
        public Vector3 LocalPlanarVelocity => transform.InverseTransformDirection(PlanarVelocity);

        /// <summary>Whether the oni moves more sideways than forward (<see cref="OniLocomotion.IsSideStepping"/>).</summary>
        public bool IsSideStepping
        {
            get
            {
                Vector3 local = LocalPlanarVelocity;
                return OniLocomotion.IsSideStepping(local.x, local.z);
            }
        }

        /// <summary>
        /// The way the oni looks (flat, unit): its facing, or while it side-steps the way it travels (the user's pick,
        /// 2026-11-02), but only above <see cref="HeavyOniCharacterView.StandingSpeed"/> (0.08 m/s, the user's pick, 2026-11-02): a body
        /// that is all but still has no travel to look along and looks along its facing. The cone of sight
        /// (<see cref="EvaluateSight(PlayerRig)"/>) and the floor fan use it; the eye stays at the head.
        /// </summary>
        public Vector3 SightDirection
        {
            get
            {
                if (IsWatching)
                {
                    Vector3 toBody = watchTarget.Controller.PhysicalPosition - PhysicalPosition;
                    toBody.y = 0f;
                    if (toBody.sqrMagnitude > 1e-4f)
                    {
                        return toBody.normalized;
                    }
                }

                Vector3 velocity = PlanarVelocity;
                Vector3 facing = transform.forward;
                facing.y = 0f;
                // Only travel it means: the legs push the way it goes (within SideStepIntentDegrees). Up against a wall, the shove of the
                // contact slid the body a few tenths of a metre a second along the face, the sight followed it as a side step (82 of 93 steps,
                // up to 104 degrees off the facing) and the player in front of it was lost (2026-11-25).
                Vector3 wanted = new Vector3(legWanted.X, 0f, legWanted.Z);
                // A back-off is a reflex, not travel to look along.
                if (IsSideStepping && unstickTimer <= 0f && velocity.magnitude > HeavyOniCharacterView.StandingSpeed &&
                    wanted.sqrMagnitude > 0.01f && Vector3.Angle(velocity, wanted) < SideStepIntentDegrees)
                {
                    return velocity.normalized;
                }

                return facing.sqrMagnitude > 0f ? facing.normalized : Vector3.forward;
            }
        }

        /// <summary>The rigidbody (D-061): the body's mass, upright, moved by the legs' force and PhysX contacts.</summary>
        public Rigidbody Rigid { get; private set; }

        /// <summary>The solid capsule: its centre is the pivot, its height the current posture's.</summary>
        public CapsuleCollider Capsule { get; private set; }

        /// <summary>
        /// The arms: out in front at shoulder height while the oni pushes toward a prop. Null for an oni with chest armour
        /// (<see cref="Armour"/>): the armour is already the chest at the shoulders and meets the prop itself.
        /// </summary>
        public PushHands Hands { get; private set; }

        /// <summary>Seconds the oni still counts as pushing a door after its hands leave the leaf: the player's (<c>PlayerController.IsPushingWithHands</c>), so a leaf swinging off the hands for a step does not make the pose flicker.</summary>
        public const float DoorPushLinger = 0.15f;

        /// <summary>Seconds an oni pushing a door may stand nearly still before it counts as blocked and backs off (see Update).</summary>
        public const float DoorPushStuckSeconds = 1.5f;

        /// <summary>The sight follows a side step only when the legs push within this many degrees of the way the body goes (<see cref="SightDirection"/>).</summary>
        public const float SideStepIntentDegrees = 45f;

        /// <summary>
        /// The oni is pushing a door with its hands: they came out toward a leaf within their reach (it wants to go forward into it)
        /// in the last <see cref="DoorPushLinger"/> s. Rule state, not a bone (D-039): the look follows this.
        /// </summary>
        public bool IsPushingDoor => (Hands != null && Hands.ForDoors && Time.time - Hands.LastOutForDoorTime < DoorPushLinger);

        /// <summary>
        /// How far in front of a cracked wall's face (metres) an oni stands to bash it: the reach of its bash clip at the moment of contact (the
        /// fist or toe ahead of the body's axis, <see cref="OniArchetypeDefinition.CrackBashReach"/>, measured on the clip played on the model)
        /// times the size of its model (<see cref="OniLook.Scale"/>), so the blow meets the wall's face, not inside it and not short.
        /// </summary>
        public float CrackStandOff => OniArchetypeCatalog.For(Archetype).CrackBashReach * OniLooks.For(Archetype).Scale;

        /// <summary>Seconds into the bash loop at which the blow lands: <see cref="OniArchetypeDefinition.CrackBashContactSeconds"/>.</summary>
        public float CrackContactSeconds => OniArchetypeCatalog.For(Archetype).CrackBashContactSeconds;

        /// <summary>The cracked wall this oni stands at and bashes just now (one blow every <see cref="CrackRules.KickSeconds"/>); null otherwise. What it has done to the wall stays on the wall.</summary>
        public CrackedWall BashingCrack { get; private set; }

        /// <summary>Blows this oni has landed on cracked walls (a test hook).</summary>
        public int CrackBlows { get; private set; }

        private float crackBashTimer;

        /// <summary>
        /// The chest armour box (a child of this body, same rigid body, measured from the model): present only when the
        /// model's chest block leaves the capsule (<see cref="BodySpec.HasArmour"/>).
        /// </summary>
        public BoxCollider Armour { get; private set; }

        /// <summary>
        /// The shoulder box (the pauldrons, a second child box on the same rigid body): present only when the model's shoulder block
        /// leaves the capsule (<see cref="BodySpec.HasShoulders"/>). Unlike the chest armour it does not replace the arms box.
        /// </summary>
        public BoxCollider Shoulders { get; private set; }

        /// <summary>
        /// The lower-body box (the boots and greaves, a third child box on the same rigid body): present only when the model's
        /// lower-body block leaves the capsule (<see cref="BodySpec.HasLegs"/>). It starts at the highest step height, not the floor.
        /// </summary>
        public BoxCollider Legs { get; private set; }

        /// <summary>Changes whenever the set of this body's colliders does (armour or arms added or removed), so cached lists can be refreshed.</summary>
        public int ColliderVersion { get; private set; }

        /// <summary>Every collider that is this body: the capsule, the chest armour, the shoulder plates, the lower-body box and the arms.</summary>
        public System.Collections.Generic.IEnumerable<Collider> BodyColliders
        {
            get
            {
                yield return Capsule;
                if (Armour != null)
                {
                    yield return Armour;
                }

                if (Shoulders != null)
                {
                    yield return Shoulders;
                }

                if (Legs != null)
                {
                    yield return Legs;
                }

                if (Hands != null)
                {
                    yield return Hands.Collider;
                }
            }
        }

        /// <summary>The horizontal velocity against the floor under the feet (a moving room's velocity taken off), read from and written to the rigidbody (a direct write is a rule asking for it: a door, a crouch).</summary>
        private Planar planar
        {
            get
            {
                if (Rigid == null) return default;
                Vector3 v = Rigid.linearVelocity;
                return new Planar(v.x - groundVelocity.x, v.z - groundVelocity.z);
            }
            set
            {
                if (Rigid == null || Rigid.isKinematic) return;
                Vector3 v = Rigid.linearVelocity;
                Rigid.linearVelocity = new Vector3(value.X + groundVelocity.x, v.y, value.Z + groundVelocity.z);
            }
        }

        /// <summary>Velocity of the floor under the feet as of the last physics step (zero on a still floor or in the air).</summary>
        private Vector3 groundVelocity;
        private RoomPlatform floorPlatform;
        private RoomPlatform groundPlatform;

        /// <summary>The room platform this oni stood on last (kept while it is in the air; null on a still floor).</summary>
        public RoomPlatform FloorPlatform => floorPlatform;

        /// <summary>What the views were last told this oni is doing.</summary>
        public CharacterPose Pose { get; private set; }

        Vector3 IDoorBody.Position => this != null ? PhysicalPosition : Vector3.zero;
        Vector3 IDoorBody.Velocity => this != null ? Velocity : Vector3.zero;

        // A wedged oni that only presses must let the door relax (see D-040), so it counts by what it achieves.
        Vector3 IDoorBody.Pressing => this != null ? Velocity : Vector3.zero;
        float IDoorBody.PushLoudness => this != null && Body != null ? DoorImpact.Loudness(Body.Mass * planar.Length) : 0f;
        float IDoorBody.Radius => this != null && Body != null ? Body.Radius : 0.3f;

        Vector3 IPhysicalBody.Position => this != null ? PhysicalPosition : Vector3.zero;
        float IPhysicalBody.Radius => this != null && Body != null ? Body.Radius : 0.3f;

        // The oni's pivot is its centre, so the shoulder is measured up from its feet.
        Vector3 IPhysicalBody.ShoulderPoint => this != null && Body != null
            ? transform.position + Vector3.up * (Body.ShoulderHeight * Body.Scale(CurrentHeight) - CurrentHeight * 0.5f)
            : Vector3.zero;
        IPhysicalProperties IPhysicalBody.Physical => Body;

        /// <summary>Everything but an oni that has someone in its hands (it stands still, and breaking the grip is not a contact).</summary>
        public bool TakesContacts => this != null && isActiveAndEnabled && !IsGrabbing;

        public void TakeImpulse(Vector3 newtonSeconds, IPhysicalBody from)
        {
            if (Body == null || Body.Mass <= 0f)
            {
                return;
            }

            if (Rigid != null && !Rigid.isKinematic)
            {
                Rigid.AddForce(new Vector3(newtonSeconds.x, 0f, newtonSeconds.z), ForceMode.Impulse);
            }
        }

        private void OnEnable() => PhysicalBodies.Register(this);

        private void OnDisable() => PhysicalBodies.Unregister(this);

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
        private Planar legWanted;
        private float scanTime;
        private RoomMap map;
        private OniBrain brain;
        private OniCognitiveMap cognitiveMap;
        private Room startingRoom;
        private float nextCatchAt;
        private float nextVisionAt;
        private bool canSeePlayer;
        private ICharacterView[] views;
        private float lastYaw;
        private Vector3 pressing;
        private float pushForce;

        float IPushSource.PushForce => pushForce;

        float IPushSource.HoldForce => Body.Strength.HoldForce;

        float IDoorBody.DoorHandReach => Body.PushesDoorsWithHands ? PushHands.DoorFront(Body) : 0f;

        /// <summary>For tests: when set, the oni presses this velocity every frame instead of what its brain wants (it still drives, pushes and catches).</summary>
        public Vector3? ScriptedPress;

        /// <summary>Test hook: with <see cref="ScriptedPress"/>, the facing to hold instead of the pressing direction (a sideways slide).</summary>
        public Vector3? ScriptedFacing;
        private PostureState posture;
        private IRandom brainRandom;
        private readonly Dictionary<Room, (RoomNavGrid Grid, (int, int) Version)> grids = new Dictionary<Room, (RoomNavGrid, (int, int))>();
        private float gridRadius;
        private float gridStand;
        private float gridCrouch;
        private float gridDrive;
        private float gridSpeed;
        private Vector3 waypoint;
        private Vector3 waypointFor;
        private Room waypointRoom;
        private float nextReplanAt;
        private float stuckSeconds;
        private float unstickTimer;
        private Vector3 unstickDir;
        private int unstickCount;
        private Vector2 lastAvoidPos = new Vector2(float.NaN, float.NaN);
        private Vector3 doorwayMid;
        private Vector3 doorwayAxis;
        private bool inDoorwayTransit;

        /// <summary>How far ahead on the door's axis a body going through aims (m).</summary>
        private const float DoorAxisLookAhead = 0.6f;

        /// <summary>Seconds between route updates while props are in the way.</summary>
        public float ReplanInterval = 0.2f;

        /// <summary>Crouched, the oni creeps at this share of the speed it wants.</summary>
        public float CrouchSpeedFactor = 0.4f;

        /// <summary>Crouched, it never creeps faster than this; a crawling player (1.4) can get away along a passage.</summary>
        public float CrouchTopSpeed = 1.0f;

        /// <summary>How far ahead (beyond its radius) the oni starts ducking for a low way: a full bend at chase speed covers about 2.3 m.</summary>
        public float CrouchLookAhead = 3f;

        /// <summary>Still too tall this close (beyond its radius) to a low way, the oni stops pushing and waits for its bend.</summary>
        public float CrouchBrakeDistance = 1f;

        /// <summary>The oni only straightens up with this much spare headroom, so it does not bob at a passage mouth.</summary>
        public float StandMargin = 0.3f;

        private float appliedHeight = -1f;
        private Vector3 steerPoint;
        private readonly Dictionary<int, Vector3> lastPerceived = new Dictionary<int, Vector3>();
        private IRandom passageRandom;
        private bool standingOnly;

        public void Setup(
            IReadOnlyList<PlayerRig> playerRigs,
            RoomMap roomMap,
            Room startRoom,
            IRandom random,
            OniIntel intel,
            int oniId)
        {
            OniId = oniId;
            players = playerRigs;
            seen = new bool[playerRigs.Count];
            map = roomMap;
            startingRoom = startRoom;
            brainRandom = random;
            // An oni plans through a cracked wall as through a door: it breaks it down (D-082, the user's rule 2026-11-08). The wrapper reads
            // the floor's layout live, so the layout being reused after a move or a wall breaking shows to it at once.
            IMapLayout way = roomMap.Layout is ArrangedLayout arranged ? new OniWayLayout(arranged) : roomMap.Layout;
            cognitiveMap = new OniCognitiveMap(way);
            brain = new OniBrain(cognitiveMap, random, Tuning, intel, oniId);
            brain.CanTraverseEdge = (a, b) => map != null && map.CanOniPassBetween(a, b) && BodyFitsDoor(a, b);
            PassagePlay = new PassageGame(Passage);
            ulong passageSeed = (ulong)(uint)random.NextInt(int.MaxValue) * 0x9E3779B97F4A7C15UL ^ (ulong)(oniId + 1);
            passageRandom = new SeededRandom(passageSeed);

            Rigid = RigidCharacter.AddBody(gameObject, Body);
            Capsule = RigidCharacter.AddCapsule(gameObject, Body);
            RigidCharacter.SizeCapsule(Capsule, Body.Height, -Body.Height * 0.5f);
            FitColliders(Body.Height);
            ResetOni();
        }

        /// <summary>Sizes the rigidbody and the capsule to <see cref="Body"/> again, after its numbers were changed.</summary>
        public void ApplyBody()
        {
            if (Rigid == null)
            {
                return;
            }

            Rigid.mass = Body.Mass;
            Capsule.radius = Body.Radius;
            Capsule.sharedMaterial = RigidCharacter.MaterialFor(Body);
            RigidCharacter.SizeCapsule(Capsule, CurrentHeight, -CurrentHeight * 0.5f);
            FitColliders(CurrentHeight);
        }

        /// <summary>
        /// Puts the colliders besides the capsule where this body's measurements say, for a body of <paramref name="height"/>.
        /// A body whose chest armour leaves the capsule gets the armour box (the same rigid body, the capsule's physics material)
        /// and keeps the capsule's centre of mass and inertia; it has no arms box then. Any other body has no armour, and its
        /// chest and shoulders meet a prop at the measured torso front, as no oni has a push animation yet (B-025): an arms box
        /// that is out only while a movable prop is within reach ahead and the legs push toward it.
        /// </summary>
        private void FitColliders(float height)
        {
            bool armoured = Body.HasArmour;
            if (armoured && Armour == null)
            {
                Armour = RigidCharacter.AddArmour(gameObject, Body, Capsule);
                ColliderVersion++;
            }
            else if (!armoured && Armour != null)
            {
                Armour.enabled = false;
                Destroy(Armour.gameObject);
                Armour = null;
                Rigid.ResetCenterOfMass();
                Rigid.ResetInertiaTensor();
                ColliderVersion++;
            }

            // The arms box. An armoured oni's chest is its armour box, so it has no arms for props; but a body with a measured door push
            // pose (BodySpec.PushesDoorsWithHands) has its hands for doors, whatever it wears.
            bool wantsHands = !armoured || Body.PushesDoorsWithHands;
            if (!wantsHands && Hands != null)
            {
                Hands.Collider.enabled = false;
                Destroy(Hands.gameObject);
                Hands = null;
                ColliderVersion++;
            }
            else if (wantsHands && Hands == null)
            {
                Hands = PushHands.Attach(gameObject, Body, () => pressing);
                Hands.UsesArms = false;
                ColliderVersion++;
            }

            if (Hands != null)
            {
                Hands.SetBody(Body);
                Hands.ForProps = !armoured;
                Hands.ForDoors = Body.PushesDoorsWithHands;
                Hands.SetHeight(height);
            }

            bool plated = Body.HasShoulders;
            if (plated && Shoulders == null)
            {
                Shoulders = RigidCharacter.AddShoulders(gameObject, Body, Capsule);
                ColliderVersion++;
            }
            else if (!plated && Shoulders != null)
            {
                Shoulders.enabled = false;
                Destroy(Shoulders.gameObject);
                Shoulders = null;
                ColliderVersion++;
                if (Armour == null)
                {
                    Rigid.ResetCenterOfMass();
                    Rigid.ResetInertiaTensor();
                }
            }

            bool booted = Body.HasLegs;
            if (booted && Legs == null)
            {
                Legs = RigidCharacter.AddLegs(gameObject, Body, Capsule);
                ColliderVersion++;
            }
            else if (!booted && Legs != null)
            {
                Legs.enabled = false;
                Destroy(Legs.gameObject);
                Legs = null;
                ColliderVersion++;
                if (Armour == null && Shoulders == null)
                {
                    Rigid.ResetCenterOfMass();
                    Rigid.ResetInertiaTensor();
                }
            }

            if (Armour != null)
            {
                Armour.sharedMaterial = Capsule.sharedMaterial;
                RigidCharacter.SizeArmour(Armour, Body, height, -height * 0.5f);
            }

            if (Shoulders != null)
            {
                Shoulders.sharedMaterial = Capsule.sharedMaterial;
                RigidCharacter.SizeShoulders(Shoulders, Body, height, -height * 0.5f);
            }

            if (Legs != null)
            {
                Legs.sharedMaterial = Capsule.sharedMaterial;
                RigidCharacter.SizeLegs(Legs, Body, height, -height * 0.5f);
            }

            if (Armour != null || Shoulders != null || Legs != null)
            {
                RigidCharacter.KeepCapsuleMassProperties(Rigid, Capsule);
            }
        }

        public void ApplyArchetype(OniArchetype archetype)
        {
            Archetype = archetype;
            OniArchetypeDefinition definition = OniArchetypeCatalog.For(archetype);
            Body = definition.Body();
            Tuning = definition.Tuning();
            if (brain != null)
            {
                brain.Tuning = Tuning;
            }
            if (Rigid != null)
            {
                Rigid.mass = Body.Mass;
                Capsule.radius = Body.Radius;
                Capsule.sharedMaterial = RigidCharacter.MaterialFor(Body);
                RigidCharacter.SizeCapsule(Capsule, Body.Height, -Body.Height * 0.5f);
                FitColliders(Body.Height);
            }
            PatrolSpeed = definition.PatrolSpeed;
            InvestigateSpeed = definition.InvestigateSpeed;
            ChaseSpeed = definition.ChaseSpeed;
            Endurance = definition.Endurance?.Invoke() ?? new Tireless();
            posture = new PostureState(Body);
            appliedHeight = CurrentHeight;
            if (startingRoom != null && Rigid != null)
            {
                PlaceOnFloor();
            }
        }

        public void ResetOni()
        {
            allySeen.Clear();
            StopBashingCrack();
            CurrentRoom = startingRoom;
            IsHolding = false;
            IsScanning = false;
            IsAtAmbushSpot = false;
            LastIntent = default;
            nextCatchAt = 0f;
            watchTarget = null;
            Holding = null;
            LastShover = null;
            nextShoveAt.Clear();
            nextVisionAt = 0f;
            canSeePlayer = false;
            PostureState.Snap(Posture.Stand);
            appliedHeight = CurrentHeight;
            Endurance.Reset();
            System.Array.Clear(seen, 0, seen.Length);
            PassagePlay?.Clear();
            lastPerceived.Clear();
            standingOnly = false;

            if (startingRoom != null)
            {
                brain.Reset(RoomMap.ToId(startingRoom));
                PlaceOnFloor();
                if (GrayboxGame.Instance != null && GrayboxGame.Instance.Reconfig != null && GrayboxGame.Instance.Reconfig.Done > 0)
                {
                    brain.OnReconfigured(RoomMap.ToId(startingRoom), null);
                }
            }

            legWanted = default;
            pressing = Vector3.zero;
            stuckSeconds = 0f;
            unstickTimer = 0f;
            unstickDir = Vector3.zero;
            unstickCount = 0;
            lastAvoidPos = new Vector2(float.NaN, float.NaN);
            inDoorwayTransit = false;
            waypointRoom = null;
            nextReplanAt = 0f;
        }

        /// <summary>
        /// The rooms have moved and docked: the doorway it was heading for, the waypoint through its room and the way round a stuck spot
        /// were planned for the old floor and are dropped, to be planned again.
        /// </summary>
        public void ForgetRoute()
        {
            inDoorwayTransit = false;
            waypointRoom = null;
            nextReplanAt = 0f;
            stuckSeconds = 0f;
            unstickTimer = 0f;
            unstickDir = Vector3.zero;
        }

        /// <summary>
        /// The floor reconfigured and docked: drop doorway/in-room steering, stop any crack bash in progress, and reset this oni's
        /// cognitive map to its current room so it must explore the rearranged floor itself.
        /// </summary>
        public void OnFloorReconfigured(IReadOnlyCollection<RoomId> movedRooms)
        {
            ForgetRoute();
            StopBashingCrack();
            IsAtAmbushSpot = false;
            IsScanning = false;
            PassagePlay?.Clear();
            CurrentRoom = map != null ? (map.Nearest(transform.position) ?? startingRoom) : CurrentRoom;
            if (brain != null && CurrentRoom != null)
            {
                brain.OnReconfigured(RoomMap.ToId(CurrentRoom), movedRooms);
            }
        }

        /// <summary>
        /// The facing is written to the transform (the look, a turn toward a target). An interpolated rigidbody puts its own
        /// rotation back on the transform in a frame without a physics step, which would undo that, so the rigidbody takes the
        /// transform's facing at the end of every frame.
        /// </summary>
        private void LateUpdate()
        {
            // On a room that turns the feet carry the body round: it faces the way it did in the room, and so does its sight.
            if (groundPlatform != null && (GrayboxGame.Instance == null || GrayboxGame.Instance.IsSimulationRunning))
            {
                transform.Rotate(Vector3.up, groundPlatform.YawRate * Time.deltaTime, Space.World);
            }

            RigidCharacter.TakeFacing(Rigid, transform);
        }

        /// <summary>Moves the body (its centre) to <paramref name="position"/> and stops it; the engine and the rules both see it at once.</summary>
        public void MoveTo(Vector3 position)
        {
            if (Rigid != null)
            {
                if (!Rigid.isKinematic)
                {
                    Rigid.linearVelocity = Vector3.zero;
                }

                Rigid.position = position;
            }

            transform.position = position;
            Physics.SyncTransforms();
        }

        /// <summary>Stands at the middle of the starting room with no speed. The pivot is the centre, so the feet are half the height below it.</summary>
        private void PlaceOnFloor()
        {
            Vector3 spot = startingRoom.Center + Vector3.up * (CurrentHeight * 0.5f);
            if (Rigid != null)
            {
                if (!Rigid.isKinematic)
                {
                    Rigid.linearVelocity = Vector3.zero;
                }

                Rigid.position = spot;
            }

            transform.position = spot;
            Physics.SyncTransforms();
        }

        /// <summary>Not having gone this far (m) in <see cref="StallSeconds"/> while it is not meant to stand: written to the log, so a stall seen in play can be read afterwards.</summary>
        private const float StallDistance = 0.5f;

        /// <summary>How long it holds to the straight line for a door the grid shows closed off, long enough for the contacts' back-off to find a way.</summary>
        private const float StraightForDoorSeconds = 2f;

        private float straightForDoorUntil;

        private const float StallSeconds = 8f;
        private Vector3 stallFrom;
        private float stallSince;

        private void NoteStall()
        {
            Vector3 here = PhysicalPosition;
            bool meantToStand = IsHolding || IsScanning || IsStunned || IsGrabbing || IsWatching;
            if (meantToStand || (here - stallFrom).sqrMagnitude > StallDistance * StallDistance)
            {
                stallFrom = here;
                stallSince = Time.time;
                return;
            }

            if (Time.time - stallSince < StallSeconds)
            {
                return;
            }

            stallSince = Time.time;
            Door near = null;
            float nearest = float.MaxValue;
            foreach (Door door in map.Doors)
            {
                float d = (door.Midpoint - here).sqrMagnitude;
                if (d < nearest)
                {
                    nearest = d;
                    near = door;
                }
            }

            string touching = "";
            foreach (Collider c in Physics.OverlapSphere(here, Body.Radius + 0.4f, GrayboxLayers.Queries, QueryTriggerInteraction.Ignore))
            {
                if (!c.transform.IsChildOf(transform) && c.name != "FloorCollider")
                {
                    touching += c.name + " ";
                }
            }

            Vector3 rel = near != null ? here - near.Midpoint : Vector3.zero;
            Debug.LogWarning($"ONISTALL {Archetype} t {Time.time:F1} state {State} room {RoomMap.ToId(CurrentRoom)} next {LastIntent.NextRoom} direct {LastIntent.PursueDirect} sees {canSeePlayer} pos {here} steer {steerPoint} waypoint {waypoint} pressing {pressing} velocity {Velocity} transit {inDoorwayTransit} unstick {unstickTimer:F2} stuck {stuckSeconds:F2} height {CurrentHeight:F2} door {(near != null ? near.name : "-")} {(near != null ? near.Kind.ToString() : "")} along {(near != null ? Vector3.Dot(rel, near.Normal) : 0f):F2} aside {(near != null ? Vector3.Dot(rel, near.Direction) : 0f):F2} angle {(near != null ? near.Angle : 0f):F0} touching {touching}");
        }

        private void Update()
        {
            // Over the edge of a room into the gap: out of the maze, it comes back later (GrayboxGame.OniFell).
            if (Rigid != null && Rigid.position.y < AbyssRules.FallY && GrayboxGame.Instance != null && GrayboxGame.Instance.HasAbyss)
            {
                GrayboxGame.Instance.OniFell(this);
                return;
            }

            if (brain == null || players == null || players.Count == 0)
            {
                return;
            }

            if (GrayboxGame.Instance != null && !GrayboxGame.Instance.IsSimulationRunning)
            {
                // Nobody is running the maze: the legs brake to a stop (a paused game does not step the physics at all). The look still
                // gets the body as it is, or the legs walk on in place on the last frame's speed (2026-11-09).
                legWanted = default;
                SendPose();
                return;
            }

            // The rooms are apart: no route to plan across the gap. The oni stands where it is and the room carries it
            // (the legs hold it to the floor, RigidCharacter.GroundVelocity); it plans again when the rooms are home.
            if (GrayboxGame.Instance != null && GrayboxGame.Instance.Reconfig != null && GrayboxGame.Instance.Reconfig.IsApart)
            {
                legWanted = default;
                stallSince = Time.time;
                // The look still gets the body as it is: returning before the pose was sent left the legs running in place on the last
                // frame's speed for the whole move (the user's playtest, 2026-11-09).
                SendPose();
                return;
            }

            NoteStall();

            // The room comes from where the oni actually is, never from which waypoint it last reached.
            CurrentRoom = map.Nearest(transform.position);
            if (Holding != null)
            {
                if (Holding.Grab != null && Holding.Grab.GrabbedBy == this && Holding.Grab.IsBusy && Holding.IsActive)
                {
                    HoldPlayer();
                    return;
                }

                Holding = null;
            }

            Observe();
            NoticeAllies();
            map.NoiseLog.Collect(transform.position, this, doorNoises, RecognisesPusher);

            brain.AtAmbushSpot = IsAtAmbushSpot;
            OniIntent intent = brain.Tick(Time.deltaTime, RoomMap.ToId(CurrentRoom), observations, doorNoises);

            // On its guard it knows where the body is: nothing new to scream about.
            if (brain.TakeAlert() && !IsWatching)
            {
                if (GrayboxAudio.Instance != null)
                {
                    GrayboxAudio.Instance.PlayAlert();
                }

                ScarePlayersNearby();

                if (GrayboxGame.Instance != null)
                {
                    GrayboxGame.Instance.Stats.AddChase();
                }
            }

            LastIntent = intent;

            Endurance.Tick(Time.deltaTime, intent.State == OniState.Chase && !IsWatching ? Exertion.Chase
                : PlanarVelocity.sqrMagnitude > 0.01f ? Exertion.Walk : Exertion.Rest);

            if (SpikeSlowTimer > 0f)
            {
                SpikeSlowTimer = Mathf.Max(0f, SpikeSlowTimer - Time.deltaTime);
            }

            if (StunTimer > 0f)
            {
                StunTimer = Mathf.Max(0f, StunTimer - Time.deltaTime);
            }

            CheckSpikeHazard();

            if (!intent.Hold)
            {
                IsAtAmbushSpot = false;
            }

            pressing = Vector3.zero;
            bool wasScanning = IsScanning;
            IsScanning = intent.Scan && !IsWatching;
            IsHolding = intent.Hold && !IsWatching;

            if (IsWatching)
            {
                Watch();
            }
            else if (unstickTimer > 0f)
            {
                unstickTimer -= Time.deltaTime;
                pressing = unstickDir * (PatrolSpeed * 0.9f);
                // With the player in view it steps back still facing them: turned to the way it backed off, it lost them over a low wall,
                // gave up the chase and wandered off along it (2026-11-25).
                if (pressing.sqrMagnitude > 0.001f && !canSeePlayer)
                {
                    transform.rotation = Quaternion.Slerp(
                        transform.rotation,
                        Quaternion.LookRotation(pressing.normalized),
                        TurnSharpness * Time.deltaTime);
                }
            }
            else
            {
                UpdatePassageGame(intent, Time.deltaTime);
                bool targetOnRoof = false;
                if (intent.TargetPlayerId >= 0 && lastPerceived.TryGetValue(intent.TargetPlayerId, out Vector3 targetPos))
                {
                    targetOnRoof = IsPlayerOnPassageRoof(targetPos);
                }

                bool passageDriving = PassagePlay.Active && !targetOnRoof && !(intent.PursueDirect && canSeePlayer);
                standingOnly = (passageDriving && PassagePlan.Flank == PassagePlay.Plan) || targetOnRoof;

                if (passageDriving)
                {
                    // The crawl game is its own deliberate move: no scanning or ambush hold on top of it.
                    IsScanning = false;
                    IsHolding = false;
                    MoveInPassage();
                }
                else if (intent.Scan)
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

                bool isTryingToMove = pressing.sqrMagnitude > 0.1f;
                bool isBlocked = Velocity.sqrMagnitude < 0.04f;
                // Walking to an ambush spot is a walk like any other: only standing at it is not stuck (the back-off used to be off for
                // the whole ambush, and a Breaker pressed an open leaf on its way to the spot for the 20 s an ambush is given, 2026-11-22).
                // Seeing the player keeps it from backing off only while the player is what it is up against (in reach); a leaf or a post
                // between them is a block like any other. Chasing Breakers stood wedged in doorways for up to 140 s with the back-off off
                // whenever they glimpsed the player (OniDoorStuckDiagTests with the player there, eight floors: 18-19 such stalls a run,
                // none in two runs after, 2026-11-25).
                PlayerRig seenTarget = canSeePlayer ? PursuedPlayer(intent.TargetPlayerId) : null;
                bool playerInTheWay = canSeePlayer && (seenTarget == null || FlatDistance(seenTarget.Controller.PhysicalPosition) <= Body.CatchReach + 0.5f);
                // A scripted press (a test's hook) drives the body: the oni's own back-off would turn it where the test holds it.
                if (!ScriptedPress.HasValue && isTryingToMove && isBlocked && !(IsHolding && IsAtAmbushSpot) && !IsScanning && !passageDriving && (!playerInTheWay || HasAllyBlocking()))
                {
                    stuckSeconds += Time.deltaTime;
                    // Pushing a door, the body slows while the leaves give way (about a second to swing a leaf fully open): only a door
                    // that stays shut that long is a block. At 0.35 s the oni backed off in the middle of every slow push and tried again,
                    // edging through a door bit by bit (the 3-minute recording, 2026-11-03).
                    if (stuckSeconds > (IsPushingDoor ? DoorPushStuckSeconds : 0.35f))
                    {
                        stuckSeconds = 0f;
                        unstickTimer = 0.5f;
                        inDoorwayTransit = false;
                        nextReplanAt = 0f;
                        waypointRoom = null;
                        Vector3 side = ((OniId + unstickCount++) % 2 == 0) ? transform.right : -transform.right;
                        unstickDir = (-transform.forward * 0.8f + side * 1.0f).normalized;
                    }
                }
                else
                {
                    stuckSeconds = Mathf.Max(0f, stuckSeconds - Time.deltaTime * 2f);
                }
            }

            if (ScriptedPress.HasValue)
            {
                pressing = ScriptedPress.Value;
                if (pressing.sqrMagnitude > 0.01f)
                {
                    // It faces the way it presses, as it does on its own: the hands go out in front of it (or where a test holds it).
                    Vector3 face = ScriptedFacing ?? pressing;
                    transform.rotation = Quaternion.LookRotation(new Vector3(face.x, 0f, face.z), Vector3.up);
                }
            }

            UpdatePosture(intent);
            pushForce = Effort.DriveForce(Body.DriveForce, CurrentEffort);
            legWanted = new Planar(pressing.x, pressing.z);
            TryCatch();
            SendPose();
        }

        /// <summary>Holding a player: stand still, face them, and keep breathing hard (a grab is work).</summary>
        /// <summary>Set by <see cref="PlayerGrab"/> during a drag tell: the oni bends low before it hauls (a sign to see).</summary>
        public bool Hunched { get; set; }

        private void HoldPlayer()
        {
            DetectShoves();
            PostureState.Set(Hunched ? Posture.Crouch : Posture.Stand);
            PostureState.Tick(Time.deltaTime, float.MaxValue);
            ApplyHeight();
            Vector3 toHeld = Holding.transform.position - transform.position;
            toHeld.y = 0f;
            if (toHeld.sqrMagnitude > 1e-4f)
            {
                transform.rotation = Quaternion.Slerp(
                    transform.rotation, Quaternion.LookRotation(toHeld.normalized), TurnSharpness * Time.deltaTime);
            }

            Endurance.Tick(Time.deltaTime, Exertion.Hold);
            pressing = Vector3.zero;
            legWanted = new Planar(HoldWanted.x, HoldWanted.z);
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
                Mode = CharacterPoses.ForOni(State, Endurance.IsSpent),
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
                    seen[i] = players[i].IsInPlay && EvaluateSight(players[i]);
                    if (!seen[i])
                    {
                        seen[i] = NoticeLight(players[i]);
                    }

                    canSeePlayer |= seen[i];
                }
            }

            // Out and escaped players are not in the maze any more: the brain only hears about the ones still in it.
            observations.Clear();
            for (int i = 0; i < players.Count; i++)
            {
                PlayerRig rig = players[i];
                if (!rig.IsInPlay)
                {
                    continue;
                }

                PlayerController player = rig.Controller;
                bool struggleHeard = player.IsStruggleNoisy && FlatDistance(rig.transform.position) <= Tuning.StruggleHearingRange;
                PlayerObservation observation = new PlayerObservation
                {
                    PlayerId = rig.Id,
                    Room = RoomMap.ToId(map.Nearest(rig.transform.position)),
                    Distance = FlatDistance(rig.transform.position),
                    Visible = seen[i],
                    Walled = IsWalledOff(rig),
                    Moving = player.IsMoving,
                    MovingRecently = MovesAudibly(player),
                    Sprinting = player.IsSprinting,
                    LandingNoisy = player.IsLandingNoisy || player.IsSlideNoisy || struggleHeard,
                    Overstay = rig.Pressure.IsOverstay,
                    // A struggle or a graze carries only to StruggleHearingRange; beyond it only the movement is heard.
                    NoiseLevel = struggleHeard ? player.NoiseLevel : player.MovementNoiseLevel
                };
                observations.Add(observation);

                // The crawl game may only use this oni's own evidence: remember where it last noticed each player.
                if (Perceives(observation, player))
                {
                    lastPerceived[rig.Id] = rig.transform.position;
                }
            }
        }

        /// <summary>
        /// What this oni's own eyes make of a lit flashlight (B-037, the user's pick 2026-11-09), checked with the sight every
        /// <see cref="DetectionInterval"/>. The lamp itself inside its cone of sight, bright enough at its eye and with nothing in the way is
        /// the player seen (true). Failing that, the beam's spot on a wall or the floor, bright enough and in view, is only a sign: the brain
        /// is told which room it is in (<see cref="OniBrain.SeeLight"/>) and goes to look, as for a heard door. Only the lens and the spot
        /// are used, never where the player stands.
        /// </summary>
        public bool NoticeLight(PlayerRig rig)
        {
            TacticalFlashlight lamp = rig.Flashlight;
            if (brain == null || lamp == null || !rig.IsInPlay || !lamp.IsShining)
            {
                return false;
            }

            if (lamp.IsSeenBy(this, FlashlightRules.LampNoticeLux, out _))
            {
                return true;
            }

            if (lamp.SpotNoticedBy(this, out Vector3 spot))
            {
                brain.SeeLight(RoomMap.ToId(map.Nearest(spot)));
            }

            return false;
        }

        /// <summary>One rule for noticing a player: sight, a clear close sense, a heard move, or a loud moment at its range.</summary>
        private bool Perceives(PlayerObservation observation, PlayerController player) =>
            observation.Visible ||
            (!observation.Walled && observation.Distance <= Tuning.CloseSenseRange) ||
            (MovesAudibly(player) && observation.Distance <= Tuning.NoisyHearingRange) ||
            ((player.IsLandingNoisy || player.IsSlideNoisy) && observation.Distance <= Tuning.LoudHearingRange) ||
            (player.IsStruggleNoisy && observation.Distance <= Tuning.StruggleHearingRange);

        /// <summary>
        /// Moving in a way the oni can hear nearby. Walking and creeping crouched are silent: they must not trigger the
        /// senses running does. A slide is heard.
        /// </summary>
        public static bool MovesAudibly(PlayerController player) =>
            (player.IsMoving && player.CurrentGait != Gait.Walk && player.CurrentGait != Gait.Crouch) ||
            player.IsSliding || player.WasMovingRecently;

        /// <summary>A sudden loud moment: a landing or the start of a slide carry far, a struggle only to <see cref="OniTuning.StruggleHearingRange"/>.</summary>
        public static bool IsLoudMoment(PlayerController player) => player.IsLandingNoisy || player.IsSlideNoisy || player.IsStruggleNoisy;

        private float FlatDistance(Vector3 other)
        {
            float dx = other.x - transform.position.x;
            float dz = other.z - transform.position.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private static readonly RaycastHit[] sightHits = new RaycastHit[16];

        /// <summary>
        /// A line from <paramref name="from"/> to <paramref name="to"/> for the first solid thing that is not part of <paramref name="self"/>:
        /// an oni's own arms (out in front of its capsule, D-061) are never in its way.
        /// </summary>
        public static bool LinecastIgnoringSelf(Transform self, Vector3 from, Vector3 to, out RaycastHit nearest, int mask = GrayboxLayers.Queries)
        {
            nearest = default;
            Vector3 along = to - from;
            float length = along.magnitude;
            if (length < 1e-5f)
            {
                return false;
            }

            int count = Physics.RaycastNonAlloc(from, along / length, sightHits, length, mask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                if (sightHits[i].collider.transform.IsChildOf(self) || sightHits[i].distance >= best)
                {
                    continue;
                }

                best = sightHits[i].distance;
                nearest = sightHits[i];
                found = true;
            }

            return found;
        }

        /// <summary>Something solid (a wall, a closed door leaf) lies between the oni's eyes and this player's chest.</summary>
        private bool IsWalledOff(PlayerRig target)
        {
            Vector3 eye = EyePosition;
            Vector3 chest = target.Controller.ChestPoint;
            return LinecastIgnoringSelf(transform, eye, chest, out RaycastHit hit) &&
                   hit.collider.GetComponentInParent<PlayerRig>() != target;
        }

        /// <summary>Whether the oni sees the first player still in the maze.</summary>
        public bool EvaluateSight()
        {
            foreach (PlayerRig rig in players)
            {
                if (rig.IsInPlay)
                {
                    return EvaluateSight(rig);
                }
            }

            return false;
        }

        /// <summary>Effective vision range scaled by Plan C room lighting, flashlight exposure and steam haze.</summary>
        public float EffectiveVisionRangeFor(Vector3 targetPos, bool targetFlashlightOn)
        {
            float light = RoomLightingController.SampleLightAt(map, targetPos, Time.time);
            float haze = RoomLightingController.SampleHazeBetween(map, EyePosition, targetPos);
            return LightVisibilityRules.EffectiveVisionRange(
                Archetype, Tuning.VisionRange, light, targetFlashlightOn, haze, Tuning.CloseSenseRange);
        }

        /// <summary>One rule for seeing: the player is inside the vision cone and nothing (wall, door leaf, another player, smoke cloud) is in the way.</summary>
        public bool EvaluateSight(PlayerRig target)
        {
            Vector3 eye = EyePosition;
            Vector3 head = target.Controller.SightPoint;
            Vector3 facing = SightDirection;

            if (SmokeAir.Obscured(eye, head))
            {
                return false;
            }

            bool torchShining = target.Flashlight != null && target.Flashlight.IsShining;
            float effectiveRange = EffectiveVisionRangeFor(head, torchShining);

            if (!VisionCone.Contains(
                    eye.x, eye.z, facing.x, facing.z, head.x, head.z,
                    VisionHalfAngle, effectiveRange))
            {
                return false;
            }

            if (LinecastIgnoringSelf(transform, eye, head, out RaycastHit hit, GrayboxLayers.SightQueries))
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

        private bool HasAllyBlocking()
        {
            GrayboxGame game = GrayboxGame.Instance;
            if (game == null || game.Onis == null || game.Onis.Count <= 1)
            {
                return false;
            }

            Vector3 pos = transform.position;
            for (int i = 0; i < game.Onis.Count; i++)
            {
                OniController ally = game.Onis[i];
                if (ally == null || ally == this || !ally.isActiveAndEnabled)
                {
                    continue;
                }

                Vector3 diff = ally.transform.position - pos;
                diff.y = 0f;
                float dist = diff.magnitude;
                if ((dist < 1.8f && Vector3.Dot(transform.forward, diff.normalized) > 0.1f) || dist < 1.2f)
                {
                    return true;
                }
            }

            return false;
        }

        private Vector3 ComputeAllyAvoidance()
        {
            GrayboxGame game = GrayboxGame.Instance;
            if (game == null || game.Onis == null || game.Onis.Count <= 1)
            {
                return Vector3.zero;
            }

            Vector3 avoidance = Vector3.zero;
            Vector3 pos = transform.position;

            for (int i = 0; i < game.Onis.Count; i++)
            {
                OniController ally = game.Onis[i];
                if (ally == null || ally == this || !ally.isActiveAndEnabled)
                {
                    continue;
                }

                Vector3 diff = pos - ally.transform.position;
                diff.y = 0f;
                float dist = diff.magnitude;
                float alertDist = (Body.Radius + ally.Body.Radius) * 2.2f;
                if (dist < alertDist)
                {
                    float strength = (alertDist - Mathf.Max(dist, 0.01f)) / alertDist;
                    Vector3 away = dist > 0.05f ? (diff / dist) : transform.right;
                    Vector3 side = (OniId % 2 == 0) ? transform.right : -transform.right;
                    away = (away + side * 0.7f).normalized;
                    avoidance += away * strength;
                }
            }

            return avoidance;
        }

        /// <summary>
        /// In the ambush room: walk to the spot just inside the door being watched, then stand still facing it.
        /// The spot is 1 m to one side of the doorway and 1.2 m inside the room, or farther in when the door's leaves swing:
        /// a leaf is solid (D-061), so the spot sits out of a leaf's reach from its hinge, or the door opening or closing
        /// would shove the oni off it.
        /// </summary>
        private void Ambush(OniIntent intent)
        {
            Vector3 roomCenter = map.Get(intent.AmbushRoom).Center;
            Vector3 doorMid = (roomCenter + map.Get(intent.AmbushWatch).Center) * 0.5f;
            Vector3 inward = roomCenter - doorMid;
            inward.y = 0f;
            inward.Normalize();
            Vector3 beside = Vector3.Cross(Vector3.up, inward).normalized;
            float inside = 1.2f;
            Door door = map.GetDoorBetween(intent.AmbushRoom, intent.AmbushWatch);
            if (door != null && door.LeafLength > 0f)
            {
                // Clear of the leaf on this side: hinge half an opening to the side of the middle, leaf tip a leaf length out.
                // The leaf swings through the height of the chest armour, so the armour's widest reach counts, not just the capsule.
                float hingeToSpot = door.LeafLength + Mathf.Max(Body.Radius, Body.ArmourReach) + 0.05f;
                float sideways = 1.0f - door.Definition.OpeningWidth * 0.5f;
                inside = Mathf.Max(inside, Mathf.Sqrt(Mathf.Max(0f, hingeToSpot * hingeToSpot - sideways * sideways)));
            }

            Vector3 spot = doorMid + inward * inside + beside * 1.0f;
            spot.y = transform.position.y;

            Vector3 toSpot = spot - transform.position;
            toSpot.y = 0f;
            if (toSpot.magnitude > 0.25f)
            {
                IsAtAmbushSpot = false;
                float arrive = BodyMotion.ApproachSpeed(PatrolSpeed * SpeedFactor(), toSpot.magnitude - 0.2f, 180f, BodyMotion.BrakeAccel(Body));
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

        private bool IsPlayerOnPassageRoof(Vector3 playerPos)
        {
            float floorY = CurrentRoom != null ? CurrentRoom.Center.y : (startingRoom != null ? startingRoom.Center.y : 0f);
            if (playerPos.y <= floorY + PropShapes.PassageRoofBottom - 0.15f)
            {
                return false;
            }

            IReadOnlyList<PassageInfo> passages = map.Passages;
            for (int i = 0; i < passages.Count; i++)
            {
                if (passages[i].InZone(playerPos.x, playerPos.z, Passage.ZoneMargin))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Starts, advances and ends this oni's passage game from its own evidence. Nothing here reads the player's real
        /// position or another oni's memory; an ally only counts through this oni's own eyes.
        /// </summary>
        private void UpdatePassageGame(OniIntent intent, float deltaTime)
        {
            IReadOnlyList<PassageInfo> passages = map.Passages;
            if (passages.Count == 0)
            {
                if (PassagePlay.Active)
                {
                    PassagePlay.Clear();
                }

                return;
            }

            if (PassagePlay.Active)
            {
                if (PassagePlay.Passage < 0 || PassagePlay.Passage >= passages.Count)
                {
                    PassagePlay.Clear();
                    return;
                }

                int target = PassagePlay.PlayerId;
                if (lastPerceived.TryGetValue(target, out Vector3 point) &&
                    (map.PassageAt(point.x, point.z, Passage.ZoneMargin) < 0 || IsPlayerOnPassageRoof(point)))
                {
                    // Seen or heard outside every crawl: the game is over and the way out is evidence of a habit.
                    PassageInfo inPlay = passages[PassagePlay.Passage];
                    PassagePlay.SeenOutside(target, inPlay.NearerMouth(point.x, point.z), Intel.Passages);
                    return;
                }

                bool atFarMouth = PassagePlay.Plan == PassagePlan.Flank &&
                                  AtMouth(passages[PassagePlay.Passage], PassagePlay.FarMouth);
                PassagePlay.Tick(deltaTime, atFarMouth, CanEnterPassages);
                return;
            }

            if (intent.State != OniState.Chase ||
                intent.TargetPlayerId < 0 ||
                !lastPerceived.TryGetValue(intent.TargetPlayerId, out Vector3 seenAt))
            {
                return;
            }

            if (IsPlayerOnPassageRoof(seenAt))
            {
                return;
            }

            int index = map.PassageAt(seenAt.x, seenAt.z, Passage.ZoneMargin);
            if (index < 0)
            {
                return;
            }

            PassageInfo passage = passages[index];
            int entry = passage.NearerMouth(transform.position.x, transform.position.z);
            PassagePlay.Begin(
                index, intent.TargetPlayerId, entry, JudgeAlly(index, passage, entry), Intel.Passages, passageRandom, CanEnterPassages);
        }

        /// <summary>Is this oni standing at the waiting spot outside one mouth?</summary>
        private bool AtMouth(PassageInfo passage, int end)
        {
            passage.Mouth(end, Passage.StandOff, out float x, out float z);
            float dx = x - transform.position.x;
            float dz = z - transform.position.z;
            return dx * dx + dz * dz <= 0.4f * 0.4f;
        }

        /// <summary>What this oni itself can see of its allies around this passage.</summary>
        private AllySeen JudgeAlly(int passageIndex, PassageInfo passage, int entry)
        {
            GrayboxGame game = GrayboxGame.Instance;
            if (game == null || game.Onis == null)
            {
                return AllySeen.None;
            }

            passage.Mouth(1 - entry, Passage.StandOff, out float fx, out float fz);
            AllySeen atFarMouth = AllySeen.None;
            foreach (OniController ally in game.Onis)
            {
                // A body still in the scene counts, even if its own thinking is switched off (tests do that).
                if (ally == null || ally == this || !ally.gameObject.activeInHierarchy)
                {
                    continue;
                }

                Vector3 at = ally.transform.position;
                bool allyInPassage = passage.InZone(at.x, at.z, Passage.ZoneMargin) ||
                    (ally.PassagePlay != null && ally.PassagePlay.Active &&
                     ally.PassagePlay.Passage == passageIndex &&
                     ally.PassagePlay.Plan == PassagePlan.Follow);

                if (allyInPassage)
                {
                    return AllySeen.InPassage;
                }

                if (!CanSeeAlly(ally))
                {
                    continue;
                }

                float dx = at.x - fx;
                float dz = at.z - fz;
                if (dx * dx + dz * dz <= 1.5f * 1.5f)
                {
                    atFarMouth = AllySeen.AtFarMouth;
                }
            }

            return atFarMouth;
        }

        /// <summary>
        /// The doorway a transit was started for is still the one on the way: the door between the room the body counts as in and the
        /// next room. Short of the door's plane a transit for another door is dropped (the user's recording, 2026-11-03: the plan
        /// changed while the oni walked to a door, it kept walking through it, then turned back through it again).
        /// </summary>
        private bool IsPlannedDoor(Vector3 mid, Room nextStepRoom)
        {
            if (CurrentRoom == null || nextStepRoom == null)
            {
                return false;
            }

            Vector3 planned = (CurrentRoom.Center + nextStepRoom.Center) * 0.5f - mid;
            planned.y = 0f;
            return planned.sqrMagnitude < 0.01f;
        }

        /// <summary>Where this oni last saw each ally, and when (for telling an ally's door from the player's).</summary>
        private readonly Dictionary<OniController, (Vector3 At, float Time)> allySeen = new Dictionary<OniController, (Vector3, float)>();

        /// <summary>Seconds a sighting of an ally lets this oni put a door noise down to it.</summary>
        private const float AllyMemorySeconds = 4f;

        /// <summary>
        /// A door pusher this oni knows is not the player, for a noise heard at <paramref name="heardAt"/>: an ally it can see, or one
        /// it saw within <see cref="AllyMemorySeconds"/> where it could have walked to the noise since. Any other ally's door is a
        /// door being pushed like any other (the user's call, 2026-11-03: filtering every ally's door out was knowing who pushed it).
        /// </summary>
        public bool RecognisesPusher(IDoorBody pusher, Vector3 heardAt)
        {
            if (!(pusher is OniController ally) || ally == this)
            {
                return false;
            }

            if (CanSeeAlly(ally))
            {
                return true;
            }

            // Seen a moment ago, and the door is where it could have walked since: the oni puts the noise down to it (the user's
            // recording, 2026-11-03: an ally it had just watched pushed a door behind it and the oni turned back to search there).
            if (!allySeen.TryGetValue(ally, out var seen) || Time.time - seen.Time > AllyMemorySeconds)
            {
                return false;
            }

            Vector3 from = seen.At - heardAt;
            from.y = 0f;
            float reach = ally.ChaseSpeed * (Time.time - seen.Time) + 1.5f;
            return from.magnitude <= reach;
        }

        /// <summary>Tells the brain where it sees its allies and which room a walking one heads for (<see cref="OniBrain.SeeAlly"/>).</summary>
        private void NoticeAllies()
        {
            GrayboxGame game = GrayboxGame.Instance;
            if (game == null || game.Onis == null || game.Onis.Count <= 1 || map == null)
            {
                return;
            }

            foreach (OniController ally in game.Onis)
            {
                if (ally == null || ally == this || !ally.isActiveAndEnabled || !CanSeeAlly(ally))
                {
                    continue;
                }

                allySeen[ally] = (ally.PhysicalPosition, Time.time);
                Room room = map.Nearest(ally.PhysicalPosition);
                if (room == null)
                {
                    continue;
                }

                brain.SeeAlly(RoomMap.ToId(room), HeadingRoom(ally, room));
            }
        }

        /// <summary>The room next to <paramref name="room"/> whose door a walking ally is visibly heading for (within about 45 degrees), if any.</summary>
        private RoomId? HeadingRoom(OniController ally, Room room)
        {
            Vector3 v = ally.Rigid != null ? ally.Rigid.linearVelocity : Vector3.zero;
            v.y = 0f;
            if (v.magnitude < AllyWalkingSpeed)
            {
                return null;
            }

            RoomId at = RoomMap.ToId(room);
            Vector3 dir = v.normalized;
            float best = 0.7f;
            RoomId? heading = null;
            foreach (Door door in map.Doors)
            {
                if (door == null || door.FacesNothing || (door.RoomA != at && door.RoomB != at))
                {
                    continue;
                }

                Vector3 to = door.Midpoint - ally.PhysicalPosition;
                to.y = 0f;
                float d = to.magnitude > 0.01f ? Vector3.Dot(to / to.magnitude, dir) : 0f;
                if (d > best)
                {
                    best = d;
                    heading = door.RoomA == at ? door.RoomB : door.RoomA;
                }
            }

            return heading;
        }

        /// <summary>An ally slower than this (planar m/s) is not read as heading anywhere.</summary>
        private const float AllyWalkingSpeed = 0.5f;

        /// <summary>This oni's own sight of an ally: inside its cone and no wall in between.</summary>
        private bool CanSeeAlly(OniController ally)
        {
            Vector3 eye = EyePosition;
            Vector3 at = ally.transform.position;
            Vector3 facing = SightDirection;
            if (!VisionCone.Contains(
                    eye.x, eye.z, facing.x, facing.z, at.x, at.z,
                    VisionHalfAngle, Tuning.VisionRange))
            {
                return false;
            }

            // Smoke between the eyes and the ally hides it like it hides a player (D-083).
            if (SmokeAir.Obscured(eye, at))
            {
                return false;
            }

            // The crawl opening is low (1.2 m): a line to the ally's centre would graze the roof at the mouth, so aim
            // at the part of the body that would actually be seen through the opening.
            Vector3 seen = at - Vector3.up * (0.4f * ally.Body.Scale(ally.CurrentHeight));
            if (LinecastIgnoringSelf(transform, eye, seen, out RaycastHit hit))
            {
                return hit.collider.GetComponentInParent<OniController>() == ally;
            }

            return true;
        }

        /// <summary>The passage game's own movement: crawl in after the player, or stand off the far mouth and wait.</summary>
        private void MoveInPassage()
        {
            IReadOnlyList<PassageInfo> passages = map.Passages;
            if (PassagePlay.Passage < 0 || PassagePlay.Passage >= passages.Count)
            {
                PassagePlay.Clear();
                return;
            }

            PassageInfo passage = passages[PassagePlay.Passage];
            float speed = CurrentChaseSpeed * SpeedFactor();

            if (PassagePlay.Plan == PassagePlan.Flank)
            {
                passage.Mouth(PassagePlay.FarMouth, Passage.StandOff, out float x, out float z);
                Vector3 spot = new Vector3(x, transform.position.y, z);
                float distance = FlatDistance(spot);
                if (distance > 0.4f)
                {
                    // A 150 kg body needs metres to stop: come in no faster than it can brake into the waiting spot,
                    // or it circles the mouth instead of ever standing still there.
                    float brake = BodyMotion.BrakeAccel(Body);
                    float arrive = Mathf.Sqrt(2f * brake * Mathf.Max(0f, distance - 0.4f));
                    MoveToward(spot, Mathf.Clamp(arrive, 0.8f, speed));
                    return;
                }

                // In place: watch the mouth. Turning keeps it alive even while it presses nothing.
                passage.Mouth(PassagePlay.FarMouth, 0f, out float mx, out float mz);
                Vector3 face = new Vector3(mx - transform.position.x, 0f, mz - transform.position.z);
                if (face.sqrMagnitude > 0.0001f)
                {
                    transform.rotation = Quaternion.Slerp(
                        transform.rotation, Quaternion.LookRotation(face.normalized, Vector3.up), TurnSharpness * Time.deltaTime);
                }

                return;
            }

            passage.Mouth(PassagePlay.EntryMouth, 0f, out float ex, out float ez);
            passage.Mouth(PassagePlay.FarMouth, 0f, out float fx, out float fz);
            Vector3 entry = new Vector3(ex, transform.position.y, ez);
            Vector3 far = new Vector3(fx, transform.position.y, fz);
            bool inCrawl = passage.InZone(transform.position.x, transform.position.z, 0f);

            // On the way in, use the room route around props; inside the crawl, go straight down its axis.
            MoveToward(inCrawl ? far : entry, speed, !inCrawl);

            if (FlatDistance(far) <= 0.5f && !canSeePlayer)
            {
                // Came out the far side with nothing in sight: the brain takes over from here.
                int player = PassagePlay.PlayerId;
                PassagePlay.Clear();
                lastPerceived.Remove(player);
            }
        }

        private void CheckSpikeHazard()
        {
            if (CurrentRoom == null || CurrentRoom.Hazard == null || !CurrentRoom.Hazard.IsActive)
            {
                return;
            }

            if (Body == null || !Body.VulnerableToFloorSpikes || SpikeSlowTimer > 0f)
            {
                return;
            }

            float roomFloorY = CurrentRoom.Center.y;
            float feetY = transform.position.y - appliedHeight * 0.5f;
            if (feetY > roomFloorY + 0.3f)
            {
                return;
            }

            SpikeSlowTimer = Body.SpikeSlowDuration;
            if (GrayboxAudio.Instance != null)
            {
                GrayboxAudio.Instance.PlaySpikeFleshImpale();
            }
            TriggerRoar();
        }

        /// <summary>The oni stops bashing: the blow in the swing is lost, the wall keeps what it took.</summary>
        private void StopBashingCrack()
        {
            BashingCrack = null;
            crackBashTimer = 0f;
        }

        /// <summary>
        /// The next step crosses a cracked wall (<see cref="OniWayLayout"/> lets the brain plan through one): walk to the point
        /// <see cref="CrackStandOff"/> in front of its face on the line between the two rooms' middles, face the wall square, and bash it once every
        /// <see cref="CrackRules.KickSeconds"/> until it breaks; then the next tick goes through the hole as through any doorway. Returns true while
        /// this is what the oni is doing (walking up, waiting for the floor to be still, or bashing). A plan that no longer crosses the wall, or a chase
        /// in sight, stops it. Each blow is a survivor's kick times the kind's <see cref="OniArchetypeDefinition.CrackBlowFactor"/>, as loud as a kick.
        /// </summary>
        private bool BashCrackOnTheWay(OniIntent intent)
        {
            CrackedWall crack = null;
            Room step = null;
            if (map != null && map.Cracks.Count > 0 && CurrentRoom != null && !intent.PursueDirect)
            {
                step = map.Get(intent.NextRoom);
                if (step != null && step != CurrentRoom)
                {
                    crack = map.CrackBetween(RoomMap.ToId(CurrentRoom), intent.NextRoom);
                }
            }

            if (crack == null)
            {
                StopBashingCrack();
                return false;
            }

            Vector3 mid = (CurrentRoom.Center + step.Center) * 0.5f;
            Vector3 axis = step.Center - CurrentRoom.Center;
            axis.y = 0f;
            axis.Normalize();
            Vector3 rel = transform.position - mid;
            rel.y = 0f;
            float along = Vector3.Dot(rel, axis);
            float side = Mathf.Abs(Vector3.Dot(rel, Vector3.Cross(Vector3.up, axis)));
            // The room's half wall is 0.25 m thick, ending at the edge's middle: its face is that far in front of it.
            float standAt = -(0.25f + CrackStandOff);
            bool arrived = along >= standAt - 0.04f && side <= 0.9f;
            inDoorwayTransit = false;
            if (!arrived)
            {
                StopBashingCrack();
                Vector3 stand = mid + axis * standAt;
                stand.y = transform.position.y;
                float speed = (intent.State == OniState.Chase ? CurrentChaseSpeed
                    : Effort.TopSpeed(PatrolSpeed, intent.State == OniState.Investigate ? InvestigateSpeed : PatrolSpeed, CurrentEffort)) * SpeedFactor();
                Vector3 toStand = stand - transform.position;
                toStand.y = 0f;
                speed = BodyMotion.ApproachSpeed(speed, toStand.magnitude, 180f, BodyMotion.BrakeAccel(Body));
                MoveToward(stand, speed);
                return true;
            }

            // At the wall: stand, face it square, and bash when it can be hit (not while the floor moves or a move has not docked yet).
            Quaternion square = Quaternion.LookRotation(axis);
            transform.rotation = Quaternion.Slerp(transform.rotation, square, TurnSharpness * Time.deltaTime);
            if (!crack.IsHittable || Quaternion.Angle(transform.rotation, square) > 20f || IsGrabbing || IsStunned)
            {
                StopBashingCrack();
                return true;
            }

            if (BashingCrack == null)
            {
                // The bash state starts now, and its clip lands the blow CrackContactSeconds into every loop: the first blow comes that long
                // after it starts, then one every KickSeconds (the loop's length).
                crackBashTimer = CrackRules.KickSeconds - CrackContactSeconds;
            }

            BashingCrack = crack;
            crackBashTimer += Time.deltaTime;
            if (crackBashTimer >= CrackRules.KickSeconds)
            {
                crackBashTimer -= CrackRules.KickSeconds;
                CrackBlows++;
                // On the face, at the fist's or toe's height at contact: that is where the crater is, and whether the sign is hit.
                Vector3 struck = mid - axis * 0.25f;
                struck.y = CurrentRoom.Center.y + OniArchetypeCatalog.For(Archetype).CrackBashHeight;
                crack.TakeBlow(CrackRules.OniBlowMomentum(CrackBlowFactor), CrackRules.KickLoudness, struck, this);
                if (crack == null || crack.IsBroken)
                {
                    StopBashingCrack();
                }
            }

            return true;
        }

        private bool CheckBarricadedDoorBash()
        {
            if (map == null || map.Doors == null) return false;

            foreach (Door door in map.Doors)
            {
                if (door == null || !door.IsBarricaded) continue;

                Vector3 diff = door.Midpoint - transform.position;
                diff.y = 0f;
                if (diff.sqrMagnitude <= 1.8f * 1.8f)
                {
                    Vector3 toDoor = diff.normalized;
                    if (Vector3.Dot(transform.forward, toDoor) > 0.15f)
                    {
                        if (Time.time - lastDoorBashTime >= DoorBashCooldown)
                        {
                            lastDoorBashTime = Time.time;
                            TriggerAttack();
                            StunTimer = 0.45f;
                            if (GrayboxAudio.Instance != null)
                            {
                                GrayboxAudio.Instance.PlayDoorBash();
                            }
                            door.TakeBarricadeHit(BarricadeBashDamage);
                        }
                        return true;
                    }
                }
            }

            return false;
        }

        private float SpeedFactor()
        {
            if (StunTimer > 0f)
            {
                return 0f;
            }

            float factor = 1f;

            if (SpikeSlowTimer > 0f && Body != null)
            {
                factor *= Body.SpikeSlowFactor;
            }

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
            if (CheckBarricadedDoorBash())
            {
                return;
            }

            if (BashCrackOnTheWay(intent))
            {
                return;
            }

            Room next = map.Get(intent.NextRoom);
            Vector3 target = next.Center;
            PlayerRig pursued = null;

            if (intent.PursueDirect)
            {
                pursued = PursuedPlayer(intent.TargetPlayerId);
                if (pursued != null)
                {
                    target = pursued.transform.position;
                }
            }

            Room targetRoom = map.Nearest(target);
            bool movingToOtherRoom = targetRoom != CurrentRoom && CurrentRoom != null && targetRoom != null;

            if (movingToOtherRoom)
            {
                Room nextStepRoom = (next != CurrentRoom && next != null) ? next : targetRoom;
                Door connectingDoor = map != null ? map.GetDoorBetween(RoomMap.ToId(CurrentRoom), RoomMap.ToId(nextStepRoom)) : null;
                // Wall-less MegaChamber open boundary: no physical door or wall separates these merged hexes,
                // so skip narrow doorway alignment and let the oni glide straight across the hall.
                bool openMegaBoundary = connectingDoor == null
                    && !Physics.Linecast(
                        CurrentRoom.Center + Vector3.up * 1.2f,
                        nextStepRoom.Center + Vector3.up * 1.2f,
                        1 << GrayboxLayers.TallWall);
                bool doorPassable = connectingDoor == null || connectingDoor.CanOniPass();

                if (openMegaBoundary || !doorPassable)
                {
                    inDoorwayTransit = false;
                }
                else if (inDoorwayTransit && Vector3.Dot(transform.position - doorwayMid, doorwayAxis) < 0.75f &&
                         (Vector3.Dot(transform.position - doorwayMid, doorwayAxis) >= 0f || IsPlannedDoor(doorwayMid, nextStepRoom)))
                {
                    // Still going through the last door: the room it counts as being in flips at the door's plane, and lining up
                    // for the next door from there pulled it back through this one (it swung across the doorway, back and forth).
                    // Not yet at the door's plane, it still gives way to an oni coming the other way further in.
                    float progress = Vector3.Dot(transform.position - doorwayMid, doorwayAxis);
                    if (progress < 0f && GiveWay(doorwayMid, doorwayAxis, progress, out OniController coming))
                    {
                        inDoorwayTransit = false;
                        DoorLane(connectingDoor, out _, out float waitAt, out _);
                        target = WaitSpot(doorwayMid, doorwayAxis, waitAt, coming);
                        target.y = transform.position.y;
                    }
                }
                else
                {
                    Vector3 door = (CurrentRoom.Center + nextStepRoom.Center) * 0.5f;
                    Vector3 axis = (nextStepRoom.Center - CurrentRoom.Center).normalized;
                    DoorLane(connectingDoor, out float lane, out float approach, out float half);
                    Vector3 rel = transform.position - door;
                    rel.y = 0f;
                    float along = Vector3.Dot(rel, axis);
                    float side = Mathf.Abs(Vector3.Dot(rel, Vector3.Cross(Vector3.up, axis).normalized));

                    // Straight through when the line to the far side (a metre past the door) crosses the door's plane inside the lane,
                    // or the body is already in the opening; otherwise first to the point in front of the door on its axis, as a person
                    // walks up to a doorway. Heading for the next room's centre ran the body into the wall beside the door, and it slid
                    // along it facing the wall (the user's pick, 2026-11-02, "改成先對準門口").
                    float crossing = along < 0.75f ? side / (1f - along) : 0f;
                    bool inOpening = along > -0.3f && side < half;
                    if (along < 0f && GiveWay(door, axis, along, out OniController coming))
                    {
                        // Another oni has the doorway (coming the other way with the right of way, or ahead going the same way): wait (WaitSpot).
                        inDoorwayTransit = false;
                        target = WaitSpot(door, axis, approach, coming);
                        target.y = transform.position.y;
                    }
                    else if (along < 0.75f && (crossing <= lane || inOpening))
                    {
                        inDoorwayTransit = true;
                        doorwayMid = door;
                        doorwayAxis = axis;
                    }
                    else if (along < 0.75f && FreeApproach(door, axis, approach, out Vector3 lineUp))
                    {
                        inDoorwayTransit = false;
                        target = lineUp;
                        target.y = transform.position.y;
                    }
                    else if (along < 0.75f)
                    {
                        // Nowhere on the axis to line up (a prop stands there): straight for the doorway as before.
                        inDoorwayTransit = true;
                        doorwayMid = door;
                        doorwayAxis = axis;
                    }
                }
            }

            if (inDoorwayTransit)
            {
                Vector3 toDoor = transform.position - doorwayMid;
                float dot = Vector3.Dot(toDoor, doorwayAxis);
                if (dot >= 0.75f || dot < -6f)
                {
                    inDoorwayTransit = false;
                }
                else
                {
                    // Back onto the axis at once (the leaf's push sends a frictionless body 0.3-0.5 m aside, and a Breaker has 0.11 m a side): a point on
                    // the axis a little ahead, not the far side, which only straightens it when it is too late and its shoulders are on the post.
                    target = doorwayMid + doorwayAxis * Mathf.Min(1.0f, dot + DoorAxisLookAhead);
                }
            }

            float speed = (intent.State == OniState.Chase || intent.PursueDirect)
                ? CurrentChaseSpeed
                : Effort.TopSpeed(PatrolSpeed, intent.State == OniState.Investigate ? InvestigateSpeed : PatrolSpeed, CurrentEffort);
            speed *= SpeedFactor();

            if (target != next.Center && !intent.PursueDirect && !inDoorwayTransit)
            {
                Vector3 toDoor = target - transform.position;
                Vector3 onward = next.Center - target;
                toDoor.y = 0f;
                onward.y = 0f;
                speed = BodyMotion.ApproachSpeed(speed, toDoor.magnitude, Vector3.Angle(toDoor, onward), BodyMotion.BrakeAccel(Body));
            }

            MoveToward(target, speed);
        }

        private readonly Dictionary<(RoomId, RoomId), (bool Fits, (int, int) From, (int, int) To)> doorFits = new Dictionary<(RoomId, RoomId), (bool, (int, int), (int, int))>();

        /// <summary>
        /// This body can walk up to the door between <paramref name="from"/> and <paramref name="to"/> on both sides: in each room the
        /// line-up point (<see cref="FreeApproach"/>) lies in the room proper. A door a prop leaves no room for (a cooling tower standing
        /// in front of it, inflated by a heavy oni's half width) counts as closed to this oni, as a turnstile does, so its brain routes
        /// round instead of sending it to stand at the tower (the user's pick, 2026-11-02). Rooms without props always fit; the answer
        /// is kept until the props change.
        /// </summary>
        public bool BodyFitsDoor(RoomId from, RoomId to)
        {
            if (map == null)
            {
                return true;
            }

            (int, int) fromVersion = map.PropVersionOf(from), toVersion = map.PropVersionOf(to);
            if (doorFits.TryGetValue((from, to), out var kept) && kept.From == fromVersion && kept.To == toVersion)
            {
                return kept.Fits;
            }

            Room a = map.Get(from), b = map.Get(to);
            bool fits = a == null || b == null || (SideFits(a, b) && SideFits(b, a));
            doorFits[(from, to)] = (fits, fromVersion, toVersion);
            return fits;
        }

        private bool SideFits(Room room, Room other) => NavBlocks.SideFits(map, GridFor(room), room, other, Body, !standingOnly);

        /// <summary>
        /// Where to wait for <paramref name="coming"/>. Coming the other way: beside the door's axis at the line-up distance, far enough to
        /// the side that it walks past along the axis without touching (both bodies' widest half widths and 0.1 m), on whichever side the
        /// floor is free; else the line-up point itself. Going the same way ahead: behind, out of the doorway (see the code).
        /// </summary>
        private Vector3 WaitSpot(Vector3 door, Vector3 axis, float approach, OniController coming)
        {
            if (coming != null && SeenGoingThrough(coming, door, axis, out Vector3 theirAxis, out _) && Vector3.Dot(theirAxis, axis) > 0.5f)
            {
                // Queueing behind one going the same way: wait where it is now, or as far back as its own half width and a hand clear
                // of the doorway if it is closer than that.
                float along = Vector3.Dot(transform.position - door, axis);
                float back = Mathf.Max(-along, Body.ClearanceRadius(0f, float.MaxValue) + 0.3f);
                Vector3 sideways = Vector3.Cross(Vector3.up, axis).normalized;
                return door - axis * back + sideways * Vector3.Dot(transform.position - door, sideways);
            }

            float aside = Body.ClearanceRadius(0f, float.MaxValue) + (coming != null ? coming.Body.ClearanceRadius(0f, float.MaxValue) : Body.Radius) + 0.1f;
            Vector3 across = Vector3.Cross(Vector3.up, axis).normalized;
            RoomNavGrid grid = GridFor(CurrentRoom);
            Vector3 front = door - axis * approach;
            foreach (float sign in new[] { 1f, -1f })
            {
                Vector3 spot = front + across * (sign * aside);
                if (grid == null || (!grid.IsBlocked(spot.x, spot.z, !standingOnly) && grid.InMainRegion(spot.x, spot.z, !standingOnly)))
                {
                    return spot;
                }
            }

            return FreeApproach(door, axis, approach, out Vector3 lineUp) ? lineUp : front;
        }

        /// <summary>
        /// What this oni can tell of an ally at the door whose middle is <paramref name="mid"/>: the ally is seen
        /// (<see cref="CanSeeAlly"/>) or close enough to feel (<see cref="AllyFeelDistance"/>), it stands in front of or in the
        /// opening, within <see cref="DoorwayWatchDepth"/> of it and not wider of the axis than the opening, and it walks
        /// (or, nearly still, faces) along the door's axis. Its way through is that direction; <paramref name="theirs"/> is how
        /// far past the middle it is along it (negative before it). Only its body is read, never what it plans (the user's
        /// call, 2026-11-03: knowing an ally was about to go through was knowing its mind).
        /// </summary>
        private bool SeenGoingThrough(OniController other, Vector3 mid, Vector3 axis, out Vector3 theirAxis, out float theirs)
        {
            theirAxis = axis;
            theirs = 0f;
            Vector3 rel = other.PhysicalPosition - mid;
            rel.y = 0f;
            Vector3 across = Vector3.Cross(Vector3.up, axis).normalized;
            if (Mathf.Abs(Vector3.Dot(rel, across)) > DoorwayWatchHalfWidth)
            {
                return false;
            }

            Vector3 mine = PhysicalPosition - other.PhysicalPosition;
            mine.y = 0f;
            if (mine.magnitude > AllyFeelDistance && !CanSeeAlly(other))
            {
                return false;
            }

            Vector3 v = other.Rigid != null ? other.Rigid.linearVelocity : Vector3.zero;
            v.y = 0f;
            Vector3 way = v.magnitude >= AllyWalkingSpeed ? v.normalized : other.transform.forward;
            way.y = 0f;
            float c = Vector3.Dot(way.normalized, axis);
            if (Mathf.Abs(c) < 0.5f)
            {
                return false;
            }

            theirAxis = c > 0f ? axis : -axis;
            theirs = Vector3.Dot(rel, theirAxis);
            return theirs > -DoorwayWatchDepth && theirs < 0.75f;
        }

        /// <summary>An ally this close (planar m) is felt without being seen, as <see cref="HasAllyBlocking"/> does.</summary>
        private const float AllyFeelDistance = 1.8f;

        /// <summary>How far in front of a door (m) an ally counts as about to go through it.</summary>
        private const float DoorwayWatchDepth = 2.5f;

        /// <summary>How far to the side of a door's axis (m) an ally counts as at that door: half the 1.8 m opening and a body radius.</summary>
        private const float DoorwayWatchHalfWidth = 1.4f;

        /// <summary>Another oni is going through this door: the other way with the right of way (<see cref="DoorwayPriority"/>), or the same way further in.</summary>
        private bool GiveWay(Vector3 mid, Vector3 axis, float progress) => GiveWay(mid, axis, progress, out _);

        private bool GiveWay(Vector3 mid, Vector3 axis, float progress, out OniController coming)
        {
            coming = null;
            GrayboxGame game = GrayboxGame.Instance;
            if (game == null)
            {
                return false;
            }

            foreach (OniController other in game.Onis)
            {
                if (other == null || other == this || !other.isActiveAndEnabled)
                {
                    continue;
                }

                if (!SeenGoingThrough(other, mid, axis, out Vector3 theirAxis, out float theirs))
                {
                    continue;
                }

                float facing = Vector3.Dot(theirAxis, axis);
                bool oncoming = facing < -0.5f && DoorwayPriority.Yields(progress, OniId, theirs, other.OniId);
                // The same way and further in: a doorway takes one at a time, so this one queues behind (the two onis that walked
                // together pushed into each other in the door, and the one knocked off the axis kept backing out to line up again).
                bool ahead = facing > 0.5f && theirs > progress + DoorwayPriority.Tie;
                if (oncoming || ahead)
                {
                    coming = other;
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Puts this oni's no-evidence clock at its share of the ambush period, the <paramref name="index"/>-th of
        /// <paramref name="count"/> onis (<see cref="OniIntel.StaggeredStart"/>); kept across round resets.
        /// </summary>
        public void StaggerClock(int index, int count)
        {
            OniIntel own = Intel;
            if (own == null)
            {
                return;
            }

            own.ClockStart = OniIntel.StaggeredStart(index, count, own.Tuning.AmbushAfterSeconds);
            own.Reset();
        }

        /// <summary>Where this oni would line up to go from its current room into <paramref name="next"/> (see <see cref="FreeApproach"/>); false when the axis is taken or there is no such room.</summary>
        public bool LineUpPoint(Room next, out Vector3 point)
        {
            point = Vector3.zero;
            if (CurrentRoom == null || next == null || next == CurrentRoom)
            {
                return false;
            }

            Door connecting = map != null ? map.GetDoorBetween(RoomMap.ToId(CurrentRoom), RoomMap.ToId(next)) : null;
            Vector3 door = (CurrentRoom.Center + next.Center) * 0.5f;
            Vector3 axis = (next.Center - CurrentRoom.Center).normalized;
            DoorLane(connecting, out _, out float approach, out _);
            return FreeApproach(door, axis, approach, out point);
        }

        /// <summary>
        /// The point on the door's axis where this body lines up: <paramref name="approach"/> in front of the door, or, when a prop
        /// (inflated by the body's clearance) takes that spot, the free point on the axis nearest to it, closer to the door or further
        /// back (every 0.25 m, from 0.25 m in front of the door to 2.5 m past the approach). Closer than a leaf length is still fine to
        /// push from: a pushed leaf swings away from the pusher. An approach point inside a block made the route planner leave the body
        /// where it stood (no way to a blocked cell, so the waypoint was its own position): the Breaker stood still in front of the spawn
        /// room's door, whose axis the cooling tower takes from 1.0 m in (the user's recording, 2026-11-02). False when the whole axis
        /// is taken. The point must also lie in the room proper (<see cref="RoomNavGrid.InMainRegion"/>), not in a pocket cut off from it.
        /// </summary>
        private bool FreeApproach(Vector3 door, Vector3 axis, float approach, out Vector3 point) =>
            FreeApproach(GridFor(CurrentRoom), door, axis, approach, out point);

        private bool FreeApproach(RoomNavGrid grid, Vector3 door, Vector3 axis, float approach, out Vector3 point)
        {
            bool free = DoorwayClearance.FreeApproach(grid, door.x, door.z, axis.x, axis.z, approach, !standingOnly, out float x, out float z);
            point = new Vector3(x, door.y, z);
            return free;
        }

        /// <summary>
        /// The way through a doorway for this body: <paramref name="lane"/> = how far its centre may be off the door's axis and still pass
        /// clear of the posts (half the opening less the body's widest half width, at least 5 cm); <paramref name="approach"/> = how far in
        /// front of the door it lines up: a leaf length plus that half width, so a leaf swinging toward it clears it (the same distance as
        /// the ambush spot); <paramref name="half"/> = half the opening.
        /// </summary>
        private void DoorLane(Door door, out float lane, out float approach, out float half) =>
            NavBlocks.DoorLane(door, Body, out lane, out approach, out half);

        /// <summary>Wants to head for <paramref name="target"/> at <paramref name="speed"/>; <see cref="Drive"/> does the moving.</summary>
        private void MoveToward(Vector3 target, float speed) => MoveToward(target, speed, true);

        /// <summary>As above; with <paramref name="steer"/> false it heads straight there (inside a crawl, which has no props).</summary>
        private void MoveToward(Vector3 target, float speed, bool steer)
        {
            if (steer)
            {
                target = Steer(target);
            }

            Vector3 direction = target - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.001f)
            {
                return;
            }

            if (steer)
            {
                Vector3 allyAvoidance = ComputeAllyAvoidance();
                if (allyAvoidance.sqrMagnitude > 0.001f)
                {
                    direction = (direction.normalized + allyAvoidance * 0.8f).normalized;
                }
            }

            // A body that cannot (or need not) move still turns to face where it wants to go.
            if (speed > 0f)
            {
                pressing = direction.normalized * speed;
            }

            // Square to the door while going through: its boxes do not fit the opening turned.
            transform.rotation = Quaternion.Slerp(
                transform.rotation,
                Quaternion.LookRotation(inDoorwayTransit ? doorwayAxis : direction.normalized),
                TurnSharpness * Time.deltaTime
            );
        }

        private OniController GetLeadingAllyInSameRoom(Vector3 target)
        {
            GrayboxGame game = GrayboxGame.Instance;
            if (game == null || game.Onis == null || game.Onis.Count <= 1 || CurrentRoom == null)
            {
                return null;
            }

            Vector3 myPos = transform.position;
            float myDistToTarget = (new Vector2(target.x - myPos.x, target.z - myPos.z)).magnitude;

            for (int i = 0; i < game.Onis.Count; i++)
            {
                OniController ally = game.Onis[i];
                if (ally == null || ally == this || !ally.isActiveAndEnabled)
                {
                    continue;
                }

                if (ally.CurrentRoom != CurrentRoom)
                {
                    continue;
                }

                Vector3 allyPos = ally.transform.position;
                Vector3 toAlly = allyPos - myPos;
                toAlly.y = 0f;
                float distToAlly = toAlly.magnitude;

                if (distToAlly > 7f)
                {
                    continue;
                }

                float allyDistToTarget = (new Vector2(target.x - allyPos.x, target.z - allyPos.z)).magnitude;

                bool isCloserToTarget = allyDistToTarget < myDistToTarget - 0.2f ||
                    (Mathf.Abs(allyDistToTarget - myDistToTarget) <= 0.2f && ally.OniId < OniId);
                bool isInFront = distToAlly < 2.5f && Vector3.Dot(transform.forward, toAlly.normalized) > 0.2f;

                if (isCloserToTarget || isInFront)
                {
                    return ally;
                }
            }

            return null;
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

            float avoidX = float.NaN;
            float avoidZ = float.NaN;
            float avoidRadius = 0f;
            bool allyMoved = false;

            OniController leadingAlly = GetLeadingAllyInSameRoom(target);
            if (leadingAlly != null)
            {
                Vector3 allyPos = leadingAlly.transform.position;
                avoidX = allyPos.x;
                avoidZ = allyPos.z;
                avoidRadius = 1.0f;
                if ((new Vector2(avoidX - lastAvoidPos.x, avoidZ - lastAvoidPos.y)).sqrMagnitude > 0.36f)
                {
                    allyMoved = true;
                    lastAvoidPos = new Vector2(avoidX, avoidZ);
                }
            }
            else if (!float.IsNaN(lastAvoidPos.x))
            {
                allyMoved = true;
                lastAvoidPos = new Vector2(float.NaN, float.NaN);
            }

            Vector3 flatTarget = new Vector3(target.x, 0f, target.z);
            if (CurrentRoom != waypointRoom || Time.time >= nextReplanAt || allyMoved || (flatTarget - waypointFor).sqrMagnitude > 0.25f)
            {
                waypointRoom = CurrentRoom;
                waypointFor = flatTarget;
                nextReplanAt = Time.time + ReplanInterval;
                bool routed = grid.NextWaypoint(
                    transform.position.x, transform.position.z, target.x, target.z, !standingOnly,
                    out float wx, out float wz,
                    avoidX, avoidZ, avoidRadius);
                // No way on in the grid (a pocket it shows closed, the body squeezed in by contact): head straight for the target
                // and let the contacts and the unstick back-off sort it out, as an empty room does.
                waypoint = routed ? new Vector3(wx, 0f, wz) : new Vector3(target.x, 0f, target.z);
                // Going for a door the grid shows closed off from here (a tower beside it): "as close as this body gets" is its own feet, and it stood there with nothing
                // to press against, so the back-off never came (13 s, floor 3). The door is the way on: straight for it for a while, and the contacts sort it out. Only
                // for this one plan it paced: a step toward the door, then the grid's nearest cell back, 0.5 m to and fro for 90 s.
                if (inDoorwayTransit && (new Vector2(waypoint.x - transform.position.x, waypoint.z - transform.position.z)).sqrMagnitude < 0.01f)
                {
                    straightForDoorUntil = Time.time + StraightForDoorSeconds;
                }
            }

            if (inDoorwayTransit && Time.time < straightForDoorUntil)
            {
                steerPoint = target;
                return steerPoint;
            }

            // Passing the waypoint before the next replan: aim straight once the way is clear.
            steerPoint = grid.StraightClear(
                transform.position.x, transform.position.z, target.x, target.z, !standingOnly,
                avoidX, avoidZ, avoidRadius)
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
                // Duck only once the low body is actually in reach: bending takes half a second, and starting any
                // earlier would let a standing oni finish the duck in time to grab a well-timed fast slide.
                lowTarget = pursued != null &&
                            FlatDistance(pursued.transform.position) <= Body.CatchReach &&
                            !IsWalledOff(pursued) &&
                            pursued.Controller.PhysicalPosition.y - (PhysicalPosition.y - Body.Height * 0.5f) + pursued.Controller.CurrentHeight < Body.GrabLow;
            }

            if (standingOnly)
            {
                // A flank runs around the crawl on its feet; it never ducks through it.
                PostureState.Set(Posture.Stand);
            }
            else if (lowAhead || lowTarget || overhead < Body.Height)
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
                float wanted = Mathf.Min(pressing.magnitude * CrouchSpeedFactor, CrouchTopSpeed);
                pressing = pressing.sqrMagnitude > 0f ? pressing.normalized * wanted : Vector3.zero;

                // A crouched body creeps: it cannot carry its running speed into a crawl.
                float carried = planar.Length;
                if (carried > CrouchTopSpeed)
                {
                    float scale = CrouchTopSpeed / carried;
                    planar = new Planar(planar.X * scale, planar.Z * scale);
                }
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

            if (Capsule != null && Mathf.Abs(height - appliedHeight) > 0.0001f)
            {
                // The capsule grows or shrinks about its centre, so the centre moves half the change and the feet stay on the floor.
                Vector3 lifted = PhysicalPosition + Vector3.up * ((height - appliedHeight) * 0.5f);
                Rigid.position = lifted;
                transform.position = lifted;
                RigidCharacter.SizeCapsule(Capsule, height, -height * 0.5f);
                FitColliders(height);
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

            if (gridRadius != Body.Radius || gridStand != Body.Height || gridCrouch != Body.CrouchHeight || gridDrive != Body.DriveForce || gridSpeed != PatrolSpeed)
            {
                grids.Clear();
                doorFits.Clear();
                gridRadius = Body.Radius;
                gridStand = Body.Height;
                gridCrouch = Body.CrouchHeight;
                gridDrive = Body.DriveForce;
                gridSpeed = PatrolSpeed;
                waypointRoom = null;
            }

            (int, int) version = map.PropVersionOf(RoomMap.ToId(room));
            if (grids.TryGetValue(room, out var kept) && kept.Version == version)
            {
                return kept.Grid;
            }

            RoomNavGrid grid = NavBlocks.Grid(map, room, Body, PatrolSpeed);
            grids[room] = (grid, version);
            if (room == waypointRoom)
            {
                waypointRoom = null;
            }

            return grid;
        }

        /// <summary>
        /// The legs push the body (D-061): the force that takes the velocity toward what the oni wants, limited by the drive,
        /// the brake and what the soles grip (<see cref="BodyMotion.LegForce"/>). Walls, props, doors and other characters
        /// are the physics engine's to resolve.
        /// </summary>
        private void FixedUpdate()
        {
            if (Rigid == null || Rigid.isKinematic)
            {
                groundVelocity = Vector3.zero;
                groundPlatform = null;
                return;
            }

            groundVelocity = RigidCharacter.GroundVelocity(Rigid, Capsule, out RoomPlatform platform, out bool onFloor);
            groundPlatform = platform;
            if (platform != null || onFloor)
            {
                floorPlatform = platform;
            }

            CurrentSurface = RoomSurfaceLayer.SampleAt(map, PhysicalPosition);
            float traction = SurfaceCatalog.For(CurrentSurface).TractionFactor;
            Planar force = BodyMotion.LegForce(planar, legWanted, Body, CurrentEffort, Time.fixedDeltaTime, traction);
            Vector3 push = new Vector3(force.X, 0f, force.Z);
            Rigid.AddForce(push, ForceMode.Force);
            RigidCharacter.StepUp(Rigid, Capsule, transform, legWanted, push, Time.fixedDeltaTime, Armour, Shoulders, Legs);
        }

        /// <summary>A prop bolted down has no body of its own to report a hit; the character that ran into it does.</summary>
        private void ReportAnchoredProp(Collision collision)
        {
            IPhysicalProp prop = collision.collider.GetComponentInParent<IPhysicalProp>();
            if (prop != null && prop.Spec.Anchored)
            {
                CharacterContacts.ReportProp(this, prop, collision.impulse.magnitude, collision.GetContact(0).point);
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            ReportAnchoredProp(collision);
            IPhysicalBody other = collision.collider.GetComponentInParent<IPhysicalBody>();
            if (other != null && !ReferenceEquals(other, this))
            {
                CharacterContacts.Report(this, other, collision.impulse.magnitude);
            }
        }

        /// <summary>The brain's target if it is still in the maze, otherwise the nearest player that is.</summary>
        private PlayerRig PursuedPlayer(int targetId)
        {
            PlayerRig nearest = null;
            float nearestDistance = float.MaxValue;
            foreach (PlayerRig rig in players)
            {
                if (!rig.IsInPlay)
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
        /// How a touch on this player lands: a miss, a graze or a grab. Reach and heights are measured from the floor. The
        /// grab only drops once the oni has (nearly) finished crouching, so a fast slide gets under an oni that has only
        /// started to bend.
        /// </summary>
        private Contact GradeContact(PlayerRig rig)
        {
            bool crouched = CurrentHeight <= Body.CrouchHeight + 0.1f;
            float scale = crouched ? Body.Scale(CurrentHeight) : 1f;
            float oniFeetY = transform.position.y - CurrentHeight * 0.5f;
            float playerFeetRel = rig.transform.position.y - oniFeetY;
            Vector3 forward = rig.transform.forward;
            Vector3 toOni = transform.position - rig.transform.position;
            // A grab closes where this oni's hand meets this player's chest, not at a fixed distance.
            ContactTuning.SolidGrabDistance = GrabGeometry.HoldDistance(Body, rig.Controller.Body);

            // Someone standing on a block cannot be closed with: the block keeps the body off, so the hold's distance is never reached and a
            // short-armed oni grazed for ever (the user's recording, 2026-11-06). The hand takes the shin wherever it reaches, and hauls (PlayerGrab.IsPullingDown).
            if (playerFeetRel > RigidCharacter.MaxStep)
            {
                ContactTuning.SolidGrabDistance = Body.CatchReach;
            }

            return ContactRules.Classify(
                FlatDistance(rig.transform.position), Body.CatchReach,
                Body.GrabLow * scale, Body.GrabHigh * scale,
                playerFeetRel, playerFeetRel + rig.Controller.CurrentHeight,
                rig.Controller.IsSliding,
                new Planar(forward.x, forward.z), new Planar(toOni.x, toOni.z),
                new Planar(PlanarVelocity.x, PlanarVelocity.z),
                new Planar(rig.Controller.PlanarVelocity.x, rig.Controller.PlanarVelocity.z), ContactTuning);
        }

        /// <summary>Oni mass times the speed it closes on the player with; picks the value inside the Hit tier.</summary>
        private float ContactMomentum(PlayerRig rig)
        {
            Vector3 toPlayer = rig.transform.position - transform.position;
            Vector3 playerVelocity = rig.Controller.PlanarVelocity;
            return DamageRules.ClosingMomentum(
                Body.Mass,
                new Planar(PlanarVelocity.x, PlanarVelocity.z),
                new Planar(playerVelocity.x, playerVelocity.z),
                new Planar(toPlayer.x, toPlayer.z));
        }

        private void TryCatch()
        {
            if (Time.time < nextCatchAt || IsGrabbing || IsStunned)
            {
                return;
            }

            foreach (PlayerRig rig in players)
            {
                // A held or knocked-down player is already someone's; nobody else can take them.
                if (!rig.IsInPlay || (rig.Grab != null && rig.Grab.IsBusy))
                {
                    continue;
                }

                Contact contact = GradeContact(rig);
                if (contact.Grade == ContactGrade.Miss || IsWalledOff(rig))
                {
                    continue;
                }

                float momentum = ContactMomentum(rig);
                // Just free (or up): no new grab for a moment, the hand only grazes (spec 6.3: not invulnerable).
                if (contact.Grade == ContactGrade.Graze || !rig.Grab.CanBeGrabbed)
                {
                    if (rig.Health.Apply(DamageEvent.FromContact(DamageTier.Graze, momentum, "oni", DamageTuning)))
                    {
                        GrayboxGame.Instance?.Stats.AddGraze();
                        rig.Controller.Stagger(0.4f, 0.5f);
                        rig.Controller.EmitNoise(1.5f);
                        // A swipe that only caught fingertips is quick to try again: pull the hand back and reach once more.
                        nextCatchAt = Time.time + GrazeCooldown;
                        return;
                    }
                }
                else if (rig.Grab.Begin(this, momentum))
                {
                    return;
                }
            }
        }
    }
}

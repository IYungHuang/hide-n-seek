using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    [RequireComponent(typeof(PlayerStamina))]
    public class PlayerController : MonoBehaviour, IPushSource, IDoorBody, IPhysicalBody
    {
        public float WalkSpeed = 2.8f;
        public float RunSpeed = 4.6f;
        public float SprintSpeed = 7.2f;
        public float CrouchSpeed = 1.4f;
        public float MouseSensitivity = 2f;
        public float JumpHeight = 0.9f;
        public float LandingNoiseSeconds = 0.45f;
        public SlideTuning Slide = new SlideTuning();
        public Camera Cam;

        /// <summary>The numbers the rules use for this character. A model swap changes these, not the code.</summary>
        public BodySpec Body = BodySpec.Player();

        /// <summary>How long after a hit the pose says "hurt".</summary>
        public float HurtPulseSeconds = 0.25f;

        /// <summary>Where intent comes from. Defaults to keyboard and mouse; swap for touch, bots, or network input.</summary>
        public IPlayerInput InputSource;

        /// <summary>What the views were last told this player is doing.</summary>
        public CharacterPose Pose { get; private set; }

        /// <summary>An out or escaped player stands still: no input, no movement, no noise.</summary>
        public bool Frozen { get; set; }

        public PlayerInputFrame CurrentFrame { get; private set; }

        /// <summary>The status-readout button was held in the last input frame.</summary>
        public bool StatusHeld => CurrentFrame.ViewStatus;

        /// <summary>How tall the body is right now; it follows the posture over time and never rises into a roof.</summary>
        public PostureState PostureState => posture ?? (posture = new PostureState(Body));

        public Posture Posture => PostureState.Target;
        public float CurrentHeight => PostureState.Height;

        /// <summary>The point others aim at to see this player: it drops with the body.</summary>
        public Vector3 SightPoint =>
            PhysicalPosition + Vector3.up * (Body.SightTargetHeight * Body.Scale(CurrentHeight)) + (lean != null ? lean.HeadOffset : Vector3.zero);

        /// <summary>The point used to check whether a wall stands between someone and this player's body.</summary>
        public Vector3 ChestPoint => PhysicalPosition + Vector3.up * (Body.ChestHeight * Body.Scale(CurrentHeight));

        public bool IsSprinting { get; private set; }
        public Gait CurrentGait { get; private set; }
        public bool IsLandingNoisy => Time.time - lastLandingTime <= LandingNoiseSeconds;

        /// <summary>Dropped out of a sprint into a slide: low, fast, no steering, slowing down.</summary>
        public bool IsSliding { get; private set; }

        /// <summary>The start of a slide is loud, like a landing.</summary>
        public bool IsSlideNoisy => Time.time - lastSlideTime <= Slide.NoiseSeconds;
        /// <summary>Moved at an audible gait (run or sprint) within the last 0.8 s. Walking is silent.</summary>
        public bool WasMovingRecently => Time.time - lastMoveTime <= 0.8f;

        public readonly struct WetFootprint
        {
            public readonly Vector3 Position;
            public readonly float ExpiresAt;

            public WetFootprint(Vector3 position, float expiresAt)
            {
                Position = position;
                ExpiresAt = expiresAt;
            }
        }

        public const float WetTrailDurationSeconds = 4.0f;
        private readonly System.Collections.Generic.List<WetFootprint> wetFootprints = new System.Collections.Generic.List<WetFootprint>();
        private float wetUntilTime = -10f;
        private float nextWetFootprintAt = -10f;

        /// <summary>4-second wet footprint trail recorded after stepping out of water (reserved for future Stalker tracking).</summary>
        public System.Collections.Generic.IReadOnlyList<WetFootprint> WetFootprints => wetFootprints;

        public SurfaceKind CurrentSurface { get; private set; } = SurfaceKind.Concrete;
        public SurfaceProfile CurrentSurfaceProfile => SurfaceCatalog.For(CurrentSurface);

        public float NoiseLevel => IsStruggleNoisy ? 1f : MovementNoiseLevel;

        /// <summary>How loud the body's own movement is, leaving out a forced noise (a graze, a struggle).</summary>
        public float MovementNoiseLevel
        {
            get
            {
                if (IsSprinting || IsLandingNoisy || IsSlideNoisy)
                {
                    return 1f;
                }

                if (Ladder.IsOnLadder)
                {
                    return Ladder.CurrentNoiseLevel;
                }

                if (VentCrawl.IsCrawling)
                {
                    return VentCrawl.CurrentNoiseLevel;
                }

                // Off the ground after a jump, or falling faster than a step down: a drop no deeper than a step is quiet.
                if (Rigid != null && !Rigid.isKinematic && !IsGrounded && (jumpedIntoAir || fallSpeed > StepDownSpeed))
                {
                    return 0.65f;
                }

                return CurrentSurfaceProfile.NoiseFor(CurrentGait, IsMoving);
            }
        }

        public bool IsMoving { get; private set; }

        /// <summary>Back-to-the-wall mode (the user's picks, 2026-12-05): a key toggles it next to a wall; it moves only along the wall and changes no rule.</summary>
        public PlayerWallHug WallHug { get; } = new PlayerWallHug();

        /// <summary>A forced noise (a grab struggle, a graze) is sounding: other onis hear it as a loud moment nearby.</summary>
        public bool IsStruggleNoisy => Time.time < noiseUntil;

        /// <summary>Knocked off stride (a graze): slower for a moment.</summary>
        public bool IsStaggered => Time.time < staggerUntil;

        /// <summary>Cuts the speed now and caps the top speed at <paramref name="speedFactor"/> for <paramref name="seconds"/>.</summary>
        public void Stagger(float seconds, float speedFactor)
        {
            staggerUntil = Time.time + seconds;
            staggerFactor = Mathf.Clamp01(speedFactor);
            planar = new Planar(planar.X * staggerFactor, planar.Z * staggerFactor);
        }

        /// <summary>A fright lasts this long (seconds) at full strength.</summary>
        public const float ScareSeconds = 0.6f;

        /// <summary>The speed cap while most frightened (share of normal).</summary>
        public const float ScareSpeedFactor = 0.6f;

        /// <summary>
        /// The oni's scream or growl startles this player: the view jolts and the legs hesitate for a moment.
        /// <paramref name="strength"/> 0..1 (1 = right beside it). A stronger stagger already running is kept.
        /// </summary>
        public void Scare(float strength)
        {
            strength = Mathf.Clamp01(strength);
            if (strength <= 0f)
            {
                return;
            }

            ScaredAt = Time.time;
            ScareStrength = strength;
            float factor = Mathf.Lerp(1f, ScareSpeedFactor, strength);
            if (!IsStaggered || staggerFactor > factor)
            {
                staggerUntil = Mathf.Max(staggerUntil, Time.time + ScareSeconds * strength);
                staggerFactor = factor;
            }

            Jolt(strength, 0.6f);
        }

        /// <summary>A physical jolt of the view (a fright, a grab, a throw, a fall): shake plus a burst of screen static.</summary>
        public void Jolt(float strength, float seconds) => Jolt(strength, seconds, PlayerCameraBob.ShakeDegrees);

        /// <summary>A jolt with its own peak shake angle (degrees): a throw or a fall shakes harder than a fright.</summary>
        public void Jolt(float strength, float seconds, float degrees)
        {
            GetComponent<PlayerCameraBob>()?.Shake(strength, seconds, degrees);
            PlayerRig rig = GetComponent<PlayerRig>();
            if (rig != null && rig.PostProcess != null && !PlayerCameraBob.ReduceMotion)
            {
                rig.PostProcess.TriggerGlitchBurst(Mathf.Lerp(0.35f, 1f, Mathf.Clamp01(strength)), 0.12f + 0.2f * Mathf.Clamp01(strength));
            }
        }

        public float ScaredAt { get; private set; } = -999f;
        public float ScareStrength { get; private set; }

        /// <summary>Makes <see cref="NoiseLevel"/> read as the loudest for a while (a graze, a struggle).</summary>
        public void EmitNoise(float seconds)
        {
            noiseUntil = Mathf.Max(noiseUntil, Time.time + seconds);
        }

        /// <summary>Where the body really is this physics step; the transform is the interpolated look, up to one step behind.</summary>
        public Vector3 PhysicalPosition => Rigid != null ? Rigid.position : transform.position;

        /// <summary>The body's real velocity, as the physics engine has it.</summary>
        public Vector3 Velocity => Rigid != null ? Rigid.linearVelocity : Vector3.zero;

        /// <summary>The horizontal speed the body is carrying (y is 0); the legs, the floor and every contact change it.</summary>
        public Vector3 PlanarVelocity => new Vector3(planar.X, 0f, planar.Z);

        /// <summary>The rigidbody (D-061): the body's mass, upright, moved by the legs' force and PhysX contacts.</summary>
        public Rigidbody Rigid { get; private set; }

        /// <summary>The solid capsule, sized to the body and the current posture; its bottom is at the feet.</summary>
        public CapsuleCollider Capsule { get; private set; }

        /// <summary>The arms: out in front at shoulder height while the player pushes toward a prop.</summary>
        public PushHands Hands { get; private set; }

        /// <summary>When a door last took this body's push (its rules' pusher); the body shows the push pose meanwhile. A look, no rule reads it.</summary>
        public float LastDoorPushTime { get; set; } = -10f;

        /// <summary>The hands are on something: the arms box is out against a prop, or a door is taking this body's push.</summary>
        public bool IsPushingWithHands => (Hands != null && Hands.IsOut) || Time.time - LastDoorPushTime < 0.15f;

        /// <summary>Every collider that is this body: what a turnstile, a carried prop or a door frame lets pass together.</summary>
        public System.Collections.Generic.IEnumerable<Collider> BodyColliders
        {
            get
            {
                yield return Capsule;
                if (Hands != null)
                {
                    yield return Hands.Collider;
                }
            }
        }

        /// <summary>Feet on something: a sphere (0.9 of the radius) cast <see cref="RigidCharacter.GroundProbe"/> down from the feet finds it.</summary>
        public bool IsGrounded => Rigid != null && RigidCharacter.IsGrounded(transform, Rigid.position, Body.Radius);

        /// <summary>True when off the ground from a jump or vertical motion.</summary>
        public bool IsAirborne => !IsGrounded && (jumpedIntoAir || (Rigid != null && Mathf.Abs(Rigid.linearVelocity.y) > 0.2f));

        /// <summary>Time.time of the most recent jump takeoff.</summary>
        public float LastJumpTime { get; private set; } = -999f;

        /// <summary>
        /// The horizontal velocity against the floor under the feet, read from and written to the rigidbody (a direct write is an
        /// impulse the rules ask for: a stagger, a door). On a moving room the floor's velocity is taken off, so a body standing
        /// still on it is still: speeds, gaits, noise and the legs all work in the floor's frame.
        /// </summary>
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

        private RoomPlatform groundPlatform;
        private RoomPlatform floorPlatform;

        /// <summary>The room platform this body stood on last (kept while it is in the air; null on a still floor).</summary>
        public RoomPlatform FloorPlatform => floorPlatform;

        /// <summary>The acceleration of the room the body stands on (zero on a still floor): what its balance answers to.</summary>
        public Vector3 GroundAcceleration
        {
            get
            {
                if (groundPlatform == null)
                {
                    return Vector3.zero;
                }

                // The floor at the feet, not at the middle of the room: a room turning about its middle speeds up and slows down
                // by more the further out one stands.
                Vector3 a = groundPlatform.PointAcceleration(Rigid != null ? Rigid.position : transform.position);
                return new Vector3(a.x, 0f, a.z);
            }
        }

        /// <summary>How fast the floor under the feet is turning (degrees per second, Unity's yaw sign); the body turns with it.</summary>
        public float GroundYawRate => groundPlatform != null ? groundPlatform.YawRate : 0f;

        Vector3 IDoorBody.Position => this != null ? PhysicalPosition : Vector3.zero;
        Vector3 IDoorBody.Velocity => this != null ? PlanarVelocity : Vector3.zero;
        Vector3 IDoorBody.Pressing => this != null ? pressing : Vector3.zero;
        float IDoorBody.PushLoudness => this != null && Body != null ? DoorImpact.Loudness(Body.Mass * planar.Length) : 0f;
        float IDoorBody.Radius => this != null && Body != null ? Body.Radius : 0.3f;

        Vector3 IPhysicalBody.Position => this != null ? PhysicalPosition : Vector3.zero;
        float IPhysicalBody.Radius => this != null && Body != null ? Body.Radius : 0.3f;
        Vector3 IPhysicalBody.ShoulderPoint => this != null && Body != null
            ? transform.position + Vector3.up * (Body.ShoulderHeight * Body.Scale(CurrentHeight))
            : Vector3.zero;
        IPhysicalProperties IPhysicalBody.Physical => Body;

        /// <summary>An active player who is not held or knocked down; out, escaped and held bodies are not targets.</summary>
        public bool TakesContacts
        {
            get
            {
                PlayerRig owner = Rig;
                return this != null && !Frozen && owner != null && owner.IsInPlay && (Grab == null || !Grab.IsBusy);
            }
        }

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

        public PlayerRig Rig => rig != null ? rig : (rig = GetComponent<PlayerRig>());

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

        private PlayerStamina stamina;
        private PlayerPeek peek;
        private PlayerLean lean;
        private GrayboxAudio audio;
        private float pitch;
        private float lastLandingTime = -10f;
        private bool wasPeekHeld;

        /// <summary>Fastest downward speed (m/s) since the feet left the ground.</summary>
        private float fallSpeed;

        /// <summary>In the air because of a jump (until the feet are down again).</summary>
        private bool jumpedIntoAir;

        /// <summary>The speed a body hits the floor at after dropping one step, sqrt(2 g MaxStep).</summary>
        private static float StepDownSpeed => Mathf.Sqrt(2f * Mathf.Abs(Physics.gravity.y) * RigidCharacter.MaxStep);
        private float lastMoveTime = -10f;
        private bool wasGrounded = true;
        private ICharacterView[] views;
        private PlayerRig rig;
        private PlayerHealth health;
        private float lastYaw;
        private Vector3 pressing;
        private PostureState posture;
        private float lastSlideTime = -10f;
        private float staggerUntil;
        private float staggerFactor = 1f;
        private float noiseUntil;
        private float slideElapsed;
        private readonly RaycastHit[] roofHits = new RaycastHit[8];

        private void Awake()
        {
            if (InputSource == null)
            {
                InputSource = new KeyboardMouseInput();
            }

            Rigid = RigidCharacter.AddBody(gameObject, Body);
            Capsule = RigidCharacter.AddCapsule(gameObject, Body);
            RigidCharacter.SizeCapsule(Capsule, Body.Height, 0f);
            Hands = PushHands.Attach(gameObject, Body, () => pressing);
            stamina = GetComponent<PlayerStamina>();
            peek = GetComponent<PlayerPeek>();
            lean = GetComponent<PlayerLean>();
            audio = GetComponent<GrayboxAudio>();
            if (Cam == null)
            {
                Cam = GetComponentInChildren<Camera>();
            }
        }

        private void Start()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            wasGrounded = true;
        }

        /// <summary>
        /// The facing is written to the transform (the look, a turn toward a target). An interpolated rigidbody puts its own
        /// rotation back on the transform in a frame without a physics step, which would undo that, so the rigidbody takes the
        /// transform's facing at the end of every frame.
        /// </summary>
        private float pendingGroundYaw;
        private bool pendingTraversalJump;

        private void LateUpdate()
        {
            // Standing on a room that turns, the feet carry the body round: the facing turns with the floor (the view with it).
            if (pendingGroundYaw != 0f)
            {
                transform.Rotate(Vector3.up, pendingGroundYaw, Space.World);
                pendingGroundYaw = 0f;
            }

            RigidCharacter.TakeFacing(Rigid, transform);
        }

        /// <summary>What the legs do in the next physics step (set in Update, applied in FixedUpdate).</summary>
        private enum LegMode { Free, Slide, Limp }

        private LegMode legMode = LegMode.Free;
        private Planar legWanted;
        private float legEffort = 1f;

        private void Update()
        {
            // Over the edge of a room into the gap: gone for good.
            if (Rigid != null && Rigid.position.y < AbyssRules.FallY && Rig != null && Rig.IsActive && GrayboxGame.Instance != null && GrayboxGame.Instance.HasAbyss)
            {
                GrayboxGame.Instance.PlayerFell(Rig);
            }

            if (Frozen)
            {
                IsMoving = false;
                IsSprinting = false;
                CurrentGait = Gait.Idle;
                StopSlide();
                // Nobody is running: the legs brake to a stop.
                legMode = LegMode.Free;
                legWanted = default;
                legEffort = 1f;
                pressing = Vector3.zero;
                SendPose(0f);
                return;
            }

            if (GrayboxGame.Instance != null && !GrayboxGame.Instance.IsSimulationRunning)
            {
                // Paused or previewing: physics is not stepped, so keep legWanted intact for the first FixedUpdate after resuming.
                IsMoving = false;
                IsSprinting = false;
                CurrentGait = Gait.Idle;
                pressing = Vector3.zero;
                SendPose(0f);
                return;
            }

            if (Cursor.lockState != CursorLockMode.Locked && Input.GetMouseButtonDown(0))
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }

            PlayerInputFrame frame = InputSource.Read();
            CurrentFrame = frame;
            UpdateCurrentSurface();
            UpdateWallHug(frame);
            HandleLook(frame);
            Grip?.Tick(frame);
            // Held by an oni, or picking a prop up off the floor (the body squats and stands with it): the legs do not walk.
            if ((Grab != null && Grab.IsBusy) || (Grip != null && Grip.IsLifting) || Climb.IsClimbing || Ladder.IsOnLadder || VentCrawl.IsCrawling)
            {
                HoldStill();
                bool peekPressed = frame.Peek && !wasPeekHeld;
                wasPeekHeld = frame.Peek;
                if (frame.Jump && (Ladder.IsOnLadder || VentCrawl.IsCrawling))
                {
                    pendingTraversalJump = true;
                }
                if (peekPressed && VentCrawl.IsCrawling && VentCrawl.CurrentVent != null)
                {
                    VentCrawl.TryInteractGrate();
                }
            }
            else
            {
                pendingTraversalJump = false;
                HandleMove(frame);
            }

            VentCrawl.TickVisualTransition(Time.deltaTime);

            SendPose(GaitTopSpeed(CurrentGait));

            PlayerRig rig = GetComponent<PlayerRig>();
            if (rig != null && rig.Inventory != null)
            {
                if (frame.SelectSlot >= 1 && frame.SelectSlot <= PlayerInventory.SlotCount)
                {
                    rig.Inventory.SelectSlot(frame.SelectSlot - 1);
                }
                else if (frame.CycleSlot != 0)
                {
                    if (frame.CycleSlot > 0) rig.Inventory.NextSlot();
                    else rig.Inventory.PrevSlot();
                }
            }

            rig?.TickUseItem(frame.UseItem || ((rig == null || !rig.IsAiCompanion) && Input.GetKeyDown(KeyCode.F)), frame.UseItemHeld);
        }

        /// <summary>
        /// The legs push the body (D-061): the force that takes the velocity toward what the player wants, limited by the
        /// drive, the brake and what the soles grip (<see cref="BodyMotion.LegForce"/>). Everything else — gravity, walls,
        /// props, other characters — is the physics engine's.
        /// </summary>
        /// <summary>Going down with no floor anywhere under the feet: the abyss, as opposed to a jump or a drop off a crate. Looks read it, no rule does.</summary>
        public bool IsPlunging { get; private set; }

        /// <summary>How far under the feet a floor still means this is only a drop (m), and how fast it must be going down.</summary>
        private const float PlungeProbe = 3f;

        private const float PlungeSpeed = 1f;

        private bool NothingUnderTheFeet()
        {
            if (Rigid.linearVelocity.y > -PlungeSpeed || IsGrounded)
            {
                return false;
            }

            Vector3 from = Rigid.position + Vector3.up * Body.Radius;
            foreach (RaycastHit hit in Physics.SphereCastAll(from, Body.Radius, Vector3.down, PlungeProbe, GrayboxLayers.Queries, QueryTriggerInteraction.Ignore))
            {
                if (!hit.collider.transform.IsChildOf(transform))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool Finite(Vector3 v) => !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) || float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z));

        /// <summary>
        /// A body whose position or speed is no number any more (the user's playtest, 2026-11-09: after a fall into the abyss the screen
        /// stayed black and the rooms never drew again, and Unity complained every frame of a camera out of its frustum; not reproduced in
        /// tests). It writes one line with the state for the log (PLAYERNAN) and puts the body back where the player starts, standing, so a
        /// broken number cannot leave the game black for good. The cause is still to be found from that line.
        /// </summary>
        private void RecoverFromBrokenBody()
        {
            PlayerRig rig = GetComponentInParent<PlayerRig>();
            GrayboxGame game = GrayboxGame.Instance;
            Debug.LogWarning($"PLAYERNAN pos {Rigid.position} vel {Rigid.linearVelocity} plunging {IsPlunging} lying {(Grab != null && Grab.IsLying)} sliding {IsSliding} "
                + $"grab {(rig != null && rig.Grab != null ? rig.Grab.IsBusy.ToString() : "-")} climb {(Climb != null && Climb.IsClimbing)} "
                + $"phase {(game != null ? game.Flow.Phase.ToString() : "-")} roundOver {(game != null && game.RoundOver)} reconfig {(game != null && game.Reconfig != null ? game.Reconfig.Phase.ToString() : "none")} "
                + $"cam {(Cam != null ? Cam.transform.position.ToString() : "-")}");
            Vector3 home = rig != null ? rig.Spawn : Vector3.up * 0.1f;
            Teleport(Finite(home) ? home : Vector3.up * 0.1f);
        }

        private void FixedUpdate()
        {
            if (Rigid == null || Rigid.isKinematic)
            {
                IsPlunging = false;
                groundVelocity = Vector3.zero;
                groundPlatform = null;
                return;
            }

            if (!Finite(Rigid.position) || !Finite(Rigid.linearVelocity))
            {
                RecoverFromBrokenBody();
                return;
            }

            IsPlunging = NothingUnderTheFeet();

            groundVelocity = RigidCharacter.GroundVelocity(Rigid, Capsule, out groundPlatform, out bool onFloor);
            if (groundPlatform != null || onFloor)
            {
                floorPlatform = groundPlatform;
            }

            KeepBalance();

            float dt = Time.fixedDeltaTime;
            UpdateCurrentSurface();
            SurfaceProfile surface = CurrentSurfaceProfile;
            if (groundPlatform != null && (GrayboxGame.Instance == null || GrayboxGame.Instance.IsSimulationRunning))
            {
                pendingGroundYaw += groundPlatform.YawRate * dt;
            }

            if (Climb.IsClimbing)
            {
                Climb.Step(dt);
                return;
            }

            if (Ladder.IsOnLadder)
            {
                PlayerInputFrame traversalFrame = InputSource != null ? InputSource.Read() : CurrentFrame;
                if (pendingTraversalJump)
                {
                    traversalFrame.Jump = true;
                    pendingTraversalJump = false;
                }
                Ladder.Step(traversalFrame, dt);
                return;
            }

            if (VentCrawl.IsCrawling)
            {
                PlayerInputFrame traversalFrame = InputSource != null ? InputSource.Read() : CurrentFrame;
                if (pendingTraversalJump)
                {
                    traversalFrame.Jump = true;
                    pendingTraversalJump = false;
                }
                VentCrawl.Step(traversalFrame, dt);
                return;
            }

            if (onFloor)
            {
                lastFloorY = Rigid.position.y;
            }
            else if (legMode == LegMode.Free && !IsSliding && (Grip == null || Grip.Mode == GripMode.None) && (Grab == null || !Grab.IsBusy)
                     && Climb.TryBegin(pressing, lastFloorY))
            {
                return;
            }

            Vector3 push = Vector3.zero;
            if (legMode == LegMode.Slide)
            {
                // A slide has no drive and no steering: it only loses speed, at the slide's friction (SlideRules).
                Planar now = planar;
                Planar next = SlideRules.Step(now, dt, Slide, surface.SlideFrictionFactor);
                push = new Vector3((next.X - now.X) * Body.Mass / dt, 0f, (next.Z - now.Z) * Body.Mass / dt);
            }
            else if (legMode == LegMode.Free)
            {
                Planar force = BodyMotion.LegForce(planar, legWanted, Body, legEffort, dt, surface.TractionFactor);
                push = new Vector3(force.X, 0f, force.Z);
            }

            else if (legMode == LegMode.Limp && Grab != null && Grab.IsKnockedDown && IsGrounded)
            {
                // Lying on the floor (thrown or knocked down): no legs, only the floor's friction on the body (FlingRules).
                Vector3 v = PlanarVelocity;
                float speed = v.magnitude;
                float friction = FlingRules.LyingFrictionForce(Body, speed, -Physics.gravity.y, dt);
                if (speed > 1e-4f)
                {
                    push = -v / speed * friction;
                }
            }

            if (legMode == LegMode.Free)
            {
                RigidCharacter.StepUp(Rigid, Capsule, transform, legWanted, push, dt);
            }

            Rigid.AddForce(push, ForceMode.Force);
        }

        /// <summary>
        /// A body standing on a floor that speeds up or slows down has its centre of mass left behind (inertia): once the floor's
        /// acceleration passes <see cref="BalanceRules.TopplingAccel"/> a standing player is thrown off stride, as a graze does.
        /// Crouched, sliding or lying bodies are lower and are not tested.
        /// </summary>
        private void KeepBalance()
        {
            if (groundPlatform == null || IsStaggered || Posture != Posture.Stand || IsSliding || legMode == LegMode.Limp)
            {
                return;
            }

            if (GroundAcceleration.magnitude > BalanceRules.TopplingAccel(Body, -Physics.gravity.y))
            {
                Stagger(BalanceStaggerSeconds, BalanceStaggerFactor);
            }
        }

        /// <summary>A step thrown off balance by the floor lasts as long as a graze's, at the same share of the speed.</summary>
        private const float BalanceStaggerSeconds = 0.4f;

        private const float BalanceStaggerFactor = 0.5f;

        private float pushForce;

        /// <summary>Newtons the legs are pushing with this frame (the drive at the body's effort).</summary>
        float IPushSource.PushForce => pushForce;

        float IPushSource.HoldForce => Body.Strength.HoldForce;

        private PropGrip grip;

        private PropGrip Grip => grip != null ? grip : (grip = GetComponent<PropGrip>());

        private PlayerClimb climb;

        /// <summary>Pulling up onto a block the jump does not clear.</summary>
        public PlayerClimb Climb => climb != null ? climb : (climb = GetComponent<PlayerClimb>() ?? gameObject.AddComponent<PlayerClimb>());

        /// <summary>Height of the floor the feet last stood on: how high an edge is, for the hands.</summary>
        private float lastFloorY;

        private PlayerGrab grab;
        private PlayerLadder ladder;
        private PlayerVentCrawl ventCrawl;

        private PlayerGrab Grab => grab != null ? grab : (grab = GetComponent<PlayerGrab>());
        public PlayerLadder Ladder => ladder != null ? ladder : (ladder = GetComponent<PlayerLadder>() ?? gameObject.AddComponent<PlayerLadder>());
        public PlayerVentCrawl VentCrawl => ventCrawl != null ? ventCrawl : (ventCrawl = GetComponent<PlayerVentCrawl>() ?? gameObject.AddComponent<PlayerVentCrawl>());

        /// <summary>
        /// Held by an oni or lying knocked down: no steering of its own (<see cref="PlayerGrab"/> holds the body), but the
        /// height still follows the posture. While the struggle lasts the legs push away with what the player steers.
        /// </summary>
        private void HoldStill()
        {
            peek?.Tick(false);
            Rig?.Kick.Tick(false);
            Rig?.Gel.Cancel();
            IsMoving = false;
            IsSprinting = false;
            CurrentGait = Gait.Idle;
            StopSlide();
            legMode = LegMode.Free;
            legWanted = default;
            legEffort = 1f;
            pressing = Vector3.zero;
            if (Grab != null && (Grab.IsKnockedDown || Grab.IsPullingDown))
            {
                // Down on the floor, or hauled off a block by the legs: the legs do nothing; the body slides to a stop on the floor's friction (FixedUpdate).
                legMode = LegMode.Limp;
            }
            else if (Grip != null && Grip.StepIn(out Vector3 place, out float secondsLeft))
            {
                // Squatting to pick a prop up: the legs take the body the step to stand over it, arriving as the hands get there.
                Vector3 to = place - PhysicalPosition;
                to.y = 0f;
                float speed = Mathf.Min(GaitTopSpeed(Gait.Walk), to.magnitude / Mathf.Max(secondsLeft, Time.deltaTime));
                Vector3 wanted = to.sqrMagnitude > 1e-6f ? to.normalized * speed : Vector3.zero;
                legWanted = new Planar(wanted.x, wanted.z);
            }
            else if (Grab != null && Grab.IsHolding)
            {
                // The struggle: the legs push away with what the player steers (at a run, or a sprint), on the body's effort
                // when it was grabbed. Without a push the legs hang loose: the grip alone holds the body.
                PlayerInputFrame frame = CurrentFrame;
                Vector3 push = transform.right * frame.MoveX + transform.forward * frame.MoveY;
                if (push.sqrMagnitude > 1f)
                {
                    push.Normalize();
                }

                if (push.sqrMagnitude > 0.0001f)
                {
                    Vector3 wanted = push * (frame.Sprint ? SprintSpeed : RunSpeed);
                    legWanted = new Planar(wanted.x, wanted.z);
                    legEffort = Grab.EffortAtGrab;
                    pressing = wanted;
                }
                else
                {
                    legMode = LegMode.Limp;
                }
            }

            UpdatePosture();
            wasGrounded = IsGrounded;
        }

        /// <summary>Finds the views under this player again, e.g. after one was added or removed.</summary>
        public void RefreshViews()
        {
            views = GetComponentsInChildren<ICharacterView>(true);
        }

        private float GaitTopSpeed(Gait gait)
        {
            switch (gait)
            {
                case Gait.Walk: return WalkSpeed;
                case Gait.Run: return RunSpeed;
                case Gait.Sprint: return SprintSpeed;
                case Gait.Crouch: return CrouchSpeed;
                default: return 0f;
            }
        }

        private void SendPose(float topSpeed)
        {
            if (rig == null)
            {
                rig = GetComponent<PlayerRig>();
            }

            if (health == null)
            {
                health = GetComponent<PlayerHealth>();
            }

            if (views == null)
            {
                RefreshViews();
            }

            float yaw = transform.eulerAngles.y;
            float dt = Time.deltaTime;
            Vector3 flat = new Vector3(Velocity.x, 0f, Velocity.z);
            Pose = new CharacterPose
            {
                Mode = CharacterPoses.ForPlayer(CurrentGait, rig != null ? rig.Status : PlayerStatus.Alive),
                Speed01 = CharacterPoses.Speed01(flat.magnitude, topSpeed),
                TurnRate = dt > 0f ? Mathf.DeltaAngle(lastYaw, yaw) / dt : 0f,
                HurtPulse = health != null && Time.time - health.LastDamageTime < HurtPulseSeconds,
                Posture = Posture,
                Height = CurrentHeight
            };
            lastYaw = yaw;

            CharacterPose pose = Pose;
            for (int i = 0; i < views.Length; i++)
            {
                views[i].Apply(in pose, dt);
            }
        }

        /// <summary>Starts or ends the back-to-the-wall mode: the key toggles it, and a busy body, a lost wall or leaving the ground ends it.</summary>
        private void UpdateWallHug(PlayerInputFrame frame)
        {
            bool busy = (Grab != null && Grab.IsBusy) || (Grip != null && Grip.IsLifting) || Climb.IsClimbing || IsSliding || !IsGrounded;
            float scale = Body.Scale(CurrentHeight);
            if (WallHug.Active)
            {
                if (WallHugRules.ShouldLeave(frame.WallHug, busy) || !WallHug.WallStillThere(transform, Body.Radius, scale))
                {
                    // The body takes the view's turn as its own, so the view does not jump.
                    transform.Rotate(Vector3.up * WallHug.Leave());
                }
            }
            else if (frame.WallHug && !busy && Posture == Posture.Stand)
            {
                WallHug.TryEnter(transform, Body.Radius, scale);
            }
        }

        private void HandleLook(PlayerInputFrame frame)
        {
            bool isAi = Rig != null && Rig.IsAiCompanion;
            if ((!isAi && Cursor.lockState != CursorLockMode.Locked) || Cam == null)
            {
                return;
            }

            // Placing a gel the hands are authored for a wall square ahead: the body does not turn with the mouse (the pitch is free).
            float mouseX = Rig != null && Rig.Gel.IsPlacing ? 0f : frame.LookX * MouseSensitivity;
            float mouseY = frame.LookY * MouseSensitivity;

            if (Ladder.IsOnLadder)
            {
                // Constrained look-around while climbing (±115° yaw from ladder normal, -55°..+75° pitch)
                Ladder.ApplyLookYaw(mouseX);
                pitch = LadderRules.ClampLookPitch(pitch - mouseY);
                Cam.transform.localEulerAngles = new Vector3(pitch, Ladder.LookYawOffset, 0f);
                return;
            }

            // Hugging a wall the body stays square to it and the view turns on its own, within range of straight out of the wall.
            if (WallHug.Active)
            {
                WallHug.TurnBody(transform, Time.deltaTime);
                WallHug.Look(mouseX);
            }
            else
            {
                transform.Rotate(Vector3.up * mouseX);
            }

            pitch = Mathf.Clamp(pitch - mouseY, -80f, 80f);
            Cam.transform.localEulerAngles = new Vector3(pitch, WallHug.Active ? WallHug.LookOffset : 0f, lean != null ? -lean.Amount * lean.RollDegrees : 0f);
        }

        private void HandleMove(PlayerInputFrame frame)
        {
            // Holding a door ajar is slow and quiet work: no running or sprinting while peeking. A door in reach takes E
            // as the peek, so it does not lean too.
            bool peeking = peek != null && peek.Tick(frame.Peek);
            // The same key kicks a cracked wall down when no door has it (D-082); the body stands still while the leg swings.
            WallKick kick = Rig != null ? Rig.Kick : null;
            // Placing a breach gel (the use button started it): squared to the wall and squatting, the legs still but for stepping to the spot.
            GelPlacer gel = Rig != null ? Rig.Gel : null;
            bool gelling = gel != null && gel.Tick();
            if (gelling)
            {
                frame.Jump = false;
                frame.Crouch = false;
                frame.Sprint = false;
                frame.LeanLeft = false;
                frame.LeanRight = false;
            }

            bool hugging = WallHug.Active;
            if (hugging)
            {
                // Back to the wall: no jump, crouch, sprint or lean; only the strafe moves the body, slowly and quietly.
                frame.Jump = false;
                frame.Crouch = false;
                frame.Sprint = false;
                frame.LeanLeft = false;
                frame.LeanRight = false;
                frame.Walk = true;
            }

            bool kicking = kick != null && !gelling && kick.Tick(frame.Peek && !peeking);
            bool peekPressed = frame.Peek && !wasPeekHeld;
            wasPeekHeld = frame.Peek;
            if (peekPressed && !peeking && !kicking && !gelling)
            {
                if (!WallBreakerSwitch.TryInteractNearest(Rig, 1.8f, 70f))
                {
                    if (VentCrawl.IsCrawling && VentCrawl.CurrentVent != null)
                    {
                        VentCrawl.TryInteractGrate();
                    }
                    else if (!Ladder.TryMountNearest())
                    {
                        VentDuctVolume nearVent = VentDuctVolume.FindNearestTo(PhysicalPosition, 1.65f);
                        if (nearVent != null)
                        {
                            VentCrawl.TryEnter(nearVent);
                        }
                    }
                }
            }
            bool leaning = false;
            if (lean != null)
            {
                Vector3 head = transform.position + Vector3.up * (Body.CameraHeight * Body.Scale(CurrentHeight));
                lean.Tick(frame.LeanLeft, frame.LeanRight && !peeking && !kicking, head, Time.deltaTime);
                leaning = lean.IsLeaning;
            }

            // Leaning out is standing still and looking: the feet stay put (inertia still brakes the body).
            float x = leaning || kicking || gelling ? 0f : frame.MoveX;
            float z = leaning || kicking || gelling ? 0f : frame.MoveY;
            if (gelling)
            {
                z = gel.StepPress;
            }
            else if (kicking && kick.StepPress != 0f)
            {
                // Too near the wall to swing a leg: back off to the spot the sole just reaches it from.
                z = kick.StepPress;
            }
            else if (peek != null && peek.CapsForward && z >= 0f)
            {
                z = peek.StepPress;
            }
            else if (peek != null && peek.StepPress < 0f && frame.MoveX == 0f && frame.MoveY == 0f)
            {
                z = peek.StepPress;
            }

            if (hugging)
            {
                x = frame.MoveX;
                z = 0f;
            }

            Vector3 input = new Vector3(x, 0f, z);
            if (input.sqrMagnitude > 1f)
            {
                input.Normalize();
            }

            IsMoving = input.sqrMagnitude > 0.01f;

            Stamina pool = stamina.EnsurePool();
            if (frame.Crouch && !IsSliding)
            {
                // Only feet on the ground can drop into a slide; a mid-air slide would also skip the landing.
                if (Posture == Posture.Stand && IsGrounded && SlideRules.CanStart(planar.Length, CurrentGait, Slide) && pool.TrySpendSlide())
                {
                    StartSlide();
                }
                else
                {
                    PostureState.Set(Posture == Posture.Stand ? Posture.Crouch : Posture.Stand);
                }
            }

            UpdatePosture();
            bool grounded = IsGrounded;
            if (IsSliding)
            {
                SlideMove(pool, grounded);
                return;
            }

            bool crouched = Posture != Posture.Stand || PostureState.IsLow;
            CurrentGait = GaitRules.Resolve(IsMoving, frame.Walk || peeking || kicking || gelling, z > 0.1f && frame.Sprint, pool.CanSprint, crouched);
            IsSprinting = CurrentGait == Gait.Sprint;
            if (CurrentGait == Gait.Run || CurrentGait == Gait.Sprint)
            {
                lastMoveTime = Time.time;
            }

            pool.Tick(Time.deltaTime, CurrentGait, stamina.Modifiers);

            float takeoff = Mathf.Sqrt(2f * Mathf.Abs(Physics.gravity.y) * JumpHeight);
            if (frame.Jump && grounded && Rigid.linearVelocity.y < takeoff * 0.5f && pool.TrySpendJump())
            {
                // The legs push the body up to the speed that takes it JumpHeight up against gravity, sqrt(2 g h). It is a
                // speed to reach, not an impulse to add: frames between two physics steps still see the body on the ground,
                // and a second press there must not stack a second push (or spend a second jump). Written straight to the
                // rigidbody, so the next frame already reads the body as leaving.
                Vector3 v = Rigid.linearVelocity;
                Rigid.linearVelocity = new Vector3(v.x, takeoff, v.z);
                jumpedIntoAir = true;
                LastJumpTime = Time.time;
                if (audio != null)
                {
                    audio.PlayJump();
                }
            }

            float baseSpeed = GaitTopSpeed(CurrentGait == Gait.Idle ? Gait.Run : CurrentGait);
            bool winded = CurrentGait == Gait.Run || CurrentGait == Gait.Sprint;
            float effort = winded ? pool.Effort : 1f;
            float speed = Effort.TopSpeed(WalkSpeed, baseSpeed, effort) * stamina.Modifiers.Multiplier(StatId.MoveSpeed) * CurrentSurfaceProfile.SpeedCapFactor;
            if (IsStaggered)
            {
                speed *= staggerFactor;
            }

            Vector3 wanted = (transform.right * input.x + transform.forward * input.z) * speed;
            if (hugging)
            {
                wanted = WallHug.Wanted(frame.MoveX);
            }

            if (gelling && gel.IsSquatting)
            {
                // The capsule goes where the clip's hips go (GelPlacer.PathVelocity): the planted foot stays and nothing glides back when the clip ends.
                wanted = gel.PathVelocity;
            }

            pressing = wanted;
            pushForce = Effort.DriveForce(Body.DriveForce, effort);
            legMode = LegMode.Free;
            legWanted = new Planar(wanted.x, wanted.z);
            legEffort = effort;

            if (!grounded)
            {
                fallSpeed = Mathf.Max(fallSpeed, -Rigid.linearVelocity.y);
            }

            bool justLanded = !wasGrounded && grounded && Rigid.linearVelocity.y <= 0f;
            float landedAt = fallSpeed;
            if (grounded && Rigid.linearVelocity.y <= 0f)
            {
                fallSpeed = 0f;
                jumpedIntoAir = false;
            }

            // Hard landing after emergency ladder drop (> 2.6m) triggers stagger + loud noise wave
            if (Ladder.ConsumeHardLanding(PhysicalPosition.y, grounded, out float dropHeight))
            {
                lastLandingTime = Time.time;
                Stagger(LadderRules.HardLandingStaggerSeconds, LadderRules.HardLandingSpeedFactor);
                EmitNoise(LadderRules.HardLandingNoiseSeconds);
                Jolt(0.75f, 0.35f, 4.5f);
                if (audio != null)
                {
                    audio.PlayLand();
                }
                GrayboxGame game = GrayboxGame.Instance;
                if (game != null && game.Map != null)
                {
                    Room landingRoom = game.Map.Nearest(PhysicalPosition);
                    if (landingRoom != null)
                    {
                        RoomId id = RoomMap.ToId(landingRoom);
                        game.Map.NoiseLog.Add(id, id, 1.0f, PhysicalPosition, this);
                    }
                }
            }
            // A drop no deeper than a step (RigidCharacter.MaxStep) is a step down, not a landing: only a faster fall bangs.
            else if (justLanded && landedAt > StepDownSpeed)
            {
                lastLandingTime = Time.time;
                if (audio != null)
                {
                    audio.PlayLand();
                }
            }
            else if (grounded && IsMoving && audio != null)
            {
                audio.PlayFootstep(IsSprinting, CurrentSurface);
            }

            wasGrounded = grounded;
        }

        private void StartSlide()
        {
            IsSliding = true;
            slideElapsed = 0f;
            lastSlideTime = Time.time;
            planar = SlideRules.Start(planar, Slide);
            PostureState.Set(Posture.Slide);
            if (audio != null)
            {
                audio.PlaySlide();
            }
        }

        /// <summary>Ends a slide where it is: the body is left crouched (and stays low under a roof).</summary>
        private void StopSlide()
        {
            if (!IsSliding)
            {
                return;
            }

            IsSliding = false;
            PostureState.Set(Posture.Crouch);
        }

        /// <summary>A slide only carries and loses the speed it started with: no drive, no steering. Walls and props still take it.</summary>
        private void SlideMove(Stamina pool, bool grounded)
        {
            IsMoving = true;
            IsSprinting = false;
            CurrentGait = Gait.Crouch;
            lastMoveTime = Time.time;
            // High-speed slide momentum freezes stamina recovery (prevents infinite slide-hop loop)

            slideElapsed += Time.deltaTime;
            legMode = LegMode.Slide;
            pressing = PlanarVelocity;
            if (SlideRules.Ended(planar, slideElapsed, Slide, CurrentSurfaceProfile.SlideMaxSeconds))
            {
                StopSlide();
                legMode = LegMode.Free;
                legWanted = default;
                legEffort = 1f;
            }

            wasGrounded = grounded;
        }

        private void UpdateCurrentSurface()
        {
            RoomMap map = GrayboxGame.Instance != null ? GrayboxGame.Instance.Map : null;
            CurrentSurface = RoomSurfaceLayer.SampleAt(map, PhysicalPosition);

            float now = Time.time;
            if (CurrentSurface == SurfaceKind.Water)
            {
                wetUntilTime = now + WetTrailDurationSeconds;
            }
            else if (now <= wetUntilTime && IsMoving && IsGrounded && now >= nextWetFootprintAt)
            {
                nextWetFootprintAt = now + 0.45f;
                wetFootprints.Add(new WetFootprint(PhysicalPosition, now + WetTrailDurationSeconds));
            }

            for (int i = wetFootprints.Count - 1; i >= 0; i--)
            {
                if (wetFootprints[i].ExpiresAt < now)
                {
                    wetFootprints.RemoveAt(i);
                }
            }
        }

        /// <summary>Applies <see cref="Body"/> to the rigidbody, the capsule and the camera.</summary>
        public void ApplyBody()
        {
            posture = new PostureState(Body);
            if (Rigid == null)
            {
                return;
            }

            Rigid.mass = Body.Mass;
            Capsule.radius = Body.Radius;
            Capsule.sharedMaterial = RigidCharacter.MaterialFor(Body);
            ApplyHeight();
        }

        /// <summary>Moves the height toward the posture, held down by whatever is overhead, and resizes body and camera.</summary>
        private void UpdatePosture()
        {
            PostureState.Tick(Time.deltaTime, Headroom());
            ApplyHeight();
        }

        /// <summary>Half the thickness of a body lying on the floor (m; chest to back of a lying adult is about 0.25-0.3, a stated value).</summary>
        public const float LyingRadius = 0.14f;

        /// <summary>Sizes the capsule and camera to the current height. The pivot is at the feet, so they stay planted.</summary>
        private void ApplyHeight()
        {
            float height = CurrentHeight;
            float ventBlend = ventCrawl != null ? ventCrawl.TransitionBlend01 : 0f;
            float capsuleHeight = ventBlend > 0.001f
                ? Mathf.Lerp(height, VentCrawlRules.CrawlCapsuleHeight, ventBlend)
                : height;
            if (Capsule != null && Grab != null && Grab.IsLying)
            {
                // Lying flat (thrown down, D-067): the body's collider lies along it, a body's length and a lying body's thickness, so
                // whoever walks into it meets the whole body, not a stub at its hips.
                if (Capsule.direction != 2)
                {
                    Capsule.direction = 2;
                    Capsule.radius = LyingRadius;
                    Capsule.height = Body.Height;
                    Capsule.center = new Vector3(0f, LyingRadius, 0f);
                }
            }
            else if (Capsule != null && Capsule.direction != 1)
            {
                Capsule.direction = 1;
                Capsule.radius = Body.Radius;
                RigidCharacter.SizeCapsule(Capsule, capsuleHeight, 0f);
            }
            else if (Capsule != null && Mathf.Abs(Capsule.height - Mathf.Max(capsuleHeight, 2f * Capsule.radius)) > 0.0001f)
            {
                RigidCharacter.SizeCapsule(Capsule, capsuleHeight, 0f);
            }

            if (Cam != null)
            {
                float sideways = lean != null ? lean.Sideways : 0f;
                float camY = Body.CameraHeight * Body.Scale(height);
                if (ventBlend > 0.001f)
                {
                    camY = Mathf.Lerp(camY, VentCrawlRules.CrawlCameraHeight, ventBlend);
                }
                Cam.transform.localPosition = new Vector3(sideways, camY, Body.CameraAhead);
            }
        }

        /// <summary>Free height above the feet, up to the standing height: a roof or table top holds a low body down.</summary>
        public float Headroom()
        {
            float radius = Body.Radius * 0.9f;
            float start = radius + 0.05f;
            Vector3 origin = transform.position + Vector3.up * start;
            float reach = Body.Height - start - radius;
            float free = Body.Height;
            int count = Physics.SphereCastNonAlloc(origin, radius, Vector3.up, roofHits, Mathf.Max(0f, reach), GrayboxLayers.Queries, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = roofHits[i];
                // A cast that starts inside a collider reports distance 0: that is the body itself (or the floor), not a roof.
                if (hit.distance <= 0f || hit.collider.transform.IsChildOf(transform))
                {
                    continue;
                }

                free = Mathf.Min(free, start + hit.distance + radius);
            }

            return free;
        }

        /// <summary>Moves the body to <paramref name="position"/> and stops it; posture, look and everything else stay as they are.</summary>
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

        /// <summary>Puts the body at <paramref name="position"/>, standing, with no speed (a spawn, a reset).</summary>
        /// <summary>
        /// Turns the body to face <paramref name="direction"/> (flat) and levels the look: a body thrown away from an oni is swung
        /// round and goes down face first the way it was thrown (D-067). The rigidbody takes the facing in LateUpdate.
        /// </summary>
        public void FaceToward(Vector3 direction)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 1e-6f)
            {
                return;
            }

            transform.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
            pitch = 0f;
            if (Cam != null)
            {
                Cam.transform.localEulerAngles = Vector3.zero;
            }
        }

        public void Teleport(Vector3 position)
        {
            if (Rigid != null)
            {
                if (!Rigid.isKinematic)
                {
                    Rigid.linearVelocity = Vector3.zero;
                    Rigid.angularVelocity = Vector3.zero;
                }

                Rigid.position = position;
            }

            transform.position = position;
            Physics.SyncTransforms();
            lastMoveTime = -10f;
            wasGrounded = true;
            pitch = 0f;
            IsSliding = false;
            lastSlideTime = -10f;
            legMode = LegMode.Free;
            legWanted = default;
            if (lean != null)
            {
                lean.ResetLean();
            }

            PostureState.Snap(Posture.Stand);
            if (ladder != null)
            {
                ladder.Dismount(false);
                ladder.ClearEmergencyDropTracking();
            }
            if (ventCrawl != null)
            {
                ventCrawl.ResetImmediate();
            }
            ApplyHeight();
            if (Cam != null)
            {
                Cam.transform.localEulerAngles = Vector3.zero;
            }
        }

        /// <summary>
        /// Out or escaped bodies are not in the maze any more: no collider (nobody bumps into them), no gravity, no motion.
        /// Back in play they are an ordinary rigidbody again.
        /// </summary>
        public void SetBodyActive(bool active)
        {
            if (Rigid == null)
            {
                return;
            }

            if (active)
            {
                Capsule.enabled = true;
                Rigid.isKinematic = false;
            }
            else
            {
                Rigid.linearVelocity = Vector3.zero;
                Capsule.enabled = false;
                Rigid.isKinematic = true;
            }
        }

        /// <summary>The oni this body last ran into, how fast the two closed on each other (before the contact was solved) and when.</summary>
        public OniController LastOniImpact { get; private set; }

        public float LastOniImpactSpeed { get; private set; }

        public float LastOniImpactAt { get; private set; } = -999f;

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
            if (other == null || ReferenceEquals(other, this))
            {
                return;
            }

            CharacterContacts.Report(this, other, collision.impulse.magnitude);
            OniController oni = other as OniController;
            if (oni != null)
            {
                Vector3 normal = collision.GetContact(0).normal;
                normal.y = 0f;
                LastOniImpact = oni;
                LastOniImpactSpeed = normal.sqrMagnitude > 1e-6f ? Mathf.Abs(Vector3.Dot(collision.relativeVelocity, normal.normalized)) : 0f;
                LastOniImpactAt = Time.time;
            }
        }
    }
}

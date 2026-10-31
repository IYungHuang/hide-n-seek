using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(PlayerStamina))]
    public class PlayerController : MonoBehaviour, IPushSource, IDoorBody, IPhysicalBody
    {
        public float WalkSpeed = 2.8f;
        public float RunSpeed = 4.6f;
        public float SprintSpeed = 7.2f;
        public float CrouchSpeed = 1.4f;
        public float MouseSensitivity = 2f;
        public float Gravity = -20f;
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
            transform.position + Vector3.up * (Body.SightTargetHeight * Body.Scale(CurrentHeight)) + (lean != null ? lean.HeadOffset : Vector3.zero);

        /// <summary>The point used to check whether a wall stands between someone and this player's body.</summary>
        public Vector3 ChestPoint => transform.position + Vector3.up * (Body.ChestHeight * Body.Scale(CurrentHeight));

        public bool IsSprinting { get; private set; }
        public Gait CurrentGait { get; private set; }
        public bool IsLandingNoisy => Time.time - lastLandingTime <= LandingNoiseSeconds;

        /// <summary>Dropped out of a sprint into a slide: low, fast, no steering, slowing down.</summary>
        public bool IsSliding { get; private set; }

        /// <summary>The start of a slide is loud, like a landing.</summary>
        public bool IsSlideNoisy => Time.time - lastSlideTime <= Slide.NoiseSeconds;
        /// <summary>Moved at an audible gait (run or sprint) within the last 0.8 s. Walking is silent.</summary>
        public bool WasMovingRecently => Time.time - lastMoveTime <= 0.8f;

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

                if (controller != null && !controller.isGrounded)
                {
                    return 0.65f;
                }

                if (!IsMoving)
                {
                    return 0.05f;
                }

                if (CurrentGait == Gait.Crouch)
                {
                    return 0.05f;
                }

                return CurrentGait == Gait.Walk ? 0.1f : 0.35f;
            }
        }

        public bool IsMoving { get; private set; }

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

        public Vector3 Velocity { get; private set; }

        /// <summary>The horizontal speed the body is carrying (y is 0); inertia changes it a little each frame.</summary>
        public Vector3 PlanarVelocity => new Vector3(planar.X, 0f, planar.Z);

        Vector3 IDoorBody.Position => this != null ? transform.position : Vector3.zero;
        Vector3 IDoorBody.Velocity => this != null ? PlanarVelocity : Vector3.zero;
        Vector3 IDoorBody.Pressing => this != null ? pressing : Vector3.zero;
        float IDoorBody.PushLoudness => this != null && Body != null ? DoorImpact.Loudness(Body.Mass * planar.Length) : 0f;
        float IDoorBody.Radius => this != null && Body != null ? Body.Radius : 0.3f;

        Vector3 IPhysicalBody.Position => this != null ? transform.position : Vector3.zero;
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
                return this != null && !Frozen && owner != null && owner.IsActive && (Grab == null || !Grab.IsBusy);
            }
        }

        public void TakeImpulse(Vector3 newtonSeconds, IPhysicalBody from)
        {
            if (Body == null || Body.Mass <= 0f)
            {
                return;
            }

            planar = new Planar(planar.X + newtonSeconds.x / Body.Mass, planar.Z + newtonSeconds.z / Body.Mass);
        }

        private PlayerRig Rig => rig != null ? rig : (rig = GetComponent<PlayerRig>());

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

        private CharacterController controller;
        private PlayerStamina stamina;
        private PlayerPeek peek;
        private PlayerLean lean;
        private Vector3 lastPosition;
        private GrayboxAudio audio;
        private float pitch;
        private float verticalVelocity;
        private float lastLandingTime = -10f;
        private float lastMoveTime = -10f;
        private bool wasGrounded = true;
        private ICharacterView[] views;
        private PlayerRig rig;
        private PlayerHealth health;
        private float lastYaw;
        private Planar planar;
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

            controller = GetComponent<CharacterController>();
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

        private void Update()
        {
            if (Frozen || (GrayboxGame.Instance != null && !GrayboxGame.Instance.IsSimulationRunning))
            {
                IsMoving = false;
                IsSprinting = false;
                CurrentGait = Gait.Idle;
                StopSlide();
                Velocity = Vector3.zero;
                planar = default;
                pressing = Vector3.zero;
                lastPosition = transform.position;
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
            HandleLook(frame);
            Grip?.Tick(frame);
            if (Grab != null && Grab.IsBusy)
            {
                HoldStill();
            }
            else
            {
                HandleMove(frame);
            }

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

            rig?.TickUseItem(frame.UseItem || Input.GetKeyDown(KeyCode.F), frame.UseItemHeld);
        }

        private float pushForce;

        /// <summary>Newtons the legs are pushing with this frame (the drive, scaled down for a gentle walk).</summary>
        float IPushSource.PushForce => pushForce;

        private PropGrip grip;

        private PropGrip Grip => grip != null ? grip : (grip = GetComponent<PropGrip>());

        private PlayerGrab grab;

        private PlayerGrab Grab => grab != null ? grab : (grab = GetComponent<PlayerGrab>());

        /// <summary>
        /// Held by an oni or lying knocked down: no steering and no speed of its own (<see cref="PlayerGrab"/> pulls the
        /// body), but the height still follows the posture and gravity still holds the feet down.
        /// </summary>
        private void HoldStill()
        {
            peek?.Tick(false);
            IsMoving = false;
            IsSprinting = false;
            CurrentGait = Gait.Idle;
            StopSlide();
            planar = default;
            pressing = Vector3.zero;
            UpdatePosture();
            if (controller.isGrounded && verticalVelocity < 0f)
            {
                verticalVelocity = -2f;
            }

            verticalVelocity += Gravity * Time.deltaTime;
            controller.Move(Vector3.up * (verticalVelocity * Time.deltaTime));
            wasGrounded = controller.isGrounded;
            if (Time.deltaTime > 0f)
            {
                Velocity = (transform.position - lastPosition) / Time.deltaTime;
            }

            lastPosition = transform.position;
        }

        /// <summary>A wall or post that stopped the body also took the speed it was carrying into it.</summary>
        private void KeepOnlyWhatMoved(Vector3 before)
        {
            if (Time.deltaTime <= 0f)
            {
                return;
            }

            Vector3 moved = (transform.position - before) / Time.deltaTime;
            Planar actual = new Planar(moved.x, moved.z);
            float carried = planar.Length;
            if (actual.Length > carried && actual.Length > 0f)
            {
                float scale = carried / actual.Length;
                actual = new Planar(actual.X * scale, actual.Z * scale);
            }

            planar = actual;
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

        private void HandleLook(PlayerInputFrame frame)
        {
            if (Cursor.lockState != CursorLockMode.Locked || Cam == null)
            {
                return;
            }

            float mouseX = frame.LookX * MouseSensitivity;
            float mouseY = frame.LookY * MouseSensitivity;

            transform.Rotate(Vector3.up * mouseX);
            pitch = Mathf.Clamp(pitch - mouseY, -80f, 80f);
            Cam.transform.localEulerAngles = new Vector3(pitch, 0f, lean != null ? -lean.Amount * lean.RollDegrees : 0f);
        }

        private void HandleMove(PlayerInputFrame frame)
        {
            // Holding a door ajar is slow and quiet work: no running or sprinting while peeking. A door in reach takes E
            // as the peek, so it does not lean too.
            bool peeking = peek != null && peek.Tick(frame.Peek);
            bool leaning = false;
            if (lean != null)
            {
                Vector3 head = transform.position + Vector3.up * (Body.CameraHeight * Body.Scale(CurrentHeight));
                lean.Tick(frame.LeanLeft, frame.LeanRight && !peeking, head, Time.deltaTime);
                leaning = lean.IsLeaning;
            }

            // Leaning out is standing still and looking: the feet stay put (inertia still brakes the body).
            float x = leaning ? 0f : frame.MoveX;
            float z = leaning ? 0f : frame.MoveY;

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
                if (Posture == Posture.Stand && controller.isGrounded && SlideRules.CanStart(planar.Length, CurrentGait, Slide) && pool.TrySpendSlide())
                {
                    StartSlide();
                }
                else
                {
                    PostureState.Set(Posture == Posture.Stand ? Posture.Crouch : Posture.Stand);
                }
            }

            UpdatePosture();
            if (IsSliding)
            {
                SlideMove(pool);
                return;
            }

            bool crouched = Posture != Posture.Stand || PostureState.IsLow;
            CurrentGait = GaitRules.Resolve(IsMoving, frame.Walk || peeking, z > 0.1f && frame.Sprint, pool.CanSprint, crouched);
            IsSprinting = CurrentGait == Gait.Sprint;
            if (CurrentGait == Gait.Run || CurrentGait == Gait.Sprint)
            {
                lastMoveTime = Time.time;
            }

            pool.Tick(Time.deltaTime, CurrentGait, stamina.Modifiers);

            if (frame.Jump && controller.isGrounded && pool.TrySpendJump())
            {
                verticalVelocity = Mathf.Sqrt(2f * Mathf.Abs(Gravity) * JumpHeight);
                if (audio != null)
                {
                    audio.PlayJump();
                }
            }

            float baseSpeed = GaitTopSpeed(CurrentGait == Gait.Idle ? Gait.Run : CurrentGait);
            bool winded = CurrentGait == Gait.Run || CurrentGait == Gait.Sprint;
            float effort = winded ? pool.Effort : 1f;
            float speed = Effort.TopSpeed(WalkSpeed, baseSpeed, effort) * stamina.Modifiers.Multiplier(StatId.MoveSpeed);
            if (IsStaggered)
            {
                speed *= staggerFactor;
            }

            Vector3 wanted = (transform.right * input.x + transform.forward * input.z) * speed;
            pressing = wanted;
            float driveForce = Effort.DriveForce(Body.DriveForce, effort);
            // Leaning on a movable prop: it takes its share of the drive, and a prop the legs can shift is carried along.
            // A gripped prop is hauled with the whole drive (push or drag); a plain walk or crouch leans gently.
            PropGrip grip = Grip;
            pushForce = driveForce;
            GripMode gripMode = grip != null ? grip.Mode : GripMode.None;
            IPhysicalProp pushed;
            if (gripMode == GripMode.Drag)
            {
                pushed = grip.Drag(wanted, driveForce, Time.deltaTime);
            }
            else if (gripMode == GripMode.Push)
            {
                pushed = CharacterContacts.PushProps(this, wanted, driveForce, Time.deltaTime);
            }
            else
            {
                float press = Mathf.Clamp01(wanted.magnitude / Mathf.Max(RunSpeed, 0.01f));
                pushForce = driveForce * press;
                pushed = CharacterContacts.PushProps(this, wanted, driveForce * press, Time.deltaTime, press >= 0.9f);
            }

            float drivenMass = Body.Mass;
            if (gripMode == GripMode.Carry)
            {
                drivenMass = PushRules.CarriedMass(Body, grip.Held.Spec, GripMode.Carry);
            }
            else if (pushed != null && PushRules.CanShift(driveForce, pushed.Spec))
            {
                drivenMass = PushRules.CarriedMass(Body, pushed.Spec, GripMode.Push);
            }

            planar = BodyMotion.Step(
                planar, new Planar(wanted.x, wanted.z), drivenMass,
                driveForce, Body.BrakeForce, Time.deltaTime);
            Vector3 limited = CharacterContacts.LimitIntoProps(this, PlanarVelocity);
            if (grip != null)
            {
                limited = grip.LimitRope(limited);
            }

            planar = new Planar(limited.x, limited.z);

            Vector3 beforeMove = transform.position;
            controller.Move(PlanarVelocity * Time.deltaTime);
            KeepOnlyWhatMoved(beforeMove);
            ResolveOniCollisions();

            if (controller.isGrounded && verticalVelocity < 0f)
            {
                verticalVelocity = -2f;
            }

            verticalVelocity += Gravity * Time.deltaTime;
            controller.Move(Vector3.up * (verticalVelocity * Time.deltaTime));

            bool groundedAfterMove = controller.isGrounded;
            bool justLanded = !wasGrounded && groundedAfterMove && verticalVelocity <= 0f;
            if (justLanded)
            {
                lastLandingTime = Time.time;
                if (audio != null)
                {
                    audio.PlayLand();
                }
            }
            else if (groundedAfterMove && IsMoving && audio != null)
            {
                audio.PlayFootstep(IsSprinting);
            }

            wasGrounded = groundedAfterMove;

            if (Time.deltaTime > 0f)
            {
                Velocity = (transform.position - lastPosition) / Time.deltaTime;
            }

            lastPosition = transform.position;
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

        /// <summary>A slide only carries and loses the speed it started with: no drive, no steering. Walls still take it.</summary>
        private void SlideMove(Stamina pool)
        {
            IsMoving = true;
            IsSprinting = false;
            CurrentGait = Gait.Crouch;
            lastMoveTime = Time.time;
            // High-speed slide momentum freezes stamina recovery (prevents infinite slide-hop loop)

            slideElapsed += Time.deltaTime;
            planar = SlideRules.Step(planar, Time.deltaTime, Slide);
            Vector3 slideLimited = CharacterContacts.LimitIntoProps(this, PlanarVelocity);
            planar = new Planar(slideLimited.x, slideLimited.z);
            pressing = PlanarVelocity;
            Vector3 beforeMove = transform.position;
            controller.Move(PlanarVelocity * Time.deltaTime);
            KeepOnlyWhatMoved(beforeMove);
            ResolveOniCollisions();
            if (SlideRules.Ended(planar, slideElapsed, Slide))
            {
                StopSlide();
            }

            if (controller.isGrounded && verticalVelocity < 0f)
            {
                verticalVelocity = -2f;
            }

            verticalVelocity += Gravity * Time.deltaTime;
            controller.Move(Vector3.up * (verticalVelocity * Time.deltaTime));
            wasGrounded = controller.isGrounded;

            if (Time.deltaTime > 0f)
            {
                Velocity = (transform.position - lastPosition) / Time.deltaTime;
            }

            lastPosition = transform.position;
        }

        /// <summary>Applies <see cref="Body"/> to the character controller and the camera.</summary>
        public void ApplyBody()
        {
            posture = new PostureState(Body);
            CharacterController character = GetComponent<CharacterController>();
            character.radius = Body.Radius;
            // Inertia starts from a crawl: a tired body's first frame moves under a millimetre, which the default
            // minimum would throw away (and with it all the speed it had built up).
            character.minMoveDistance = 0f;
            ApplyHeight(character);
        }

        /// <summary>Moves the height toward the posture, held down by whatever is overhead, and resizes body and camera.</summary>
        private void UpdatePosture()
        {
            PostureState.Tick(Time.deltaTime, Headroom());
            ApplyHeight(controller);
        }

        /// <summary>Sizes the capsule and camera to the current height. The pivot is at the feet, so they stay planted.</summary>
        private void ApplyHeight(CharacterController character)
        {
            float height = CurrentHeight;
            if (character != null && Mathf.Abs(character.height - height) > 0.0001f)
            {
                character.height = height;
                character.center = new Vector3(0f, height * 0.5f, 0f);
                character.stepOffset = Mathf.Min(0.3f, height * 0.15f);
            }

            if (Cam != null)
            {
                Vector3 local = Cam.transform.localPosition;
                float sideways = lean != null ? lean.Sideways : 0f;
                Cam.transform.localPosition = new Vector3(sideways, Body.CameraHeight * Body.Scale(height), local.z);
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
            int count = Physics.SphereCastNonAlloc(origin, radius, Vector3.up, roofHits, Mathf.Max(0f, reach), ~0, QueryTriggerInteraction.Ignore);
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

        public void Teleport(Vector3 position)
        {
            controller.enabled = false;
            transform.position = position;
            controller.enabled = true;
            verticalVelocity = 0f;
            planar = default;
            lastMoveTime = -10f;
            wasGrounded = true;
            lastPosition = position;
            Velocity = Vector3.zero;
            pitch = 0f;
            IsSliding = false;
            lastSlideTime = -10f;
            if (lean != null)
            {
                lean.ResetLean();
            }

            PostureState.Snap(Posture.Stand);
            ApplyHeight(controller);
            if (Cam != null)
            {
                Cam.transform.localEulerAngles = Vector3.zero;
            }
        }

        private void ResolveOniCollisions()
        {
            GrayboxGame game = GrayboxGame.Instance;
            if (game == null)
            {
                return;
            }

            var onis = game.Onis;
            if (onis != null && onis.Count > 0)
            {
                for (int i = 0; i < onis.Count; i++)
                {
                    OniController oni = onis[i];
                    if (oni != null && oni.isActiveAndEnabled)
                    {
                        ResolveWithOni(oni);
                    }
                }
            }
            else if (game.Oni != null && game.Oni.isActiveAndEnabled)
            {
                ResolveWithOni(game.Oni);
            }
        }

        /// <summary>The oni this body last ran into, the speed it carried into it (before the contact cancelled it) and when.</summary>
        public OniController LastOniImpact { get; private set; }

        public float LastOniImpactSpeed { get; private set; }

        public float LastOniImpactAt { get; private set; } = -999f;

        private void ResolveWithOni(OniController oni)
        {
            if (IsSliding || Posture == Posture.Crouch)
            {
                return;
            }

            Vector3 diff = transform.position - oni.transform.position;
            diff.y = 0f;
            float dist = diff.magnitude;
            float minDist = Body.Radius + oni.Body.Radius; // 0.35 + 0.45 = 0.80m
            if (dist < minDist)
            {
                Vector3 pushDir = dist > 0.001f ? (diff / dist) : transform.forward;
                float overlap = minDist - dist;
                controller.Move(pushDir * overlap);

                // Momentum moving directly into the oni. Two bodies in play have already traded it in CharacterContacts; only an
                // oni that holds someone (not a contact target) still stops this body dead here.
                float dot = planar.X * -pushDir.x + planar.Z * -pushDir.z;
                if (dot > 0f)
                {
                    LastOniImpact = oni;
                    LastOniImpactSpeed = dot;
                    LastOniImpactAt = Time.time;
                    if (!(TakesContacts && oni.TakesContacts))
                    {
                        planar = new Planar(planar.X + pushDir.x * dot, planar.Z + pushDir.z * dot);
                    }
                }
            }
        }
    }
}

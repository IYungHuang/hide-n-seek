using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Runs the struggle when an oni grabs this player (Core <see cref="GrabStruggle"/>) and owns the body while it lasts:
    /// the player is held and pulled toward the oni, pushes away with the normal move and sprint inputs, and either gets
    /// free (the oni is stunned) or is knocked down and judged by the 1/4 rule (<see cref="KnockdownRules"/>).
    /// Runs after <see cref="PlayerController"/> so it reads this frame's input.
    /// </summary>
    [DefaultExecutionOrder(10)]
    public class PlayerGrab : MonoBehaviour
    {
        public GrabTuning Tuning = new GrabTuning();

        /// <summary>Seconds the player lies down after a knockdown before getting up.</summary>
        public float GetUpSeconds = 1.2f;

        /// <summary>The first-grab hint, shown on this player's panel until <see cref="HintUntil"/>.</summary>
        public const string FirstGrabHint = "被抓住了！往反方向推，在牠鬆手的瞬間衝刺";

        public const float HintSeconds = 4f;

        /// <summary>After getting free, getting up or being thrown the player cannot be grabbed again for this long (grazes still land).</summary>
        public float GrabImmuneSeconds = 1.0f;

        /// <summary>After throwing a player the oni steadies itself this long before it can touch anyone again.</summary>
        public float FlingRecoverSeconds = 1.0f;

        /// <summary>
        /// A thrown player is down for the fall and the lie (<see cref="FlingRules.DownSeconds"/>) and then rising for
        /// <see cref="FlingRules.RiseSeconds"/>, both from the survivor's own clips at their playback; busy all along.
        /// </summary>
        public bool IsRising { get; private set; }

        /// <summary>Thrown and not yet back on its feet (falling, lying or rising): the look's cue for the fall and rise clips.</summary>
        public bool IsThrownDown => IsKnockedDown && thrownDown;

        /// <summary>Up from a throw and still unsteady (the look's cue for the injured stand and walk).</summary>
        public bool IsUnsteady => Time.time < unsteadyUntil;

        /// <summary>Thrown, on the ground and not yet rising: the body lies flat (its collider too, <see cref="PlayerController"/>).</summary>
        public bool IsLying => IsKnockedDown && thrownDown && !IsRising && Time.time >= landAt;

        /// <summary>Half the width of a body lying face down, arms in (m; a stated value: shoulders about 0.25 a side and a hand's room).</summary>
        public const float LyingHalfWidth = 0.3f;

        /// <summary>Metres the lying body may be pushed before its block in the onis' nav grids is filed again.</summary>
        private const float LyingBlockRefile = 0.2f;

        private bool lyingBlockFiled;
        private Vector3 lyingBlockAt;

        /// <summary>
        /// A body lying on the floor is in the onis' way like a prop (the user's call, 2026-11-03: an oni walked onto a thrown
        /// player): filed as a block of its own mass and lying friction (<see cref="RoomMap.SetPropBlocks"/>), so the nav grid
        /// makes it a costly cell an oni shoves only when there is no way round (<see cref="PushRules.ShoveSeconds"/>). Its footprint
        /// is the lying body's (a body's length along its facing, <see cref="LyingHalfWidth"/> across), boxed square to the axes.
        /// </summary>
        private void UpdateLyingBlock()
        {
            RoomMap map = GrayboxGame.Instance != null ? GrayboxGame.Instance.Map : null;
            if (map == null)
            {
                return;
            }

            if (!IsLying)
            {
                if (lyingBlockFiled)
                {
                    map.ClearPropBlocks(this);
                    lyingBlockFiled = false;
                }

                return;
            }

            Vector3 at = Rig.Controller.PhysicalPosition;
            if (lyingBlockFiled && (at - lyingBlockAt).sqrMagnitude < LyingBlockRefile * LyingBlockRefile)
            {
                return;
            }

            BodySpec body = Rig.Controller.Body;
            Vector3 f = Rig.Controller.transform.forward;
            float halfLength = body.Height * 0.5f;
            var box = new PropBox(at.x, at.z,
                Mathf.Abs(f.x) * halfLength + Mathf.Abs(f.z) * LyingHalfWidth,
                Mathf.Abs(f.z) * halfLength + Mathf.Abs(f.x) * LyingHalfWidth,
                0f, 2f * PlayerController.LyingRadius)
            {
                Mass = body.Mass,
                Friction = body.LyingFriction
            };
            map.SetPropBlocks(this, new[] { box });
            lyingBlockFiled = true;
            lyingBlockAt = at;
            LyingBlock = box;
        }

        /// <summary>The block last filed for the lying body (for tests).</summary>
        public PropBox LyingBlock { get; private set; }

        /// <summary>Whether the lying body is in the onis' nav grids now.</summary>
        public bool LyingBlockFiled => lyingBlockFiled;

        private bool thrownDown;
        private float landAt;
        private float riseUntil;
        private float unsteadyUntil = -999f;

        /// <summary>After getting up from a throw: seconds of unsteady legs, at this share of the speed, and the view swaying.</summary>
        public float FlungWobbleSeconds = 1.6f;
        public float FlungWobbleSpeed = 0.6f;

        /// <summary>Metres of drag per stumbling step (the feet scuff about a stride apart at the drag's 2 m/s).</summary>
        public const float DragStepMetres = 0.6f;

        /// <summary>The throw speed this player last got (m/s, on top of the drag's), for tests.</summary>
        public float LastThrowSpeed { get; private set; }

        private bool wobbleAfterGetUp;
        private float dragStepLeft = DragStepMetres;

        public float EscapeStunSeconds = 1.0f;
        public float GetUpStunSeconds = 1.2f;

        /// <summary>The oni holding this player (through the knockdown too); null when free.</summary>
        public OniController GrabbedBy { get; private set; }

        public GrabStruggle Struggle { get; private set; }

        /// <summary>How the current grab holds (set from the oni's body when it begins).</summary>
        public GrabStyle Style { get; private set; }

        /// <summary>Where a dragging oni is taking the pair (the centre of its own next room); valid while dragging.</summary>
        public Vector3 DragTarget { get; private set; }

        /// <summary>The last grab ended with the oni throwing the player (kept for tests and the HUD).</summary>
        public bool LastFlung { get; private set; }

        public bool CanBeGrabbed => Time.time >= grabImmuneUntil;
        public bool IsKnockedDown { get; private set; }
        public bool IsHolding => Struggle != null && GrabbedBy != null && !IsKnockedDown;
        public bool IsBusy => IsHolding || IsKnockedDown;

        /// <summary>
        /// Taken from up on a block (the feet higher over the oni's floor than a step): the hand has the legs and the oni backs off,
        /// hauling the body over the edge to fall in front of it. The struggle starts when the feet are on the floor.
        /// </summary>
        public bool IsPullingDown { get; private set; }

        /// <summary>The oni backs off this fast (m/s), the speed of a drag.</summary>
        private const float PullDownSpeed = 2f;

        /// <summary>Not down by then (the oni has a wall behind it): the hand lets go.</summary>
        private const float PullDownSeconds = 2f;

        private float pullDownUntil;

        /// <summary>How many times the oni's grip went loose in this grab (each one is marked by a sound and a rumble).</summary>
        public int LooseCues { get; private set; }

        /// <summary>Strained-breath cues played this grab (pushing that gains ground).</summary>
        public int EffortCues { get; private set; }

        public const float EffortCueSeconds = 0.25f;

        /// <summary>How far past neutral the view leans away from the oni when escape is near (share of the pull drift).</summary>
        public const float EscapeLean = 0.6f;

        /// <summary>How much harder the view is pulled toward the oni during a drag tell.</summary>
        public const float TellTug = 5f;

        private float nextEffortCueAt;

        /// <summary>The player was nearly out of breath when grabbed: a knockdown will not get up (shown on the panel).</summary>
        public bool TooTired { get; private set; }

        public string Hint { get; private set; } = "";
        public float HintUntil { get; private set; }
        public bool HasHint => !string.IsNullOrEmpty(Hint) && Time.time < HintUntil;

        /// <summary>World direction from the player toward the oni; zero when free.</summary>
        public Vector3 PullDirection { get; private set; }

        /// <summary>The oni was behind the body when it took hold (decided once, so turning the head mid struggle changes nothing): looks only.</summary>
        public bool FromBehind { get; private set; }

        /// <summary>The grip starts with the bodies up to a metre apart: the hand lands as they come to the hold distance (this much over it).</summary>
        public const float HandOnMargin = 0.04f;

        /// <summary>A body that cannot close (a wall, a block) feels the hand by now all the same.</summary>
        public const float HandOnLatestSeconds = 0.5f;

        /// <summary>However close the bodies, the oni's arms take this long to come up (its grab pose's fade).</summary>
        public const float HandOnEarliestSeconds = 0.15f;

        private bool handOn;
        private float handOnLatest;

        /// <summary>The oni's hand has reached the body: what the body shows of being held starts here, not at the rule's first frame. Looks only.</summary>
        public bool HandOn
        {
            get
            {
                if (!IsHolding)
                {
                    return false;
                }

                if (!handOn)
                {
                    Vector3 gap = GrabbedBy.PhysicalPosition - Rig.Controller.PhysicalPosition;
                    gap.y = 0f;
                    bool armsOut = Time.time >= handOnLatest - HandOnLatestSeconds + HandOnEarliestSeconds;
                    handOn = Time.time >= handOnLatest || (armsOut && gap.magnitude <= holdOffset.magnitude + HandOnMargin);
                }

                return handOn;
            }
        }

        /// <summary>This frame the oni's back is against a wall, door, prop or spike floor, so its grip is halved.</summary>
        public bool OniBraced { get; private set; }

        /// <summary>
        /// The grip is a spring and damper between the two bodies (critically damped, this many seconds to settle), its force
        /// limited by the oni's hand strength (<see cref="PushRules.GripLimit"/>). The time constant is the plan's, not the oni's.
        /// </summary>
        public const float GripSeconds = GripSpring.Seconds;

        /// <summary>The horizontal force (N) the grip put on the player in the last physics step; tests read it.</summary>
        public float LastGripForce { get; private set; }

        private PlayerRig rig;
        private float staminaAtGrab;
        private Vector3 holdOffset;
        private Vector3 oniLast;
        private Vector3 playerLast;

        /// <summary>The body's effort when the hand landed: adrenaline, the push keeps it for the whole struggle.</summary>
        private float effortAtGrab;

        /// <summary>The effort the body had when it was grabbed: the legs push with it for the whole struggle.</summary>
        public float EffortAtGrab => effortAtGrab;
        private float grabMomentum;
        private float getUpAt;
        private bool tutorialGrab;
        private bool wasLoose;
        private float grabImmuneUntil;
        private bool dragTellCued;
        private bool dragStarted;
        private Room dragRoom;
        private PlayerCameraBob bob;
        private readonly RaycastHit[] behindHits = new RaycastHit[8];

        private PlayerRig Rig => rig != null ? rig : (rig = GetComponent<PlayerRig>());

        /// <summary>
        /// The oni's hand lands. Costs the grab's own price (a graze), then starts the struggle. Refused when this player is
        /// already held or knocked down, or is not in the maze.
        /// </summary>
        public bool Begin(OniController oni, float momentum)
        {
            PlayerRig player = Rig;
            if (IsBusy || oni == null || player == null || !player.IsInPlay || oni.IsGrabbing || !CanBeGrabbed)
            {
                return false;
            }

            player.Grip.Release();
            player.Controller.Climb.Cancel();
            Stamina pool = player.Stamina.EnsurePool();
            staminaAtGrab = pool.Current;
            effortAtGrab = pool.Effort;
            grabMomentum = momentum;
            TooTired = staminaAtGrab <= pool.Max / 4f;
            player.Health.Apply(DamageEvent.FromContact(DamageTier.Graze, momentum, "oni", oni.DamageTuning));
            if (!player.IsActive)
            {
                return false;
            }

            // The first grab of a run is a safe lesson (spec 6.7): it hints, cannot fail and hurts half.
            RunState run = GrayboxGame.Instance != null ? GrayboxGame.Instance.Run : null;
            tutorialGrab = run != null && !run.HasBeenGrabbed;
            if (tutorialGrab)
            {
                run.MarkGrabbed();
                PlayerController c = Rig != null ? Rig.Controller : null;
                Hint = InputDeviceTracker.UsingGamepad
                    ? "被抓住了！往反方向推，並按住 " + InputDeviceTracker.Prompt(GameAction.LeanRight, c) + " 或 " + InputDeviceTracker.Prompt(GameAction.Sprint, c) + " 衝刺掙脫"
                    : FirstGrabHint;
                HintUntil = Time.time + HintSeconds;
            }

            GrabbedBy = oni;
            LooseCues = 0;
            EffortCues = 0;
            nextEffortCueAt = 0f;
            wasLoose = false;
            Style = GrabStyleRules.For(oni.Body, oni.GrabStyleTuning);
            Struggle = new GrabStruggle(Tuning.FullGrip(oni.Body.DriveForce), Tuning, Style, run != null ? run.Difficulty.GrabEase : 1f);
            LastFlung = false;
            dragTellCued = false;
            dragStarted = false;
            dragRoom = null;
            DragSteps = 0;
            dragStepLeft = DragStepMetres;
            wobbleAfterGetUp = false;
            IsKnockedDown = false;
            PullDirection = FlatToward(oni);
            FromBehind = Vector3.Dot(transform.forward, PullDirection) < 0f;
            handOn = false;
            handOnLatest = Time.time + HandOnLatestSeconds;
            // Where the oni's hand holds the player: HoldDistance away from the oni, the way the player stands now. The hand
            // keeps that place whichever way the oni turns.
            holdOffset = -PullDirection * HoldDistanceTo(oni, -PullDirection);
            oniLast = oni.transform.position;
            playerLast = transform.position;
            NoteFloorsAtGrab(oni);
            oni.BeginHolding(player);
            IsPullingDown = FeetOverOniFloor(oni) > RigidCharacter.MaxStep;
            pullDownUntil = Time.time + PullDownSeconds;
            GrayboxGame.Instance?.Stats.AddGrab(Style);
            // The hand lands: the view is yanked and jarred.
            player.Controller.Jolt(1f, 0.7f, 8f);
            return true;
        }

        /// <summary>
        /// Burns the held item to break the grip: only while standing grabbed, only an item whose data says it breaks a grip.
        /// Returns false and consumes nothing otherwise. Still costs a graze and the stamina the struggle would have.
        /// </summary>
        public bool TryItemEscape()
        {
            PlayerRig player = Rig;
            if (!IsHolding || player == null || player.Inventory == null || !player.Inventory.HasItem)
            {
                return false;
            }

            if (TacticalItemInfo.CaptureEffect(player.Inventory.Slot) != CaptureItemEffect.BreakGrip || !player.TryUseCaptureItem())
            {
                return false;
            }

            Struggle.BreakFree();
            player.Health.Apply(DamageEvent.FromContact(DamageTier.Graze, 0f, "oni", GrabbedBy.DamageTuning));
            Escape(true);
            return true;
        }

        /// <summary>Ends any grab without side effects (round reset, the oni is gone, the player is out).</summary>
        public void Clear()
        {
            if (GrabbedBy != null)
            {
                GrabbedBy.Hunched = false;
                GrabbedBy.HoldWanted = Vector3.zero;
                GrabbedBy.ReleaseHolding(Rig);
            }

            LastGripForce = 0f;

            GrabbedBy = null;
            Struggle = null;
            IsPullingDown = false;
            IsKnockedDown = false;
            IsRising = false;
            thrownDown = false;
            if (lyingBlockFiled)
            {
                GrayboxGame.Instance?.Map?.ClearPropBlocks(this);
                lyingBlockFiled = false;
            }
            PullDirection = Vector3.zero;
            OniBraced = false;
            TooTired = false;
            tutorialGrab = false;
            SetPull(Vector3.zero);
            Pad()?.StopRumble();
            PlayerController controller = Rig != null ? Rig.Controller : null;
            if (controller != null && controller.PostureState.Target == Posture.Slide)
            {
                controller.PostureState.Set(Posture.Stand);
            }
        }

        private void Update()
        {
            if (!IsBusy || (GrayboxGame.Instance != null && !GrayboxGame.Instance.IsSimulationRunning))
            {
                return;
            }

            PlayerRig player = Rig;
            bool oniGone = GrabbedBy == null || !GrabbedBy.isActiveAndEnabled;
            if (player == null || !player.IsActive || (IsHolding && oniGone) || (!oniGone && FlatDistanceTo(GrabbedBy) > LetGoDistance)
                || (IsHolding && !oniGone && FloorsMovedApart(GrabbedBy)))
            {
                // The oni is gone, or the player was moved away from it (a teleport, a reset): nothing holds anyone from afar.
                Clear();
                return;
            }

            if (IsKnockedDown)
            {
                player.Controller.EmitNoise(0.5f);
                SetPull(Vector3.zero);
                UpdateLyingBlock();
                if (thrownDown && !IsRising && Time.time >= getUpAt)
                {
                    // Lain long enough: the rise begins (the body is still busy until it stands).
                    IsRising = true;
                    riseUntil = Time.time + FlingRules.RiseSeconds;
                }
                else if ((!thrownDown && Time.time >= getUpAt) || (IsRising && Time.time >= riseUntil))
                {
                    GetUp();
                }

                return;
            }

            if (IsPullingDown)
            {
                StepPullDown(player);
                return;
            }

            StepStruggle(player);
        }

        private float FeetOverOniFloor(OniController oni)
        {
            return Rig.Controller.PhysicalPosition.y - (oni.PhysicalPosition.y - oni.Body.Height * 0.5f);
        }

        private void StepPullDown(PlayerRig player)
        {
            player.Controller.EmitNoise(0.5f);
            SetPull(transform.InverseTransformDirection(PullDirection) * PlayerCameraBob.PullDrift);
            if (FeetOverOniFloor(GrabbedBy) <= RigidCharacter.MaxStep && player.Controller.IsGrounded)
            {
                IsPullingDown = false;
                GrabbedBy.HoldWanted = Vector3.zero;
                PullDirection = FlatToward(GrabbedBy);
                holdOffset = -PullDirection * HoldDistanceTo(GrabbedBy, -PullDirection);
                player.Controller.Jolt(1f, 0.7f, 8f);
                GrayboxAudio.Instance?.PlayLand();
                return;
            }

            if (Time.time >= pullDownUntil)
            {
                OniController oni = GrabbedBy;
                Clear();
                oni.ApplyStun(GetUpStunSeconds);
                grabImmuneUntil = Time.time + GrabImmuneSeconds;
                return;
            }

            GrabbedBy.HoldWanted = PullDirection * PullDownSpeed;
        }

        private void StepStruggle(PlayerRig player)
        {
            PlayerController controller = player.Controller;
            Stamina pool = player.Stamina.EnsurePool();
            PlayerInputFrame frame = controller.CurrentFrame;
            Vector3 push = transform.right * frame.MoveX + transform.forward * frame.MoveY;
            if (push.sqrMagnitude > 1f)
            {
                push.Normalize();
            }

            Vector3 away = -FlatToward(GrabbedBy);
            var input = new StruggleInput
            {
                DeltaTime = Time.deltaTime,
                Push = new Planar(push.x, push.z),
                // Playtest 2026-10-29: draining the pool mid-struggle starved the push, so a chased player never got free.
                // The struggle still costs its stamina, but the push runs on what the body had when grabbed.
                Sprint = (frame.Sprint || frame.LeanRight || frame.Jump) && staminaAtGrab > 0f,
                PushForce = Effort.DriveForce(controller.Body.DriveForce, effortAtGrab),
                AwayFromOni = new Planar(away.x, away.z),
                OniAgainstObstacle = OniAgainstObstacle(GrabbedBy, away)
            };
            OniBraced = input.OniAgainstObstacle;

            pool.Drain(Struggle.Step(in input));
            controller.EmitNoise(0.5f);
            if (Struggle.IsDragTell && !dragTellCued)
            {
                dragTellCued = true;
                GrabbedBy.Hunched = true;
                if (GrayboxAudio.Instance != null)
                {
                    GrayboxAudio.Instance.PlayDragTell(player.Id, PlayerCount());
                }

                Pad()?.Rumble(0.5f, 0.3f, 0.2f);
                // The growl is a fright: the view jolts (no slow-down needed, the body is already held).
                controller.Scare(1f);
            }

            if (Struggle.IsDragging)
            {
                Drag(player);
            }
            else
            {
                GrabbedBy.HoldWanted = Vector3.zero;
                PullDirection = FlatToward(GrabbedBy);
            }

            // As the player wins the view swings from the oni's pull to a lean away from it (spec 5.1: direction on the camera).
            float lean = Mathf.Max(-EscapeLean, 1f - (1f + EscapeLean) * Struggle.Progress);
            if (Struggle.IsDragTell)
            {
                // The tell yanks the view toward the oni as it bends to haul.
                lean *= TellTug;
            }

            SetPull(transform.InverseTransformDirection(PullDirection) * (PlayerCameraBob.PullDrift * lean));
            MarkLooseMoment(player);
            MarkEffort(player);

            if (Struggle.Phase == GrabPhase.Escaped)
            {
                Escape();
            }
            else if (Struggle.Phase == GrabPhase.KnockedDown)
            {
                KnockDown(player);
            }
            else if (Struggle.Phase == GrabPhase.Flung)
            {
                Fling(player);
            }
        }

        /// <summary>A teammate's shove landed on the oni holding this player.</summary>
        public void OnShoved(PlayerRig shover, float progress)
        {
            if (!IsHolding)
            {
                return;
            }

            Struggle.Shove(progress);
            if (GrayboxAudio.Instance != null)
            {
                GrayboxAudio.Instance.PlayShoveThud();
            }

            Pad()?.Rumble(0.4f, 0.4f, 0.15f);
        }

        /// <summary>
        /// Moves the pair toward the centre of the oni's own next room. Whichever of the two is ahead on the way leads and
        /// feels the walls; the other follows what the leader really moved, so nobody is dragged through a wall.
        /// </summary>
        private void Drag(PlayerRig player)
        {
            OniController oni = GrabbedBy;
            if (!dragStarted)
            {
                dragStarted = true;
                oni.Hunched = false;
                dragRoom = oni.DragRoom();
                if (dragRoom != null)
                {
                    DragTarget = dragRoom.Center;
                }
            }

            // Playtest 2026-10-29: throwing at once when there was nowhere to drag left 0.5 s to struggle. Now the oni
            // holds in place instead (nowhere to go, spikes up ahead, or arrived) and throws only when its time is up.
            if (dragRoom != null && dragRoom.Hazard != null && dragRoom.Hazard.IsActive)
            {
                dragRoom = null;
            }

            Vector3 toTarget = DragTarget - oni.transform.position;
            toTarget.y = 0f;
            float remaining = toTarget.magnitude;
            if (dragRoom == null || remaining < 0.3f)
            {
                dragRoom = null;
                oni.HoldWanted = Vector3.zero;
                return;
            }

            // The oni walks toward its next room; the grip drags the player along. What the pair really covers (the slower of
            // the two, since walls and the player's own legs hold them back) is what the struggle counts.
            Vector3 direction = toTarget / remaining;
            oni.HoldWanted = direction * Tuning.DragSpeed;
            // Hauled along: the view is pulled the way the pair goes, not only toward the oni (the user's call, 2026-11-03).
            PullDirection = direction;
            Vector3 oniMoved = oni.transform.position - oniLast;
            Vector3 playerMoved = transform.position - playerLast;
            oniMoved.y = 0f;
            playerMoved.y = 0f;
            oniLast = oni.transform.position;
            playerLast = transform.position;
            Struggle.Travelled(Mathf.Min(oniMoved.magnitude, playerMoved.magnitude));

            // The feet scuff as the body is hauled: a jolt and a scrape at each stride of what the player really covered.
            dragStepLeft -= playerMoved.magnitude;
            if (dragStepLeft <= 0f)
            {
                dragStepLeft += DragStepMetres;
                DragSteps++;
                player.Controller.Jolt(0.45f, 0.22f, 3f);
                GrayboxAudio.Instance?.PlayDragScrape(player.Id, PlayerCount());
                Pad()?.Rumble(0.3f, 0.1f, 0.12f);
            }
        }

        /// <summary>Stumbling steps of the current or last drag, for tests.</summary>
        public int DragSteps { get; private set; }

        /// <summary>
        /// The drag ends in a throw: a hit, and the body really thrown (<see cref="FlingRules.ThrowSpeed"/>, away from the oni on top
        /// of the drag's speed), landing on the floor and lying there (<see cref="FlingRules.DownSeconds"/>), rising (<see cref="FlingRules.RiseSeconds"/>), then unsteady
        /// (the user's call, 2026-11-03). Still no dropped item, no injury, no knockdown judge, and the oni is not stunned.
        /// </summary>
        private void Fling(PlayerRig player)
        {
            OniController thrower = GrabbedBy;
            PlayerHealth health = player.Health;
            // The throw costs the oni its footing: no touch at all (not even a graze) until the player has got up and had
            // FlingRecoverSeconds on its feet (the same head start as before the body fell down; without it the oni standing by took
            // the player again the moment it stood).
            GrabbedBy.WatchFor(player, FlingRules.DownSeconds + FlingRules.RiseSeconds + FlingRecoverSeconds);
            DamageEvent blow = DamageEvent.FromContact(DamageTier.Hit, grabMomentum, "oni", GrabbedBy.DamageTuning);
            if (tutorialGrab)
            {
                blow.Amount = Mathf.Min(blow.Amount / 2, health.CurrentHealth - 1);
            }

            health.Apply(blow);
            GrayboxGame.Instance?.Stats.AddFling();
            LastFlung = true;
            bool alive = player.IsActive;
            Vector3 away = thrower != null ? -FlatToward(thrower) : Vector3.zero;
            Clear();
            if (alive)
            {
                grabImmuneUntil = Time.time + GrabImmuneSeconds;
                player.Controller.EmitNoise(0.5f);
                // Thrown: the arms push the body off through their reach; the engine carries it (walls and props take their share).
                LastThrowSpeed = thrower != null ? FlingRules.ThrowSpeed(thrower.Body, player.Controller.Body) : 0f;
                if (player.Controller.Rigid != null && away.sqrMagnitude > 1e-4f)
                {
                    player.Controller.Rigid.AddForce(away.normalized * LastThrowSpeed, ForceMode.VelocityChange);
                    // Swung round by the throw, it goes down face first the way it flies (the fall clip falls forward; there is no
                    // fall backwards and rise from the back yet), so the face lands away from the oni.
                    player.Controller.FaceToward(away);
                }

                player.Controller.Jolt(1f, 1.0f, 9f);
                if (GrayboxAudio.Instance != null)
                {
                    GrayboxAudio.Instance.PlayKnockdown(player.Id, PlayerCount());
                }

                Pad()?.Rumble(0.8f, 0.6f, 0.35f);
                IsKnockedDown = true;
                getUpAt = Time.time + FlingRules.DownSeconds;
                landAt = Time.time + FlingRules.FallGroundSeconds / FlingRules.FallPlayback;
                wobbleAfterGetUp = true;
                thrownDown = true;
                IsRising = false;
                player.Controller.PostureState.Set(Posture.Slide);
                player.Controller.GetComponent<PlayerCameraBob>()?.Daze(FlingRules.DownSeconds + FlingRules.RiseSeconds + FlungWobbleSeconds);
            }
        }

        /// <summary>The oni's grip going loose is the timing cue: a creak in the ears and a pulse in the pad, once per cycle.</summary>
        private void MarkLooseMoment(PlayerRig player)
        {
            bool loose = Struggle.IsLoose;
            if (loose && !wasLoose)
            {
                LooseCues++;
                // Each heave of the grip shakes the view: the struggle is felt, not only heard.
                player.Controller.Jolt(0.8f, 0.35f, 4f);
                if (GrayboxAudio.Instance != null)
                {
                    GrayboxAudio.Instance.PlayGripStrain(player.Id, PlayerCount());
                }

                Pad()?.Rumble(0.25f, 0.7f, 0.18f);
            }

            wasLoose = loose;
        }

        /// <summary>
        /// Pushing that gains ground is heard: a strained breath every <see cref="EffortCueSeconds"/>, louder as escape nears.
        /// Silence means the push gets nothing (wrong way, or too weak against the grip). No on-screen prompt.
        /// </summary>
        private void MarkEffort(PlayerRig player)
        {
            if (Struggle.ProgressRate <= 0f || Time.time < nextEffortCueAt)
            {
                return;
            }

            nextEffortCueAt = Time.time + EffortCueSeconds;
            EffortCues++;
            if (GrayboxAudio.Instance != null)
            {
                GrayboxAudio.Instance.PlayStruggleEffort(player.Id, PlayerCount(), 0.25f + 0.6f * Struggle.Progress);
            }

            Pad()?.Rumble(0.15f + 0.35f * Struggle.Progress, 0.1f, 0.1f);
        }

        private static int PlayerCount() => GrayboxGame.Instance != null ? GrayboxGame.Instance.Players.Count : 1;

        private PadSlotInput Pad() => Rig != null && Rig.Controller != null ? Rig.Controller.InputSource as PadSlotInput : null;

        private void SetPull(Vector3 local)
        {
            if (bob == null)
            {
                bob = GetComponent<PlayerCameraBob>();
            }

            if (bob != null)
            {
                bob.ExternalPull = local;
                // Held: a steady tremor, harder while the grip is tight; none once free or down.
                bob.HeldTremor = IsHolding && Struggle != null ? 0.45f + 0.55f * (1f - Struggle.Progress) : 0f;
            }
        }

        private void Escape(bool byItem = false)
        {
            GrayboxGame.Instance?.Stats.AddEscape(byItem, Style);
            PlayerRig player = Rig;
            OniController oni = GrabbedBy;
            if (player != null && player.IsActive)
            {
                player.Stamina.EnsurePool().Drain(Struggle.RemainingMinimumCost);
            }

            Clear();
            grabImmuneUntil = Time.time + GrabImmuneSeconds;
            if (oni != null)
            {
                oni.ApplyStun(GetUpStunSeconds);
                oni.NoteHeldEscaped();
            }
        }

        private void KnockDown(PlayerRig player)
        {
            GrayboxGame.Instance?.Stats.AddKnockdown();
            PlayerHealth health = player.Health;
            Stamina pool = player.Stamina.EnsurePool();
            KnockdownOutcome outcome = tutorialGrab
                ? KnockdownOutcome.GetUp
                : KnockdownRules.Judge(health.CurrentHealth, health.MaxHealth, staminaAtGrab, pool.Max);
            if (GrayboxAudio.Instance != null)
            {
                GrayboxAudio.Instance.PlayKnockdown(player.Id, PlayerCount());
            }

            Pad()?.Rumble(0.9f, 0.5f, 0.4f);
            // Slammed down: the hardest jolt.
            player.Controller.Jolt(1f, 0.9f, 9f);
            if (outcome != KnockdownOutcome.GetUp)
            {
                string reason = KnockdownRules.Describe(outcome);
                player.KeepBodyWhenOut = true;
                Clear();
                if (GrayboxGame.Instance != null)
                {
                    GrayboxGame.Instance.OnPlayerDown(player, reason);
                }

                return;
            }

            DamageTier tier = Struggle.KnockdownTier == DamageTier.Slam || WallBehind() ? DamageTier.Slam : DamageTier.Tackle;
            DamageEvent blow = DamageEvent.FromContact(tier, grabMomentum, KnockdownRules.Describe(KnockdownOutcome.TooHurt), GrabbedBy.DamageTuning);
            if (tutorialGrab)
            {
                // Half the damage, and never the last of the health: a lesson cannot end the run.
                blow.Amount = Mathf.Min(blow.Amount / 2, health.CurrentHealth - 1);
            }

            health.Apply(blow);
            if (!player.IsActive)
            {
                // The blow itself took the last HP: the normal down path has run with the reason as its source.
                Clear();
                return;
            }

            player.Stamina.ApplyInjury("oni");
            DropHeldItem(player);
            // Borne down, the body goes down as a thrown one does (the user, 2026-11-09: "被 Breaker 壓制時也改成臉朝下倒下，再用同一段
            // GettingUp2 爬起來"): turned away from the oni, face first ("Dying"), a moment lying, then the same rise ("GettingUp2"), so the
            // time down is the clips' (FlingRules.DownSeconds + RiseSeconds, about 4.8 s; it was 1.2 s on its back) and the legs are
            // unsteady after as after a throw. There is no throw: the body falls where it was held.
            Vector3 away = -FlatToward(GrabbedBy);
            if (away.sqrMagnitude > 1e-4f)
            {
                player.Controller.FaceToward(away);
            }

            IsKnockedDown = true;
            getUpAt = Time.time + FlingRules.DownSeconds;
            landAt = Time.time + FlingRules.FallGroundSeconds / FlingRules.FallPlayback;
            wobbleAfterGetUp = true;
            thrownDown = true;
            IsRising = false;
            player.Controller.PostureState.Set(Posture.Slide);
            player.Controller.GetComponent<PlayerCameraBob>()?.Daze(FlingRules.DownSeconds + FlingRules.RiseSeconds + FlungWobbleSeconds);
            // It lets go and walks around the body on its guard until the body has been up as long as the old stun lasted.
            GrabbedBy.WatchFor(player, FlingRules.DownSeconds + FlingRules.RiseSeconds + GetUpStunSeconds);
        }

        /// <summary>
        /// A heavy prop knocks the player flat: Tackle damage, down for <see cref="GetUpSeconds"/>. No oni is involved, so
        /// nobody is stunned, no item is dropped, no injury is added and the knockdown judge does not run.
        /// </summary>
        public void KnockDownByImpact(DamageEvent blow, Vector3 direction)
        {
            PlayerRig player = Rig;
            if (player == null || IsBusy || !player.IsActive)
            {
                return;
            }

            player.Health.Apply(blow);
            if (!player.IsActive)
            {
                return;
            }

            if (GrayboxAudio.Instance != null)
            {
                GrayboxAudio.Instance.PlayKnockdown(player.Id, PlayerCount());
            }

            Pad()?.Rumble(0.9f, 0.5f, 0.4f);
            player.Controller.Jolt(1f, 0.9f, 9f);
            player.Grip.Release();
            player.Controller.Climb.Cancel();
            GrabbedBy = null;
            Struggle = null;
            IsKnockedDown = true;
            getUpAt = Time.time + GetUpSeconds;
            player.Controller.PostureState.Set(Posture.Slide);
        }

        private void GetUp()
        {
            bool wobble = wobbleAfterGetUp;
            wobbleAfterGetUp = false;
            Clear();
            grabImmuneUntil = Time.time + GrabImmuneSeconds;
            Rig.Controller.PostureState.Set(Posture.Stand);
            if (wobble)
            {
                // Up from a throw: the legs are unsteady for a while.
                Rig.Controller.Stagger(FlungWobbleSeconds, FlungWobbleSpeed);
                unsteadyUntil = Time.time + FlungWobbleSeconds;
            }
        }

        /// <summary>
        /// The knock jars the tactical item in hand loose; key items stay in the pouch. It flies 2.5 m the way the blow
        /// went (clear of the pickup radius, so it is not simply collected again), shorter if a wall is in the way.
        /// </summary>
        private void DropHeldItem(PlayerRig player)
        {
            PickupType held = player.Inventory.Slot;
            if (held == PickupType.None || TacticalItemInfo.IsKeyItem(held))
            {
                return;
            }

            player.Inventory.Slot = PickupType.None;
            Vector3 blow = -PullDirection;
            blow.y = 0f;
            blow = blow.sqrMagnitude > 1e-6f ? blow.normalized : -transform.forward;
            Vector3 spot = DropSpot(blow);
            // It lies on the room it lands in, and goes where that room goes.
            Room room = GrayboxGame.Instance != null && GrayboxGame.Instance.Map != null ? GrayboxGame.Instance.Map.Nearest(spot) : null;
            GameObject maze = GameObject.Find("Maze");
            PickupItem pickup = PickupItem.Create(spot, held, room != null ? room.transform : (maze != null ? maze.transform : null));
            pickup.LockedUntil = Time.time + 1.0f;
        }

        private Vector3 DropSpot(Vector3 blow)
        {
            Vector3[] directions = { blow, Quaternion.Euler(0f, 90f, 0f) * blow, Quaternion.Euler(0f, -90f, 0f) * blow };
            float bestDistance = -1f;
            Vector3 best = blow;
            foreach (Vector3 direction in directions)
            {
                float distance = ClearDistance(direction);
                if (distance >= DropMinDistance)
                {
                    return transform.position + direction * distance;
                }

                if (distance > bestDistance)
                {
                    bestDistance = distance;
                    best = direction;
                }
            }

            return transform.position + best * Mathf.Max(0f, bestDistance);
        }

        private float ClearDistance(Vector3 direction)
        {
            Vector3 origin = transform.position + Vector3.up * 1.0f;
            int count = Physics.RaycastNonAlloc(origin, direction, behindHits, DropDistance, GrayboxLayers.Queries, QueryTriggerInteraction.Ignore);
            float nearest = DropDistance + 0.3f;
            for (int i = 0; i < count; i++)
            {
                if (IsScenery(behindHits[i].collider))
                {
                    nearest = Mathf.Min(nearest, behindHits[i].distance);
                }
            }

            return Mathf.Min(DropDistance, nearest - 0.3f);
        }

        private const float DropDistance = 2.5f;
        private const float DropMinDistance = 2.0f;

        /// <summary>
        /// The oni's hand on the player (D-061): a spring and damper between the two bodies that holds the player where the
        /// hand grabbed, the force limited by the oni's grip strength. Equal and opposite on the oni. The player's legs (and
        /// the oni's) push against it as they would against anything; when the legs win the player is pulled loose, which
        /// the struggle rules (GrabStruggle) still judge separately.
        /// </summary>
        private void FixedUpdate()
        {
            LastGripForce = 0f;
            OniController oni = GrabbedBy;
            PlayerController controller = Rig != null ? Rig.Controller : null;
            if (!IsBusy || oni == null || !oni.isActiveAndEnabled || controller == null || oni.Rigid == null || controller.Rigid == null
                || controller.Rigid.isKinematic || oni.Rigid.isKinematic)
            {
                return;
            }

            Rigidbody playerBody = controller.Rigid;
            Rigidbody oniBody = oni.Rigid;
            Vector3 target = oniBody.position + holdOffset;
            Vector3 error = target - playerBody.position;
            error.y = 0f;
            Vector3 relative = playerBody.linearVelocity - oniBody.linearVelocity;
            relative.y = 0f;
            Vector3 force = GripSpring.Force(error, relative, GripSpring.ReducedMass(oniBody.mass, playerBody.mass), GripSpring.Seconds,
                PushRules.GripLimit(oni.Body.Strength));
            playerBody.AddForce(force, ForceMode.Force);
            oniBody.AddForce(-force, ForceMode.Force);
            LastGripForce = force.magnitude;
        }

        private float HoldDistanceTo(OniController oni, Vector3 awayFromOni)
        {
            // The way the player stands from the oni, in the oni's own frame: the armour box reaches further at its corners.
            Vector3 local = oni.transform.InverseTransformDirection(awayFromOni);
            return GrabGeometry.HoldDistance(oni.Body, Rig.Controller.Body, local.x, local.z);
        }

        private const float LetGoDistance = 3.0f;

        /// <summary>A point on the floor under someone: the room it is on and its place in that room, with where it was in the world.</summary>
        private struct FloorAnchor
        {
            public RoomPlatform Platform;
            public Vector3 Local;
            public Vector3 World;

            /// <summary>Where the spot is now, carried by its room (still where it was on a floor that does not move).</summary>
            public Vector3 Carried => Platform == null ? World : Platform.ToWorld(Local);
        }

        private FloorAnchor mineAtGrab;
        private FloorAnchor theirsAtGrab;
        private float anchorsApartAtGrab;

        private static FloorAnchor AnchorUnder(RoomPlatform platform, Vector3 world)
        {
            return platform == null
                ? new FloorAnchor { World = world }
                : new FloorAnchor { Platform = platform, Local = platform.ToLocal(world), World = world };
        }

        /// <summary>
        /// The room the feet are on now: asked of the floor under them (a body put down this very frame has not had a physics step to find
        /// it, so the last floor it knew can be another room's); a body a hair above the floor, in a jump or just set down, is on the
        /// room it is in (the nearest middle); else the last floor it knew.
        /// </summary>
        private RoomPlatform PlatformUnder(RoomPlatform known, Rigidbody rigid, CapsuleCollider capsule, Vector3 position)
        {
            Physics.SyncTransforms();
            RigidCharacter.GroundVelocity(rigid, capsule, out RoomPlatform platform);
            if (platform != null)
            {
                return platform;
            }

            Room room = Rig != null && Rig.Map != null ? Rig.Map.Nearest(position) : null;
            return room != null && room.Platform != null ? room.Platform : known;
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        /// <summary>Notes the floor under each of the two now, to measure how far the rooms they stand on part from here on.</summary>
        private void NoteFloorsAtGrab(OniController oni)
        {
            PlayerController me = Rig.Controller;
            mineAtGrab = AnchorUnder(PlatformUnder(me.FloorPlatform, me.Rigid, me.Capsule, transform.position), transform.position);
            theirsAtGrab = AnchorUnder(PlatformUnder(oni.FloorPlatform, oni.Rigid, oni.Capsule, oni.transform.position), oni.transform.position);
            anchorsApartAtGrab = FlatDistance(theirsAtGrab.World, mineAtGrab.World);
        }

        /// <summary>
        /// The two stand on rooms that have moved apart since the grab (moving rooms): the oni's hand holds the player at the bent arm
        /// (<see cref="GrabGeometry.ReachBend"/> of its reach) and can straighten it to the whole reach, no more. Past that it lets
        /// go instead of dragging the player off their floor over the gap. The measure is how much farther apart the spots they stood
        /// on at the grab are now, each carried by its own room (turned, moved or come home to another place): two bodies on one
        /// room, however it turns, and two on still floors never trip it.
        /// </summary>
        private bool FloorsMovedApart(OniController oni)
        {
            float slack = oni.Body.ArmReach * (1f - GrabGeometry.ReachBend);
            return FloorStretch > slack;
        }

        /// <summary>How much farther apart than at the grab the spots the two stood on are now, each carried by its own room (m).</summary>
        public float FloorStretch => FlatDistance(theirsAtGrab.Carried, mineAtGrab.Carried) - anchorsApartAtGrab;

        /// <summary>The rooms the two stood on at the grab (for tests): the player's, then the oni's.</summary>
        public (RoomPlatform Mine, RoomPlatform Theirs) FloorsAtGrab => (mineAtGrab.Platform, theirsAtGrab.Platform);

        private float FlatDistanceTo(OniController oni)
        {
            Vector3 d = oni.transform.position - transform.position;
            d.y = 0f;
            return d.magnitude;
        }

        private Vector3 FlatToward(OniController oni)
        {
            Vector3 toOni = oni.transform.position - transform.position;
            toOni.y = 0f;
            return toOni.sqrMagnitude > 1e-6f ? toOni.normalized : transform.forward;
        }

        /// <summary>A wall, door, prop or spike floor behind the oni (away from the player) takes half its grip.</summary>
        private bool OniAgainstObstacle(OniController oni, Vector3 awayFromOni)
        {
            if (oni.CurrentRoom != null && oni.CurrentRoom.Hazard != null && oni.CurrentRoom.Hazard.IsActive && oni.Body.VulnerableToFloorSpikes)
            {
                return true;
            }

            // Behind the oni is the side away from the player: cast from the oni toward its own back.
            Vector3 origin = new Vector3(oni.transform.position.x, transform.position.y + 1.0f, oni.transform.position.z);
            int count = Physics.SphereCastNonAlloc(origin, 0.3f, -awayFromOni, behindHits, 0.6f, GrayboxLayers.Queries, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (IsScenery(behindHits[i].collider))
                {
                    return true;
                }
            }

            return false;
        }

        private bool WallBehind()
        {
            Vector3 behind = -PullDirection;
            Vector3 origin = transform.position + Vector3.up * 1.0f;
            int count = Physics.SphereCastNonAlloc(origin, 0.3f, behind, behindHits, 0.6f, GrayboxLayers.Queries, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (IsScenery(behindHits[i].collider))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsScenery(Collider collider)
        {
            return collider != null &&
                   collider.GetComponentInParent<PlayerRig>() == null &&
                   collider.GetComponentInParent<OniController>() == null;
        }
    }
}

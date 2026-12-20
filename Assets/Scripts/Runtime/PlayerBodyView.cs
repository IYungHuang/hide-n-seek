using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// A player's whole body: one rigged human (Mixamo skeleton, Humanoid) under the player, played by an Animator that only
    /// reads what the rules already say (speed, posture, slide, grab, knockdown), plus authored arm poses (baked bone rotations
    /// for the right arm or both arms) for the held item, the flashlight, the aim and the grab. Purely a look (D-039): no collider, and no rule ever reads a bone.
    ///
    /// Two looks share one skeleton. The owner's camera draws a headless torso on <see cref="GrayboxLayers.SelfBody"/> + id, so
    /// looking down shows chest, hands and feet and never the inside of a head; everyone else draws the whole person on the
    /// body-marker layer. The camera stays where the controller puts it; the body is hung under it, never the other way round.
    /// </summary>
    [DefaultExecutionOrder(150)]
    public sealed class PlayerBodyView : MonoBehaviour, ICharacterView
    {
        /// <summary>What the hands are doing; every mode but None puts the right hand somewhere on purpose.</summary>
        public enum HandMode { None, Hold, Flashlight, Aim, Push, Sprint, Carry, Lean, Drag, Climb, Inject, Kick, Pry, Gel }

        /// <summary>
        /// The twelve authored arm poses (<c>ArmPoses.fbx</c>). Push, Aim and their variants pose both arms, the others only the right.
        /// PushFar / PushPulled / AimStart are blend ends of Push and Aim (never the <see cref="Pose"/> itself); AimRelease is the throw.
        /// </summary>
        public enum ArmPose { None, Flashlight, Push, Syringe, Canister, Bar, Penknife, Card, Aim, PushFar, PushPulled, AimStart, AimRelease, Sprint, Sprint0, Sprint1, Sprint2, Sprint3, Sprint4, Sprint5, Sprint6, Sprint7, Carry, Lean, ClimbGrab, ClimbPress, Peek, InjectRaise, InjectStab, KickGuard, PryInsert, PryHeave, GelPress, GelPinch, GelPull }

        /// <summary>
        /// Sprint with empty hands pumps both fists up into the bottom of the view. The eight takes <c>sprint_0</c>..<c>sprint_7</c> are the
        /// arm pose at frame 1 + 2k of the 17-frame FastRun clip (a cycle of 16 frames), so take k is the stride phase
        /// <see cref="SprintPhase"/>(k) = (1 + 2k) / 16; <see cref="ArmPose.Sprint"/> itself has no take: it is sampled between neighbours.
        /// </summary>
        public const int SprintPoseCount = 8;

        public static float SprintPhase(int k) => (1f + 2f * k) / 16f;

        /// <summary>Sprint shows once the body is this fast (m/s) and stays until it falls below the exit speed.</summary>
        public const float SprintEnterSpeed = 5.0f;
        public const float SprintExitSpeed = 4.0f;

        /// <summary>
        /// How much of the hand's authored place in the view is kept against the walk sway of the animated torso (0 = hands ride the
        /// torso, 1 = hands nailed to the view). The rest of the sway shows in the hands.
        /// </summary>
        public const float HandPinWeight = 0.9f;

        private const float PulledSeconds = 0.3f;

        /// <summary>How fast the average of the torso's animation is followed (per second); the stride's sway is faster than this.</summary>
        private const float TorsoMeanRate = 1.5f;

        /// <summary>The head bone sits this far below the camera (metres): eyes are above the joint.</summary>
        private const float HeadBelowEye = 0.10f;

        /// <summary>The body hangs this far behind the camera, so the chest never fills the lens.</summary>
        private const float BackOffset = 0.14f;
        private const float SlideBackOffset = 0.5f;

        /// <summary>
        /// The body may sink this far to follow a camera lower than the clip's head (the controller's crouch is deeper than the
        /// mocap one); never up, so it never floats. Foot IK keeps the feet from going through the floor.
        /// </summary>
        private const float MaxDrop = 0.3f;
        private const float PoseMaxLift = 0.15f;

        /// <summary>How fast the head's height against the root is followed.</summary>
        private const float HeadFollowRate = 8f;

        /// <summary>The same for sideways and forward sway, which the clips swing by a hand's width every stride.</summary>
        private const float HeadSwayRate = 2.5f;
        private const float SlideSwayRate = 16f;

        /// <summary>With a pose up the hips are held at rest, so the head is followed almost at once: the drafts' eye-to-hand relation stays exact.</summary>
        private const float PoseSwayRate = 30f;

        /// <summary>
        /// Anything of the owner's body closer than this to the lens is not drawn (a shader hole, <c>HideNSeek/SurvivorBody</c>):
        /// the collar, a shoulder or the inside of the chest never fills the view. Others' copies are not clipped.
        /// </summary>
        public const float EyeClipRadius = 0.12f;

        public const float WideEyeClipRadius = 0.6f;

        /// <summary>The hole around the lens right now.</summary>
        public float ClipRadius { get; private set; } = EyeClipRadius;

        /// <summary>The arm poses fade in and out over this long (as the hand IK used to).</summary>
        private const float IkBlendSeconds = 0.2f;
        private const float PoseCrossFadeSeconds = 0.1f;
        private const float SnapSeconds = 0.2f;

        /// <summary>The approved arm drafts had the eye this far in front of the head bone (and 0.10 above it): while a pose is up the body hangs there.</summary>
        private const float PoseBackOffset = 0.17f;

        /// <summary>The torso follows the camera pitch up to this many degrees while an arm pose is active.</summary>
        public const float MaxAimPitch = 60f;

        private PlayerRig rig;
        private PlayerController controller;
        private Animator animator;
        private Transform hips;
        private Transform head;

        /// <summary>The face's forward and up in the head bone's frame (<see cref="FollowHeadWhileDown"/>).</summary>
        private Vector3 headForwardLocal = Vector3.forward;
        private Vector3 headUpLocal = Vector3.up;

        /// <summary>How much the eyes follow the head (0 the controller's camera, 1 the head's): up while thrown down and rising.</summary>
        public float HeadCameraWeight { get; private set; }

        /// <summary>Seconds the eyes take to go over to the head, and back.</summary>
        public const float HeadCameraFadeSeconds = 0.25f;

        /// <summary>The eye against the head bone (m, in the face's up and forward): about where the survivor's eyes are.</summary>
        public const float EyeAboveHead = 0.09f;
        public const float EyeAheadOfHead = 0.11f;
        private Quaternion facing = Quaternion.identity;
        private SkinnedMeshRenderer selfRenderer;
        private SkinnedMeshRenderer headRenderer;
        private SkinnedMeshRenderer othersRenderer;
        private SkinnedMeshRenderer armsRenderer;
        private SkinnedMeshRenderer armsOthersRenderer;
        private GameObject capeRoot;
        private SkinnedMeshRenderer capeSelfRenderer;
        private SkinnedMeshRenderer capeOthersRenderer;
        private SkinnedMeshRenderer capeShadowRenderer;
        private GameObject itemBox;
        private GameObject itemCylinder;
        private GameObject torch;
        private bool torchIsModel;
        private readonly System.Collections.Generic.Dictionary<PickupType, GameObject> models = new System.Collections.Generic.Dictionary<PickupType, GameObject>();
        private GameObject heldModel;
        private Transform modelHand;
        private int modelLayer;
        private PickupType shownItem = (PickupType)(-1);
        private ItemLook shownLook;

        // The right hand and its finger bones (index, middle, ring, little: proximal, intermediate, distal) the placeholders follow.
        private Transform rightHandBone;
        private readonly Transform[,] fistBones = new Transform[4, 3];
        private Transform[] spine = new Transform[0];
        private Transform neck;
        private Quaternion neckRestLocal = Quaternion.identity;
        private Quaternion headRestLocal = Quaternion.identity;
        private float standUpNeckWeight;
        private SurvivorHeadLook headLook;
        private PlayerLean leanComp;

        /// <summary>The wall-hug head turn (for tests).</summary>
        public SurvivorHeadLook HeadLook => headLook;
        private bool hugMirror;
        private float strafeBackBlend;
        private HumanBodyBones[] spineIds = new HumanBodyBones[0];

        // The baked arm poses: every arm / hand / finger bone, and for each pose the local rotation it takes (null = as animated).
        private sealed class ArmBone
        {
            public Transform Bone;
            public bool Left;
            public bool Torso;
            public Quaternion Animated;
            public Quaternion PassOne;
            public Quaternion Mean;
            public bool MeanSet;
            public readonly Quaternion?[] Rotation = new Quaternion?[PoseCount];
        }

        private const int PoseCount = 35;
        private readonly System.Collections.Generic.List<ArmBone> armBones = new System.Collections.Generic.List<ArmBone>();
        private ArmPose previousPose;
        private float stridePhase;
        private float leanBlend;

        /// <summary>Planar speed (m/s) from which the torso takes the clip's full forward lean while an arm pose is up.</summary>
        public const float FullLeanSpeed = 1f;
        private const float LeanBlendSeconds = 0.2f;

        /// <summary>How much of the animation's lean the torso has right now (0 = authored upright torso, 1 = the clip's).</summary>
        public float LeanBlend => leanBlend;
        private bool sprintOn;
        private bool pickingBefore;
        private float lastJumpTime = -999f;
        private float lastThrowTime = -999f;
        private float lastJamDoorTime = -999f;
        private int lastLadderTopOutCount;

        /// <summary>Picking a prop up off the floor: the body squats with the clip (its own trunk, no pose lift) and the eyes go down with the head.</summary>
        private bool Picking => (rig != null && rig.Grip != null && rig.Grip.IsLifting) || Climbing || Kicking || Gelling || Crawling || LadderClimbing || KneelWorking;

        private bool Crawling => animator != null && animator.isActiveAndEnabled
            && (animator.GetBool("Crawling")
                || animator.GetCurrentAnimatorStateInfo(0).IsName("CrawlStandUp")
                || animator.GetCurrentAnimatorStateInfo(0).IsName("CrawlBackStandUp")
                || (animator.IsInTransition(0)
                    && (animator.GetNextAnimatorStateInfo(0).IsName("CrawlStandUp")
                        || animator.GetNextAnimatorStateInfo(0).IsName("CrawlBackStandUp"))));

        private bool LadderClimbing => animator != null && animator.isActiveAndEnabled
            && (animator.GetBool("LadderClimbing") || animator.GetCurrentAnimatorStateInfo(0).IsName("LadderClimbTop"));

        private bool KneelWorking => (Time.time - lastJamDoorTime < 1.15f)
            || (ExitGate.Instance != null && ExitGate.Instance.IsActivelyLockpicking && ExitGate.Instance.ActiveLockpicker == rig);

        /// <summary>Pulling up onto a block: the clip's body on the capsule (its rise is the capsule's), the eyes with its head.</summary>
        private bool Climbing => controller != null && controller.Climb.IsClimbing;

        /// <summary>The leg is swinging at a cracked wall (<see cref="WallKick"/>): the body is the clip's, on its capsule, and the eyes follow its head like a pick-up.</summary>
        private bool Kicking => rig != null && rig.Kick != null && rig.Kick.IsKicking;

        /// <summary>
        /// Squatting to stick a breach gel on a cracked wall (<see cref="GelPlacer.IsSquatting"/>): the body is the clip <c>GelSquat</c> on its capsule (hips over the axis, the
        /// lower foot on the floor) and the eyes follow its head like a pick-up.
        /// </summary>
        private bool Gelling => rig != null && rig.Gel != null && rig.Gel.IsSquatting;

        /// <summary>
        /// The arms are up at the work (<see cref="HandMode.Gel"/>): from the last 0.25 s of the way down to the end of the rise, the takes <c>gel_press</c>, <c>gel_pinch</c> and
        /// <c>gel_pull</c> (tools/blender/gel_arm_poses.py), authored on the body of the squat clip's hold frame. Before that the hand keeps the gel as an item.
        /// </summary>
        private bool GelWorking => Gelling && GelPlaceRules.ArmsUp(rig.Gel.Seconds) > 0f;

        private bool IsGelPose => Pose == ArmPose.GelPress || Pose == ArmPose.GelPinch || Pose == ArmPose.GelPull;

        /// <summary>How far the arm takes have moved from <c>gel_press</c> to <c>gel_pinch</c> (0 to 1), by the placing's own clock.</summary>
        public float GelPinchBlend
        {
            get
            {
                if (rig == null || rig.Gel == null || !rig.Gel.IsSquatting)
                {
                    return 0f;
                }

                GelPlaceRules.Blends(rig.Gel.Seconds, out float pinch, out _);
                return pinch;
            }
        }

        /// <summary>How far on from <c>gel_pinch</c> to <c>gel_pull</c> (0 to 1): the ring drawn back.</summary>
        public float GelPullBlend
        {
            get
            {
                if (rig == null || rig.Gel == null || !rig.Gel.IsSquatting)
                {
                    return 0f;
                }

                GelPlaceRules.Blends(rig.Gel.Seconds, out _, out float pull);
                return pull;
            }
        }

        /// <summary>
        /// The crowbar is working in a crack (<see cref="WallKick.IsPrying"/>): both hands on the bar's shank, its chisel wedged in the wall, the body heaving the free end
        /// round the tip. The arms are the two authored takes <c>pry_insert</c> and <c>pry_heave</c> (tools/blender/pry_arm_poses.py), blended by <see cref="PryBlend"/>; the legs stand.
        /// A look only.
        /// </summary>
        private bool Prying => rig != null && rig.Kick != null && rig.Kick.IsPrying;

        /// <summary>
        /// Whether a kick takes both hands to the guard even when an item is held (the item is put away for the kick). False: the item stays in the
        /// right hand and only the left arm guards (the clip's). A look choice awaiting the user (shots: <c>BodyScreenshotTests.KickShots</c>); a test hook too.
        /// </summary>
        public static bool KickGuardOverItem = true;

        private int kickCycleSeen;
        private bool kickingBefore;

        /// <summary>The foot bones' height over the sole at the end of the climb clip (m; the clip's last frame stands on the edge).</summary>
        private const float ClimbAnkleHeight = 0.11f;

        /// <summary>
        /// How far the view dips toward the work while the hands are up (degrees, look only, eased by <see cref="GelPlaceRules.ArmsUp"/>): the kneeling lens is 0.28 m from the wall and
        /// the hands work 20 to 58 degrees under it, so the 60 degree hands view would have the ring and the left hand out of it. The player's own look still adds on top. 0 turns it off.
        /// </summary>
        public const float GelLookDownDegrees = 30f;

        /// <summary>How far the view turns to the right, toward the wall, while the hands are up (degrees, look only, with <see cref="GelLookDownDegrees"/>): the body kneels side-on, the work is on its right.</summary>
        public const float GelLookRightDegrees = 3f;

        private bool climbingBefore;
        private float crossFade = 1f;

        private CharacterPose pose;
        private bool knockedDownBefore;
        private bool heldBefore;
        private bool draggedForward = true;
        private float back = BackOffset;
        private MaterialPropertyBlock clipBlock;
        private Vector3 headFromRoot;
        private bool headPlaced;
        private float ankleHeight = 0.08f;

        private float rightWeight;
        private float bothWeight;
        private float snapLeft;
        private float pulled;
        private float aimCharge;
        private readonly Transform[] pinBones = new Transform[6];
        private readonly Vector3[] pinPosition = new Vector3[2];
        private readonly Quaternion[] pinRotation = new Quaternion[2];
        private Quaternion hipsAnimated;
        private readonly Quaternion[] spineAnimated = new Quaternion[3];

        /// <summary>How far the escape has pushed the arms out (0..1) and how far they are pulled in right now (0..1); look only.</summary>
        public float PushPulled => pulled;

        /// <summary>The wind-up of the aim (0 = just raised, 1 = fully drawn back).</summary>
        public float AimCharge => aimCharge;
        private int lastThrowCount;

        public Animator Animator => animator;
        public Transform Hips => hips;
        public Transform HeadBone => head;

        /// <summary>The headless torso only the owner's camera draws.</summary>
        public SkinnedMeshRenderer SelfRenderer => selfRenderer;

        /// <summary>Head and hair, drawn by everyone else.</summary>
        public SkinnedMeshRenderer HeadRenderer => headRenderer;

        /// <summary>The owner's forearms and hands: on the self body layer while they hang, on the hands layer while a hand mode is active.</summary>
        public SkinnedMeshRenderer ArmsRenderer => armsRenderer;

        /// <summary>The forearms and hands everyone else sees (teammate, spectate, map); null for a lone player.</summary>
        public SkinnedMeshRenderer ArmsOthersRenderer => armsOthersRenderer;

        /// <summary>True while the owner's forearms are drawn by the hands camera.</summary>
        public bool ArmsOnHandsLayer => armsRenderer != null && armsRenderer.gameObject.layer == GrayboxLayers.SelfHands + rig.Id;

        /// <summary>The torso copy everyone else draws (same mesh and skeleton as <see cref="SelfRenderer"/>); null for a lone player.</summary>
        public SkinnedMeshRenderer OthersBodyRenderer => othersRenderer;

        /// <summary>The owner's tactical short cape renderer (on <see cref="GrayboxLayers.SelfBody"/>); null if no cape asset is present.</summary>
        public SkinnedMeshRenderer CapeRenderer => capeSelfRenderer;

        /// <summary>The cape copy everyone else sees; null for a lone player or if no cape asset is present.</summary>
        public SkinnedMeshRenderer CapeOthersRenderer => capeOthersRenderer;

        /// <summary>Runtime post-Animator spring-bone solver driving the attached cape chains.</summary>
        public SpringBoneGroup CapeSpringBones { get; private set; }

        public bool ShowsItem => (itemBox != null && itemBox.activeSelf) || (itemCylinder != null && itemCylinder.activeSelf) || (heldModel != null && heldModel.activeSelf);
        public bool ShowsTorch => torch != null && torch.activeSelf;

        /// <summary>The placeholder in the hand (not the torch): box for cards, cylinder for the rest.</summary>
        public Renderer ItemRenderer
        {
            get
            {
                if (heldModel != null && heldModel.activeSelf)
                {
                    return heldModel.GetComponent<Renderer>();
                }

                if (itemBox != null && itemBox.activeSelf)
                {
                    return itemBox.GetComponent<Renderer>();
                }

                return itemCylinder != null ? itemCylinder.GetComponent<Renderer>() : null;
            }
        }

        private Transform torchHead;

        /// <summary>Where the held torch's light comes out: its head, +Z along the beam. Null before the hand's props are made.</summary>
        public Transform TorchHead => torchHead;

        public Renderer TorchRenderer => torch != null ? torch.GetComponent<Renderer>() : null;

        /// <summary>Where the torch beam points (out of the pinky side of the fist).</summary>
        public Vector3 TorchDirection => torch != null ? torch.transform.up : Vector3.forward;

        /// <summary>How the right hand is gripping right now.</summary>
        public GripKind Grip { get; private set; }

        /// <summary>The arm pose playing (or fading out); None once the arms are free again.</summary>
        public ArmPose Pose { get; private set; }
        public HandMode Mode { get; private set; }

        public Transform Bone(HumanBodyBones bone) => animator != null ? animator.GetBoneTransform(bone) : null;

        /// <summary>
        /// Hangs a copy of <paramref name="model"/> under the player. <paramref name="showToOthers"/> is whether anyone else will
        /// ever see this player (a lone player has no whole-body copy).
        /// </summary>
        public static PlayerBodyView Create(
            PlayerRig owner, GameObject model, RuntimeAnimatorController animatorController, Material material, bool showToOthers)
        {
            GameObject obj = Instantiate(model, owner.transform);
            obj.name = "PlayerBody";
            obj.transform.localPosition = Vector3.zero;
            obj.transform.localRotation = Quaternion.identity;
            PlayerBodyView view = obj.AddComponent<PlayerBodyView>();
            view.Build(owner, animatorController, material, showToOthers);
            return view;
        }

        private void Build(PlayerRig owner, RuntimeAnimatorController animatorController, Material material, bool showToOthers)
        {
            rig = owner;
            controller = owner.Controller;

            // The body is only drawn: nothing here may collide.
            foreach (Collider collider in GetComponentsInChildren<Collider>(true))
            {
                Destroy(collider);
            }

            animator = GetComponent<Animator>();
            if (animator == null)
            {
                animator = gameObject.AddComponent<Animator>();
            }

            animator.runtimeAnimatorController = animatorController;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.keepAnimatorStateOnDisable = true;

            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            neck = animator.GetBoneTransform(HumanBodyBones.Neck);
            head = animator.GetBoneTransform(HumanBodyBones.Head);
            if (neck != null)
            {
                neckRestLocal = neck.localRotation;
            }
            if (head != null)
            {
                headRestLocal = head.localRotation;
            }
            facing = DetectFacing();
            if (head != null)
            {
                // The face's forward and up against the head bone, in the pose the model stands in before the Animator first runs.
                Quaternion was = transform.localRotation;
                transform.localRotation = facing;
                Vector3 bodyForward = transform.parent != null ? transform.parent.forward : transform.forward;
                headForwardLocal = Quaternion.Inverse(head.rotation) * bodyForward;
                headUpLocal = Quaternion.Inverse(head.rotation) * Vector3.up;
                transform.localRotation = was;
            }
            System.Collections.Generic.List<Transform> chain = new System.Collections.Generic.List<Transform>();
            System.Collections.Generic.List<HumanBodyBones> chainIds = new System.Collections.Generic.List<HumanBodyBones>();
            foreach (HumanBodyBones id in new[] { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest })
            {
                Transform bone = animator.GetBoneTransform(id);
                if (bone != null && bone.parent != null)
                {
                    chain.Add(bone);
                    chainIds.Add(id);
                }
            }

            spine = chain.ToArray();
            headLook = new SurvivorHeadLook(animator, head, spine, headForwardLocal);
            leanComp = owner != null ? owner.GetComponent<PlayerLean>() : null;
            spineIds = chainIds.ToArray();
            LoadArmPoses();
            Transform ankle = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            if (ankle != null)
            {
                ankleHeight = Mathf.Max(0.02f, ankle.position.y - transform.position.y);
            }

            foreach (SkinnedMeshRenderer skinned in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (skinned.name == "Body")
                {
                    selfRenderer = skinned;
                }
                else if (skinned.name == "Body_Head")
                {
                    headRenderer = skinned;
                }
                else if (skinned.name == "Body_Arms")
                {
                    armsRenderer = skinned;
                }
            }

            if (selfRenderer == null || headRenderer == null || armsRenderer == null)
            {
                SkinnedMeshRenderer unified = GetComponentInChildren<SkinnedMeshRenderer>(true);
                if (unified == null)
                {
                    Debug.LogError("PlayerBodyView: the model needs meshes named Body, Body_Arms and Body_Head.");
                    return;
                }

                // Unified 4K Humanoid character (e.g. FemaleSurvivor_v1): render cleanly on othersLayer so P1/others see full 3rd-person body with shadows.
                selfRenderer = null;
                headRenderer = null;
                armsRenderer = null;
                armsOthersRenderer = null;
                othersRenderer = unified;
                if (material != null)
                {
                    othersRenderer.sharedMaterial = material;
                }
                othersRenderer.updateWhenOffscreen = true;
                othersRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                othersRenderer.receiveShadows = true;
                othersRenderer.enabled = showToOthers || owner.IsAiCompanion;

                if (CapeEnabled)
                {
                    AttachCape(showToOthers);
                }

                SetLayers(GrayboxLayers.SelfBody + owner.Id, GrayboxLayers.FirstBody + owner.Id);
                BuildItems();
                Parts = BodyParts.Attach(gameObject, PartRadii.Survivor);
                if (Parts != null)
                {
                    Parts.AfterSolve = UpdateHeld;
                    Parts.TurnUpperArms = false;
                }
                return;
            }

            if (showToOthers)
            {
                othersRenderer = CopyRenderer(selfRenderer, "Body_Others");
                armsOthersRenderer = CopyRenderer(armsRenderer, "Body_ArmsOthers");
            }

            if (material != null)
            {
                selfRenderer.sharedMaterial = material;
                headRenderer.sharedMaterial = material;
                armsRenderer.sharedMaterial = material;
                if (othersRenderer != null)
                {
                    othersRenderer.sharedMaterial = material;
                    armsOthersRenderer.sharedMaterial = material;
                }
            }

            foreach (SkinnedMeshRenderer skinned in new[] { selfRenderer, headRenderer, othersRenderer, armsRenderer, armsOthersRenderer })
            {
                if (skinned != null)
                {
                    skinned.updateWhenOffscreen = true;
                }
            }

            BuildShadowCopies();
            if (CapeEnabled)
            {
                AttachCape(showToOthers);
            }
            // Nobody sees a lone player's whole body, and the map must not show a floating head.
            headRenderer.enabled = showToOthers;
            // The owner's copy casts no shadow of its own (B-022 is not in scope); the whole body does for the others.
            selfRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            selfRenderer.receiveShadows = false;
            armsRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            armsRenderer.receiveShadows = false;

            SetLayers(GrayboxLayers.SelfBody + owner.Id, GrayboxLayers.FirstBody + owner.Id);
            BuildItems();
            // Limbs are pushed out of bodies and walls after this LateUpdate (BodyPartSolver); the held item then follows the hand.
            Parts = BodyParts.Attach(gameObject, PartRadii.Survivor);
            if (Parts != null)
            {
                Parts.AfterSolve = UpdateHeld;
                // The arms are solved to targets in this view (the pose's hand IK and the pull-back from walls, PullHandsBack): turning the
                // shoulder afterwards would carry the hand and what it holds off them. The thighs turn like everyone's.
                Parts.TurnUpperArms = false;
            }
        }

        /// <summary>The capsules of this body (D-060); null when the model has no humanoid rig.</summary>
        public BodyParts Parts { get; private set; }

        /// <summary>Opt-in switch for equipping the modular tactical cape on spawn (off by default until scheduled for character assignment).</summary>
        public static bool CapeEnabled;

        /// <summary>The owner's headless torso goes on <paramref name="selfLayer"/>; head, hair and the whole-body copy on <paramref name="othersLayer"/>.</summary>
        public void SetLayers(int selfLayer, int othersLayer)
        {
            if (selfRenderer != null)
            {
                selfRenderer.gameObject.layer = selfLayer;
            }

            if (headRenderer != null)
            {
                headRenderer.gameObject.layer = othersLayer;
            }

            if (othersRenderer != null)
            {
                othersRenderer.gameObject.layer = othersLayer;
            }

            if (armsRenderer != null)
            {
                armsRenderer.gameObject.layer = selfLayer;
            }

            foreach (SkinnedMeshRenderer shadow in shadowCopies)
            {
                shadow.gameObject.layer = selfLayer;
            }

            if (armsOthersRenderer != null)
            {
                armsOthersRenderer.gameObject.layer = GrayboxLayers.OthersArms + rig.Id;
            }

            if (capeSelfRenderer != null)
            {
                capeSelfRenderer.gameObject.layer = selfLayer;
            }

            if (capeShadowRenderer != null)
            {
                capeShadowRenderer.gameObject.layer = selfLayer;
            }

            if (capeOthersRenderer != null)
            {
                capeOthersRenderer.gameObject.layer = othersLayer;
            }
        }

        /// <summary>
        /// The body's shadow as its owner sees it: a whole body that only casts, on the owner's layer (an engine camera takes shadow casters
        /// through its own culling mask, so the others' copies, which this camera skips, cast nothing here; and the others' cameras skip this one).
        /// </summary>
        private void BuildShadowCopies()
        {
            foreach (SkinnedMeshRenderer source in new[] { selfRenderer, headRenderer, armsRenderer })
            {
                SkinnedMeshRenderer copy = CopyRenderer(source, "Shadow_" + source.name);
                copy.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
                copy.receiveShadows = false;
                copy.updateWhenOffscreen = true;
                shadowCopies.Add(copy);
            }
        }

        private readonly System.Collections.Generic.List<SkinnedMeshRenderer> shadowCopies = new System.Collections.Generic.List<SkinnedMeshRenderer>();

        /// <summary>The copies that only cast the body's shadow, for tests.</summary>
        public System.Collections.Generic.IReadOnlyList<SkinnedMeshRenderer> ShadowCopies => shadowCopies;

        private SkinnedMeshRenderer CopyRenderer(SkinnedMeshRenderer source, string copyName)
        {
            GameObject obj = new GameObject(copyName);
            obj.transform.SetParent(source.transform.parent, false);
            obj.transform.localPosition = source.transform.localPosition;
            obj.transform.localRotation = source.transform.localRotation;
            obj.transform.localScale = source.transform.localScale;
            SkinnedMeshRenderer copy = obj.AddComponent<SkinnedMeshRenderer>();
            copy.sharedMesh = source.sharedMesh;
            copy.bones = source.bones;
            copy.rootBone = source.rootBone;
            copy.localBounds = source.localBounds;
            copy.sharedMaterials = source.sharedMaterials;
            return copy;
        }

        /// <summary>Equips the modular tactical short cape on demand (or when <see cref="CapeEnabled"/> is true).</summary>
        public void AttachCape(bool showToOthers)
        {
            if (capeRoot != null)
            {
                return;
            }

            GameObject prefab = Resources.Load<GameObject>("Characters/SurvivorCape");
            if (prefab == null)
            {
                return;
            }

            Material capeMat = Resources.Load<Material>("Characters/Mat_SurvivorCape");
            Quaternion was = transform.localRotation;
            transform.localRotation = facing;

            capeRoot = Instantiate(prefab, transform.position, transform.rotation);
            capeRoot.name = "SurvivorCape";
            Transform anchor = animator.GetBoneTransform(HumanBodyBones.UpperChest)
                               ?? animator.GetBoneTransform(HumanBodyBones.Chest)
                               ?? animator.GetBoneTransform(HumanBodyBones.Spine);
            if (anchor != null)
            {
                capeRoot.transform.SetParent(anchor, true);
            }
            else
            {
                capeRoot.transform.SetParent(transform, true);
            }

            capeSelfRenderer = capeRoot.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (capeSelfRenderer != null)
            {
                if (capeMat != null)
                {
                    capeSelfRenderer.sharedMaterial = capeMat;
                }

                capeSelfRenderer.updateWhenOffscreen = true;
                capeSelfRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                capeSelfRenderer.receiveShadows = false;

                capeShadowRenderer = CopyRenderer(capeSelfRenderer, "Shadow_SurvivorCape");
                capeShadowRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
                capeShadowRenderer.receiveShadows = false;
                capeShadowRenderer.updateWhenOffscreen = true;

                if (showToOthers)
                {
                    capeOthersRenderer = CopyRenderer(capeSelfRenderer, "SurvivorCape_Others");
                    capeOthersRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    capeOthersRenderer.receiveShadows = true;
                    capeOthersRenderer.updateWhenOffscreen = true;
                }
            }

            CapeSpringBones = SpringBoneGroup.Attach(capeRoot, animator, rig != null ? rig.transform : transform);
            transform.localRotation = was;
            if (rig != null)
            {
                SetLayers(GrayboxLayers.SelfBody + rig.Id, GrayboxLayers.FirstBody + rig.Id);
            }
        }

        /// <summary>Turns the model so the way its toes point is the player's forward (the import's axes decide this, not us).</summary>
        private Quaternion DetectFacing()
        {
            Transform foot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            Transform toes = animator.GetBoneTransform(HumanBodyBones.LeftToes);
            if (foot == null || toes == null)
            {
                return Quaternion.identity;
            }

            Vector3 local = transform.InverseTransformDirection(toes.position - foot.position);
            local.y = 0f;
            if (local.sqrMagnitude < 1e-6f)
            {
                return Quaternion.identity;
            }

            float yaw = -Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
            return Quaternion.Euler(0f, Mathf.Round(yaw / 90f) * 90f, 0f);
        }

        private void BuildItems()
        {
            Transform hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (hand == null)
            {
                return;
            }

            rightHandBone = hand;
            HumanBodyBones[][] fingerIds =
            {
                new[] { HumanBodyBones.RightIndexProximal, HumanBodyBones.RightIndexIntermediate, HumanBodyBones.RightIndexDistal },
                new[] { HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightMiddleDistal },
                new[] { HumanBodyBones.RightRingProximal, HumanBodyBones.RightRingIntermediate, HumanBodyBones.RightRingDistal },
                new[] { HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate, HumanBodyBones.RightLittleDistal }
            };
            for (int f = 0; f < 4; f++)
            {
                for (int j = 0; j < 3; j++)
                {
                    fistBones[f, j] = animator.GetBoneTransform(fingerIds[f][j]);
                }
            }

            int layer = ViewmodelCamera.HandsLayerFor(rig.Id);
            itemBox = MakeProp(PrimitiveType.Cube, "HeldItem", hand, layer);
            itemCylinder = MakeProp(PrimitiveType.Cylinder, "HeldCylinder", hand, layer);
            modelHand = hand;
            modelLayer = layer;
            torch = MakeModel(ItemGrips.Model(PickupType.TacticalFlashlight), "HeldTorch", hand, layer);
            torchIsModel = torch != null;
            if (!torchIsModel)
            {
                torch = MakeProp(PrimitiveType.Cylinder, "HeldTorch", hand, layer);
            }

            MakeTorchHead();
        }

        /// <summary>
        /// The lamp's mount (B-037, the user's pick 2026-11-09: the light leaves the torch's head and follows the hand): a child of the held torch
        /// at the middle of the mesh's far end along +Y (the head, as every item model is made), turned so its +Z is the beam's way, a centimetre
        /// out so the lens does not sit inside its own end face. Only the transform; the Light is <see cref="TacticalFlashlight"/>'s.
        /// </summary>
        private void MakeTorchHead()
        {
            MeshFilter filter = torch.GetComponent<MeshFilter>();
            Bounds bounds = filter != null && filter.sharedMesh != null ? filter.sharedMesh.bounds : new Bounds(Vector3.zero, new Vector3(1f, 2f, 1f));
            GameObject head = new GameObject("TorchHead");
            head.transform.SetParent(torch.transform, false);
            head.transform.localPosition = new Vector3(bounds.center.x, bounds.max.y + (torchIsModel ? 0.01f : 0f), bounds.center.z);
            head.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            head.layer = torch.layer;
            torchHead = head.transform;
        }

        /// <summary>A held item's model from <c>Resources/Items</c>, or null when it has none.</summary>
        private static GameObject MakeModel(ItemModel? model, string propName, Transform hand, int layer)
        {
            Mesh mesh = model != null ? Resources.Load<Mesh>("Items/" + model.Value.Mesh) : null;
            Material material = model != null ? Resources.Load<Material>("Items/" + model.Value.Material) : null;
            if (mesh == null || material == null)
            {
                return null;
            }

            GameObject prop = new GameObject(propName);
            prop.transform.SetParent(hand, false);
            prop.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = prop.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            prop.layer = layer;
            prop.SetActive(false);
            return prop;
        }

        /// <summary>The model of an item in the hand, made the first time it is needed; null when it has none.</summary>
        private GameObject ModelOf(PickupType item)
        {
            if (item == PickupType.TacticalFlashlight || item == PickupType.None)
            {
                return null;
            }

            if (!models.TryGetValue(item, out GameObject model))
            {
                model = MakeModel(ItemGrips.Model(item), "Held" + item, modelHand, modelLayer);
                models[item] = model;
            }

            return model;
        }

        private void PlaceModel(Transform model, Vector3 center, Vector3 axis, Vector3 front)
        {
            // The model is the size it was made: only its turn in the hand is set. The front is in the hand's frame, read from the same bones.
            Vector3 y = (fistBones[1, 0].position - rightHandBone.position).normalized;
            Vector3 x = Vector3.ProjectOnPlane(fistBones[0, 0].position - fistBones[3, 0].position, y).normalized;
            model.SetPositionAndRotation(center, Quaternion.LookRotation(x * front.x + y * front.y + Vector3.Cross(y, x) * front.z, axis));
            SetWorldScale(model, Vector3.one);
        }

        private static GameObject MakeProp(PrimitiveType type, string propName, Transform hand, int layer)
        {
            Material material = new Material(Shader.Find("Standard")) { name = propName + "Mat", color = new Color(0.45f, 0.46f, 0.48f) };
            GameObject prop = GameObject.CreatePrimitive(type);
            prop.name = propName;
            DestroyImmediate(prop.GetComponent<Collider>());
            prop.transform.SetParent(hand, false);
            Renderer renderer = prop.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            prop.layer = layer;
            prop.SetActive(false);
            return prop;
        }

        // ---- animation from the rules ----

        public void Apply(in CharacterPose newPose, float deltaTime)
        {
            pose = newPose;
            if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null)
            {
                return;
            }

            Vector3 vel = controller != null ? controller.PlanarVelocity : Vector3.zero;
            float speed = vel.magnitude;
            Transform bodyRef = rig != null ? rig.transform : transform;
            float localFwd = Vector3.Dot(vel, bodyRef.forward);
            float localRight = Vector3.Dot(vel, bodyRef.right);
            SurvivorLocomotion.Weights w = SurvivorLocomotion.Mix(localFwd, localRight);
            float rate = SurvivorLocomotion.PlaybackRate(localFwd, localRight);
            strafeBackBlend = Mathf.Clamp01(w.SideLeft + w.SideRight + w.WalkBack + w.RunBack);

            if (deltaTime > 0f)
            {
                animator.SetFloat("Speed", speed, 0.08f, deltaTime);
                animator.SetFloat(SurvivorLocomotion.WeightIdle, w.Idle, 0.08f, deltaTime);
                animator.SetFloat(SurvivorLocomotion.WeightWalk, w.Walk, 0.08f, deltaTime);
                animator.SetFloat(SurvivorLocomotion.WeightRun, w.Run, 0.08f, deltaTime);
                animator.SetFloat(SurvivorLocomotion.WeightFastRun, w.FastRun, 0.08f, deltaTime);
                animator.SetFloat(SurvivorLocomotion.WeightWalkBack, w.WalkBack, 0.08f, deltaTime);
                animator.SetFloat(SurvivorLocomotion.WeightRunBack, w.RunBack, 0.08f, deltaTime);
                animator.SetFloat(SurvivorLocomotion.WeightSideRight, w.SideRight, 0.08f, deltaTime);
                animator.SetFloat(SurvivorLocomotion.WeightSideLeft, w.SideLeft, 0.08f, deltaTime);
                animator.SetFloat(SurvivorLocomotion.LocoRateParam, rate, 0.08f, deltaTime);
            }
            else
            {
                animator.SetFloat("Speed", speed);
                animator.SetFloat(SurvivorLocomotion.WeightIdle, w.Idle);
                animator.SetFloat(SurvivorLocomotion.WeightWalk, w.Walk);
                animator.SetFloat(SurvivorLocomotion.WeightRun, w.Run);
                animator.SetFloat(SurvivorLocomotion.WeightFastRun, w.FastRun);
                animator.SetFloat(SurvivorLocomotion.WeightWalkBack, w.WalkBack);
                animator.SetFloat(SurvivorLocomotion.WeightRunBack, w.RunBack);
                animator.SetFloat(SurvivorLocomotion.WeightSideRight, w.SideRight);
                animator.SetFloat(SurvivorLocomotion.WeightSideLeft, w.SideLeft);
                animator.SetFloat(SurvivorLocomotion.LocoRateParam, rate);
            }

            animator.SetBool("Crouched", pose.Posture == Posture.Crouch);
            animator.SetBool("Sliding", controller != null && controller.IsSliding);
            animator.SetBool("Airborne", controller != null && controller.IsAirborne);
            if (controller != null && controller.LastJumpTime > lastJumpTime)
            {
                lastJumpTime = controller.LastJumpTime;
                bool runningJump = controller.PlanarVelocity.magnitude >= 2.0f;
                animator.SetTrigger(runningJump ? "RunningJump" : "Jump");
            }

            float throwTime = rig != null ? Mathf.Max(rig.LastThrowTime, rig.ThrowAim != null ? rig.ThrowAim.LastThrowTime : -999f) : -999f;
            if (throwTime > lastThrowTime)
            {
                lastThrowTime = throwTime;
                if (animator.layerCount > 1)
                {
                    animator.Play("Throw", 1, 0f);
                    animator.Update(0f);
                }
                else
                {
                    animator.SetTrigger("Throw");
                }
            }

            if (rig != null && rig.LastJamDoorTime > lastJamDoorTime)
            {
                lastJamDoorTime = rig.LastJamDoorTime;
                animator.SetTrigger("JamDoor");
            }

            bool lockpicking = ExitGate.Instance != null && ExitGate.Instance.IsActivelyLockpicking && ExitGate.Instance.ActiveLockpicker == rig;
            animator.SetBool("Lockpicking", lockpicking);

            // Back to the wall (WallShimmy, a right-going clip; the left-going shuffle is its mirror). The clip's rate follows the body's real speed.
            PlayerWallHug hug = controller != null ? controller.WallHug : null;
            bool hugging = hug != null && hug.Active;
            if (hugging && hug.Moving)
            {
                hugMirror = hug.LateralSpeed < 0f;
            }

            animator.SetBool("WallHug", hugging);
            animator.SetBool("HugMoving", hugging && hug.Moving);
            animator.SetBool("HugMirror", hugging && hugMirror);
            animator.SetFloat("HugRate", hugging && hug.Moving ? Mathf.Max(0.1f, WallHugRules.ClipRate(hug.LateralSpeed)) : 1f);

            PlayerGrab grab = rig != null ? rig.Grab : null;
            bool held = grab != null && grab.HandOn;
            animator.SetBool("Held", held);
            if (held && !heldBefore)
            {
                animator.SetTrigger("Grabbed");
            }

            heldBefore = held;
            UpdateDragged(grab, held);
            bool down = grab != null && grab.IsKnockedDown;
            bool thrown = grab != null && grab.IsThrownDown;
            if (down && !knockedDownBefore)
            {
                animator.SetTrigger(thrown ? "Flung" : "KnockedDown");
            }

            knockedDownBefore = down;
            animator.SetBool("Rising", grab != null && grab.IsRising);
            animator.SetBool("Unsteady", grab != null && grab.IsUnsteady);
            bool picking = rig != null && rig.Grip != null && rig.Grip.IsLifting;
            if (picking && !pickingBefore)
            {
                animator.SetTrigger("PickUp");
            }

            pickingBefore = picking;
            bool climbing = Climbing;
            if (climbing && !climbingBefore)
            {
                animator.CrossFadeInFixedTime("Climb", 0.08f, 0, controller.Climb.EntrySeconds);
            }

            climbingBefore = climbing;
            UpdateKick();
            UpdateGel();
            bool dragging = rig != null && rig.Grip != null && rig.Grip.Mode == GripMode.Drag;
            animator.SetBool("Dragging", dragging);
            animator.SetBool("Plunging", Plunging || afterlife == Afterlife.Falling);
            if (Plunging && !plungeCued)
            {
                animator.SetTrigger("PlungeBegan");
            }

            plungeCued = Plunging;
            float back = controller != null && rig != null ? -Vector3.Dot(controller.PlanarVelocity, rig.transform.forward) : 0f;
            animator.SetFloat("DragRate", dragging ? Mathf.Max(0f, back) / PullClipSpeed : 1f);
            // Leaning on a prop to shove it (the arms box out for it, or gripped to push): the legs push too. Not a door: a leaf is
            // light and the body walks on through it.
            bool pushing = Mode == HandMode.Lean && rig != null && controller != null
                && ((controller.Hands != null && controller.Hands.IsOut && !controller.Hands.IsOutForDoor) || (rig.Grip != null && rig.Grip.Mode == GripMode.Push));
            // Faster than the push's steps can go at a walking cadence the body walks with its hands on it (a light crate shoved along).
            pushing &= -back <= PushMaxSpeed;
            animator.SetBool("Pushing", pushing);
            animator.SetFloat("PushRate", pushing ? PushRate(-back) : 1f);

            // Module A: Ladder climb & Vent crawl Animator wiring (parameters pre-authored on Survivor.controller)
            PlayerLadder playerLadder = controller != null ? controller.Ladder : null;
            bool onLadder = playerLadder != null && playerLadder.IsOnLadder;
            animator.SetBool("LadderClimbing", onLadder && !playerLadder.IsClimbingTop);
            animator.SetFloat("LadderRate", onLadder ? playerLadder.ClimbRate : 0f);
            if (playerLadder != null && playerLadder.TopOutCount > lastLadderTopOutCount)
            {
                lastLadderTopOutCount = playerLadder.TopOutCount;
                animator.SetTrigger("LadderTopOut");
            }

            PlayerVentCrawl playerVent = controller != null ? controller.VentCrawl : null;
            bool ventCrawling = playerVent != null && playerVent.IsCrawling;
            animator.SetBool("Crawling", ventCrawling);
            animator.SetBool("CrawlFast", ventCrawling && playerVent.IsMovingFast);
            animator.SetBool("CrawlBack", ventCrawling && playerVent.IsMovingBackward);
            animator.SetFloat("CrawlRate", ventCrawling ? (playerVent.CrawlRate > 0.01f ? playerVent.CrawlRate : 0.06f) : 1f);
        }

        /// <summary>The dragged loop's own speed (m/s): the walk it is made from (1.704) at its 0.7 stride (survivor_held_clips.py).</summary>
        public const float DraggedClipSpeed = 1.19f;

        /// <summary>The fastest the dragged loop plays: past this the steps blur, and the feet skid under the body instead, as dragged feet do.</summary>
        public const float DraggedMaxRate = 1.35f;

        /// <summary>Below this speed a drag is not moving the body (nowhere to go, or a wall in the way): it struggles on the spot.</summary>
        public const float DraggedMinSpeed = 0.3f;

        // Which way the pair goes against where the body faces picks the clip; across it the last way stays, so a body taken sideways does not flicker.
        private void UpdateDragged(PlayerGrab grab, bool held)
        {
            float speed = controller != null ? controller.PlanarVelocity.magnitude : 0f;
            bool moving = held && grab.Struggle.IsDragging && speed >= DraggedMinSpeed;
            if (moving)
            {
                float along = Vector3.Dot(controller.PlanarVelocity, rig.transform.forward) / speed;
                if (Mathf.Abs(along) > 0.3f)
                {
                    draggedForward = along > 0f;
                }
            }

            animator.SetBool("DraggedForward", moving && draggedForward);
            animator.SetBool("DraggedBack", moving && !draggedForward);
            animator.SetFloat("DraggedRate", Mathf.Min(DraggedMaxRate, speed / DraggedClipSpeed));
        }

        /// <summary>
        /// The grab has ended the run: the body stays and sinks to its knees and down (<see cref="PlayerRig"/> keeps it shown), until the
        /// round is reset (<see cref="ClearCollapse"/>).
        /// </summary>
        public void PlayCollapse()
        {
            if (animator != null && animator.runtimeAnimatorController != null)
            {
                animator.CrossFadeInFixedTime("HeldCollapse", 0.15f, 0);
            }
        }

        public void ClearCollapse()
        {
            if (animator != null && animator.runtimeAnimatorController != null)
            {
                animator.Play("Locomotion", 0, 0f);
            }

            heldBefore = false;
            afterlife = Afterlife.None;
            lyingOn = null;
        }

        private enum Afterlife { None, Lying, Falling }

        private Afterlife afterlife;

        /// <summary>
        /// Below the floor the body is hidden this far down (m): the fog (exp2, density 0.012) has taken about 96 % of it there, so it is gone into the dark before it goes.
        /// Falling in vacuum down to here: at 150 m about 54 m/s, with no drag (a stated look, no rule reads it).
        /// </summary>
        public const float FallGoneBelow = 150f;

        private Vector3 fallVelocity;
        private Quaternion afterlifeTurn;

        /// <summary>The room a dead body lies in, and where in it: rooms move, a body on the floor goes with its floor.</summary>
        private Room lyingOn;

        private Vector3 lyingAt;

        /// <summary>Out over the abyss: past the line the rules stop caring, but a teammate still sees the body go on down, with the fall's own speed.</summary>
        public void KeepFalling(Vector3 velocity)
        {
            afterlife = Afterlife.Falling;
            fallVelocity = velocity;
            afterlifeTurn = transform.rotation;
        }

        /// <summary>
        /// Dead on the floor with a teammate to see it: the body falls where it stood and lies there until the round is reset. It has no collider: nobody trips on it.
        /// One already down lies down at once.
        /// </summary>
        public void DieOnFloor(bool alreadyDown)
        {
            afterlife = Afterlife.Lying;
            if (animator != null && animator.runtimeAnimatorController != null)
            {
                animator.CrossFade("DieOnFloor", 0.2f, 0, alreadyDown ? 0.99f : 0f);
            }

            transform.position = new Vector3(transform.position.x, rig.transform.position.y, transform.position.z);
            lyingOn = rig.Map != null ? rig.Map.Nearest(rig.transform.position) : null;
            if (lyingOn != null)
            {
                lyingAt = lyingOn.transform.InverseTransformPoint(transform.position);
                afterlifeTurn = Quaternion.Inverse(lyingOn.transform.rotation) * transform.rotation;
            }
        }

        private void UpdateAfterlife(float dt)
        {
            if (afterlife == Afterlife.Falling)
            {
                fallVelocity += Physics.gravity * dt;
                transform.position += fallVelocity * dt;
                transform.rotation = afterlifeTurn;
                if (transform.position.y < -FallGoneBelow && rig.Body != null)
                {
                    rig.Body.SetActive(false);
                }
            }
            else if (lyingOn != null)
            {
                transform.position = lyingOn.transform.TransformPoint(lyingAt);
                transform.rotation = lyingOn.transform.rotation * afterlifeTurn;
            }
        }

        /// <summary>
        /// The body hangs under the camera's height, on the player's own spot: the head bone sits at the lens height (a little
        /// behind it), feet on the floor. Sideways lean and head bob are the camera's alone, so the body never slides off the
        /// capsule; and how the clip moves the head against the root is smoothed, so a stride does not drag the feet around.
        /// </summary>
        private void LateUpdate()
        {
            if (rig == null || rig.Camera == null || head == null)
            {
                return;
            }

            if (afterlife != Afterlife.None)
            {
                UpdateAfterlife(Time.deltaTime);
                UpdateHeld();
                return;
            }

            transform.localRotation = facing;
            ReadStridePhase();
            Transform probeHand = null;
            Transform probeChest = null;
            if (ProbeSprintPhase)
            {
                probeHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
                probeChest = animator.GetBoneTransform(HumanBodyBones.Chest) ?? animator.GetBoneTransform(HumanBodyBones.Spine);
                ProbeAnimatedHandForward = Vector3.Dot(probeHand.position - probeChest.position, rig.transform.forward);
            }

            // Pass one: the arms posed on a torso at rest. That fixes where the head sits against the lens and where the hands are
            // in the view (the authored drafts); pass two below lets the torso move with the animation.
            SnapshotAnimated();
            ApplyArmPose(true);
            ApplyAimOffset();
            if (probeHand != null)
            {
                ProbePosedHandForward = Vector3.Dot(probeHand.position - probeChest.position, rig.transform.forward);
            }

            Transform floor = rig.transform;
            float dt = Time.deltaTime;
            // In a slide the bent knee rises toward the lens: hang the body further back so the view clears it and looks down the shins to the boots.
            back = Mathf.MoveTowards(back, controller != null && controller.IsSliding ? SlideBackOffset : Mathf.Lerp(BackOffset, PoseBackOffset, PoseWeight), dt * 3f);
            float eyeHeight = rig.Camera.transform.localPosition.y;
            Transform cam = rig.Camera.transform;
            // Behind the eyes, which sit ahead of the body's axis (BodySpec.CameraAhead), so the torso is on the axis.
            float eyeAhead = rig.Camera.transform.localPosition.z;
            Vector3 desired = floor.position + Vector3.up * (eyeHeight - HeadBelowEye) + floor.forward * (eyeAhead - back);
            // With a pose up the head hangs where the approved drafts had it from the eye: 0.10 m below and 0.17 m behind it,
            // measured in the camera's own frame so the torso tilting with the pitch keeps the hands where they are in the view.
            // Measured from the lens before the sprint's eye drop (which follows this very head; see FollowSprintHead).
            // Prying the hands are not in the view but on the bar, which stands in the wall: the body hangs from the lens in the facing's own level frame, so looking up or down
            // does not carry the tip off the seam (the bar is where the body puts it, the view looks at it).
            Quaternion poseFrame = IsPryPose ? Quaternion.Euler(0f, cam.eulerAngles.y, 0f) : cam.rotation;
            Vector3 posed = cam.position + Vector3.up * eyeDrop + poseFrame * new Vector3(0f, -HeadBelowEye, -PoseBackOffset);
            // Squatting to pick something up the body is the clip's, under the standing eye: not hung from the lens (the eyes come
            // down to the head instead, FollowHeadWhileDown).
            // Carrying or leaning the hands are on the prop, not in the view: the body stays on its capsule (hung from the lens it moved
            // back as the player looked down, and a hand fell 4 cm inside the crate it could no longer reach the side of).
            // Held the clip bends the knees well below the eye: the feet stay on the floor and the eyes come down (FollowHeadWhileDown).
            bool onProp = Picking || Pose == ArmPose.Carry || Pose == ArmPose.Lean || Held;
            desired = Vector3.Lerp(desired, posed, onProp ? 0f : PoseWeight);

            // Where the animation holds the head against the body root, in the body's own frame.
            Vector3 headLocal = Quaternion.Inverse(transform.rotation) * (head.position - transform.position);
            if (headPlaced)
            {
                // Sideways and forward sway is averaged over a few strides; the height follows a posture change quickly.
                // The slide clip carries the head over a metre ahead of its root: follow it at once so the legs trail behind the lens.
                // The sprint is not pinned to the view: like any run it keeps the clip's sway (pinning the head sideways swings the
                // hips instead, and the feet then land crossed).
                float sway = controller != null && controller.IsSliding ? SlideSwayRate
                    : Pose == ArmPose.Sprint ? HeadSwayRate : Mathf.Lerp(HeadSwayRate, PoseSwayRate, PoseWeight);
                headFromRoot.x = Mathf.Lerp(headFromRoot.x, headLocal.x, 1f - Mathf.Exp(-sway * dt));
                headFromRoot.z = Mathf.Lerp(headFromRoot.z, headLocal.z, 1f - Mathf.Exp(-sway * dt));
                headFromRoot.y = Mathf.Lerp(headFromRoot.y, headLocal.y, 1f - Mathf.Exp(-Mathf.Lerp(HeadFollowRate, PoseSwayRate, PoseWeight) * dt));
            }
            else
            {
                headFromRoot = headLocal;
            }

            headPlaced = true;
            Vector3 offset = transform.rotation * headFromRoot;
            // Never lifted, except a little while a pose is up: tilting the torso with a steep look would otherwise pull the head off the lens.
            // Only standing still: on the move a lift leaves the feet treading air (the hands are pinned to the view anyway).
            float y = Mathf.Clamp(desired.y - offset.y, floor.position.y - MaxDrop, floor.position.y + (onProp ? 0f : PoseMaxLift * PoseWeight * (1f - leanBlend)));
            transform.position = new Vector3(desired.x - offset.x, y, desired.z - offset.z);

            if (PoseActive)
            {
                // Pass two: hips, spine and chest go back to the animation (the pitch offset still on top), the arms are posed again
                // and each posed hand is pulled most of the way back to where pass one had it in the view.
                CaptureHandTargets();
                Vector3 headAtLens = head.position;
                RestoreAnimatedTorso();
                ApplyArmPose(false);
                ApplyAimOffset();
                if (Pose == ArmPose.Sprint)
                {
                    // The sprint's deep lean tips the head well ahead of the lens, which would leave the eyes behind the head and
                    // the arms swinging past in front of them: slide the body back so the head stays where pass one had it (level
                    // only; the eyes come down to the head through FollowSprintHead).
                    // Averaged over a few strides like the head's place above: only the constant lean is taken out, the stride's sway stays.
                    Vector3 drift = headAtLens - head.position;
                    sprintDrift = sprintDriftSet ? Vector3.Lerp(sprintDrift, drift, 1f - Mathf.Exp(-HeadSwayRate * dt)) : drift;
                    sprintDriftSet = true;
                    transform.position += new Vector3(sprintDrift.x, 0f, sprintDrift.z);
                }

                SolveHands();
                long pullStart = System.Diagnostics.Stopwatch.GetTimestamp();
                PullHandsBack(dt);
                BodyPartSolver.PullBackTotalMilliseconds += (System.Diagnostics.Stopwatch.GetTimestamp() - pullStart) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            }
            else
            {
                handRetraction[0] = Mathf.MoveTowards(handRetraction[0], 0f, HandReturnSpeed * dt);
                handRetraction[1] = Mathf.MoveTowards(handRetraction[1], 0f, HandReturnSpeed * dt);
            }

            if (Pose != ArmPose.Sprint)
            {
                sprintDriftSet = false;
            }

            FollowSprintHead(cam, dt);
            FollowHeadWhileDown(cam, floor, dt);
            FollowLensWhilePlunging(cam, dt);
            if (Mode == HandMode.Drag)
            {
                SolveDragHands();
            }
            else if (Mode == HandMode.Climb || Held)
            {
                // The body and the eyes have only just gone to their places on the capsule: the hands go where the view has them from there.
                SolveHands();
                if (Held)
                {
                    PullHandsBack(dt);
                }
            }

            SolvePeekHand();
            SwitchArmsLayer();
            clipBlock ??= new MaterialPropertyBlock();
            if (selfRenderer != null)
            {
                selfRenderer.GetPropertyBlock(clipBlock);
                // The lens drops a metre in a tenth of a second at the start of a slide while the clip lowers the body more slowly:
                // until the head has come down to the lens, a wider hole keeps the inside of the chest out of the view.
                float headAbove = head.position.y - cam.position.y;
                ClipRadius = Mathf.Lerp(EyeClipRadius, WideEyeClipRadius, Mathf.Clamp01((headAbove - 0.1f) / 0.3f));
                clipBlock.SetFloat("_EyeClip", ClipRadius);
                clipBlock.SetVector("_EyePos", cam.position);
                selfRenderer.SetPropertyBlock(clipBlock);
            }
            if (capeSelfRenderer != null)
            {
                capeSelfRenderer.SetPropertyBlock(clipBlock);
            }
            if (armsRenderer != null)
            {
                if (!ArmsOnHandsLayer)
                {
                    armsRenderer.SetPropertyBlock(clipBlock);
                }
                else
                {
                    // Item poses keep the whole hand (the flashlight sits by the cheek); the sprint swing brings a sleeve past the lens.
                    clipBlock.SetFloat("_EyeClip", Pose == ArmPose.Sprint ? EyeClipRadius : 0f);
                    armsRenderer.SetPropertyBlock(clipBlock);
                }
            }

            bool isWallHugging = controller != null && controller.WallHug != null && controller.WallHug.Active;
            bool isDown = rig != null && rig.Grab != null && (rig.Grab.IsKnockedDown || rig.Grab.IsThrownDown);
            if (strafeBackBlend > 0.01f && !PoseActive && !isWallHugging && !Held && !isDown && !Picking)
            {
                Vector3 headFlat = Vector3.ProjectOnPlane(head.TransformDirection(headForwardLocal), Vector3.up);
                Vector3 viewFlat = Vector3.ProjectOnPlane(rig.transform.forward, Vector3.up);
                if (headFlat.sqrMagnitude > 1e-4f && viewFlat.sqrMagnitude > 1e-4f)
                {
                    float yawErr = Vector3.SignedAngle(headFlat.normalized, viewFlat.normalized, Vector3.up);
                    float w = strafeBackBlend;
                    if (spine.Length > 0)
                    {
                        Transform upper = spine[spine.Length - 1];
                        upper.rotation = Quaternion.AngleAxis(yawErr * w * 0.45f, Vector3.up) * upper.rotation;
                    }
                    if (neck != null)
                    {
                        neck.rotation = Quaternion.AngleAxis(yawErr * w * 0.25f, Vector3.up) * neck.rotation;
                    }
                    head.rotation = Quaternion.AngleAxis(yawErr * w * 0.30f, Vector3.up) * head.rotation;
                }
            }

            if (leanComp != null && Mathf.Abs(leanComp.Amount) > 0.001f && spine.Length > 0)
            {
                float stepDeg = (-leanComp.Amount * 22f) / spine.Length;
                Quaternion roll = Quaternion.AngleAxis(stepDeg, rig.transform.forward);
                for (int i = 0; i < spine.Length; i++)
                {
                    if (spine[i] != null)
                    {
                        spine[i].rotation = roll * spine[i].rotation;
                    }
                }
            }

            if (headLook != null && controller != null)
            {
                PlayerWallHug hugging = controller.WallHug;
                headLook.Apply(rig.transform.eulerAngles.y, hugging.Active ? hugging.LookOffset : 0f, hugging.Active, dt);
            }

            UpdateHeld();
        }

        // ---- arm poses ----

        private HandMode ReadMode()
        {
            if (rig == null || !rig.IsActive)
            {
                return HandMode.None;
            }

            // Falling the arms are the clip's, whatever they held.
            if (Plunging)
            {
                return HandMode.None;
            }

            // Pulling up takes both hands, whatever they held.
            if (Climbing)
            {
                return HandMode.Climb;
            }

            // Sticking a breach gel: the right fist round the tube at the wall, the left hand taking the ring.
            if (GelWorking)
            {
                return HandMode.Gel;
            }

            // Prying with the crowbar: both hands on the bar, the bar is the item.
            if (Prying)
            {
                return HandMode.Pry;
            }

            // Kicking a wall down: both fists up at the chest (or, with KickGuardOverItem off, only an empty hand guards: the item stays).
            if (Kicking && (KickGuardOverItem || rig.Inventory == null || rig.Inventory.Slot == PickupType.None))
            {
                return HandMode.Kick;
            }

            PlayerGrab grab = rig.Grab;
            if (grab != null && grab.IsHolding && grab.Struggle != null)
            {
                // Nothing shows until the hand lands. Taken from behind there is nothing ahead to push: the arms are the clip's, the hands up at the throat.
                return grab.FromBehind || !grab.HandOn ? HandMode.None : HandMode.Push;
            }

            ThrowAim aim = rig.ThrowAim;
            bool throwingClip = (aim == null || !aim.IsAiming) && (Time.time - lastThrowTime < 0.62f);
            bool jammingClip = Time.time - lastJamDoorTime < 1.15f;
            bool lockpickingClip = ExitGate.Instance != null && ExitGate.Instance.IsActivelyLockpicking && ExitGate.Instance.ActiveLockpicker == rig;
            bool jumpingClip = controller != null && (controller.IsAirborne || Time.time - lastJumpTime < 0.65f);
            if (throwingClip || jammingClip || lockpickingClip || jumpingClip || Crawling || LadderClimbing)
            {
                return HandMode.None;
            }

            if (aim.IsAiming || snapLeft > 0f)
            {
                return HandMode.Aim;
            }

            if (rig.IsInjecting)
            {
                return HandMode.Inject;
            }

            // A lifted prop is held in both hands, so the item on the belt does not show (the user's pick of the carry pose, 2026-11-03).
            if (rig.Grip.Mode == GripMode.Carry)
            {
                return HandMode.Carry;
            }

            // Dragging a prop: the whole body pulls (the "Pull Heavy Object" clip), the hands on the grip.
            if (rig.Grip.Mode == GripMode.Drag)
            {
                return HandMode.Drag;
            }

            // Leaning on a prop or a door: the push lands where the hands are (D-061), so the arms show it, item or not; the lean
            // pose (palms flat on the face, trunk forward 20 degrees; the user's pick of the draft, 2026-11-04).
            PickupType slot = rig.Inventory != null ? rig.Inventory.Slot : PickupType.None;
            // A door is shouldered open with the torch kept up: leaning both palms on the leaf put the torch away for 0.15 s at every push and
            // the lamp blinked off (2026-11-09). A prop is still pushed with both hands, torch or not.
            bool propPush = controller != null && controller.Hands != null && controller.Hands.IsOut && !controller.Hands.IsOutForDoor;
            if (controller != null && controller.IsPushingWithHands && !(slot == PickupType.TacticalFlashlight && !propPush))
            {
                return HandMode.Lean;
            }

            if (slot == PickupType.TacticalFlashlight)
            {
                return HandMode.Flashlight;
            }

            if (slot != PickupType.None)
            {
                return HandMode.Hold;
            }

            // Holding a prop to push it: the lean pose.
            if (rig.Grip.Mode != GripMode.None)
            {
                return HandMode.Lean;
            }

            return SprintShowing() ? HandMode.Sprint : HandMode.None;
        }

        /// <summary>Fast gait, actually moving fast, on two feet (not crouched, not sliding); with a little hysteresis on the speed.</summary>
        private bool SprintShowing()
        {
            if (controller == null || controller.CurrentGait != Gait.Sprint || controller.Posture != Posture.Stand || controller.IsSliding)
            {
                sprintOn = false;
                return false;
            }

            Transform bodyRef = rig != null ? rig.transform : transform;
            float localFwd = Vector3.Dot(controller.PlanarVelocity, bodyRef.forward);
            sprintOn = localFwd >= (sprintOn ? SprintExitSpeed : SprintEnterSpeed);
            return sprintOn;
        }

        /// <summary>The pose a hand mode plays: flashlight / push / aim by mode, a held item by its grip.</summary>
        public static ArmPose PoseFor(HandMode mode, GripKind grip, bool thrown = false)
        {
            switch (mode)
            {
                case HandMode.Push: return ArmPose.Push;
                case HandMode.Aim: return thrown ? ArmPose.AimRelease : ArmPose.Aim;
                case HandMode.Flashlight: return ArmPose.Flashlight;
                case HandMode.Sprint: return ArmPose.Sprint;
                case HandMode.Carry: return ArmPose.Carry;
                case HandMode.Lean: return ArmPose.Lean;
                case HandMode.Climb: return ArmPose.ClimbGrab;
                case HandMode.Kick: return ArmPose.KickGuard;
                case HandMode.Pry: return ArmPose.PryInsert;
                case HandMode.Gel: return ArmPose.GelPress;
                case HandMode.Inject: return ArmPose.InjectRaise;
                case HandMode.Hold:
                    switch (grip)
                    {
                        case GripKind.Reverse: return ArmPose.Flashlight;
                        case GripKind.Syringe: return ArmPose.Syringe;
                        case GripKind.Canister: return ArmPose.Canister;
                        case GripKind.Bar: return ArmPose.Bar;
                        case GripKind.Tool: return ArmPose.Penknife;
                        case GripKind.Card: return ArmPose.Card;
                    }

                    return ArmPose.None;
                default: return ArmPose.None;
            }
        }

        /// <summary>The Animator state (and take name suffix) of a pose; the same name in the right-arm and both-arms layers.</summary>
        public static string StateName(ArmPose pose) => pose.ToString().ToLowerInvariant();

        private void LoadArmPoses()
        {
            ArmPoseSet set = Resources.Load<ArmPoseSet>(ArmPoseSet.ResourceName);
            if (set == null)
            {
                Debug.LogWarning("PlayerBodyView: no ArmPoseSet asset (run Hide-N-Seek > Configure Survivor Assets); the arms keep the clip.");
                return;
            }

            var byName = new System.Collections.Generic.Dictionary<string, ArmBone>();
            Transform[] all = GetComponentsInChildren<Transform>(true);
            foreach (ArmPoseSet.Pose pose in set.Poses)
            {
                ArmPose kind;
                if (!System.Enum.TryParse(pose.Name.Replace("_", ""), true, out kind))
                {
                    continue;
                }

                foreach (ArmPoseSet.BoneRotation entry in pose.Bones)
                {
                    if (!byName.TryGetValue(entry.Bone, out ArmBone arm))
                    {
                        Transform found = System.Array.Find(all, t => t.name == entry.Bone);
                        if (found == null)
                        {
                            continue;
                        }

                        arm = new ArmBone { Bone = found, Left = entry.Bone.Contains("Left"), Torso = entry.Bone.Contains("Spine") || entry.Bone.EndsWith("Hips") };
                        byName[entry.Bone] = arm;
                        armBones.Add(arm);
                    }

                    arm.Rotation[(int)kind] = entry.Rotation;
                }
            }
        }

        /// <summary>
        /// Runs once a frame before the body is drawn: picks the pose from the hand mode and fades it in and out over 0.2 s. The
        /// right arm alone is posed for an item, both arms for the push and the aim; everything else keeps playing the body clips.
        /// </summary>
        private void Update()
        {
            if (rig == null || rig.Camera == null || animator == null)
            {
                return;
            }

            float dt = Time.deltaTime;
            ThrowAim aim = rig.ThrowAim;
            if (aim.ThrowCount != lastThrowCount)
            {
                lastThrowCount = aim.ThrowCount;
                snapLeft = SnapSeconds;
            }
            else if (snapLeft > 0f)
            {
                snapLeft -= dt;
            }

            Mode = ReadMode();
            float planarSpeed = controller != null ? controller.PlanarVelocity.magnitude : 0f;
            // Leaning the trunk keeps the pose's own angle, walking or not; held it is the clip's, leaning back from the hand.
            float leanWanted = Picking || Held || Plunging ? 1f : Mode == HandMode.Lean ? 0f : Mathf.Clamp01(planarSpeed / FullLeanSpeed);
            leanBlend = Mathf.MoveTowards(leanBlend, leanWanted, dt / LeanBlendSeconds);
            Grip = WantedGrip();
            ArmPose wanted = PoseFor(Mode, Grip, !aim.IsAiming);
            UpdatePoseDrivers(dt, aim);
            if (wanted != ArmPose.None && wanted != Pose)
            {
                // Arriving from nothing is a plain fade; from another pose, the two cross-fade.
                previousPose = PoseWeight > 0.01f ? Pose : wanted;
                crossFade = 0f;
            }

            if (wanted != ArmPose.None)
            {
                Pose = wanted;
            }

            if (crossFade < 1f)
            {
                crossFade = Mathf.MoveTowards(crossFade, 1f, dt / PoseCrossFadeSeconds);
            }

            bool active = wanted != ArmPose.None;
            bool peekWanted = rig.Peek != null && rig.Peek.IsPeeking;
            bool bothArms = wanted == ArmPose.InjectRaise || wanted == ArmPose.KickGuard || wanted == ArmPose.PryInsert || wanted == ArmPose.GelPress || wanted == ArmPose.ClimbGrab || wanted == ArmPose.Push || wanted == ArmPose.Aim || wanted == ArmPose.AimRelease || wanted == ArmPose.Sprint || wanted == ArmPose.Carry || wanted == ArmPose.Lean;
            float blend = dt > 0f ? dt / IkBlendSeconds : 1f;
            rightWeight = Mathf.MoveTowards(rightWeight, active && !bothArms ? 1f : 0f, blend);
            bothWeight = Mathf.MoveTowards(bothWeight, bothArms ? 1f : 0f, blend);
            // The left hand on the door; a two-arm pose has that arm already.
            peekWeight = Mathf.MoveTowards(peekWeight, peekWanted && !bothArms ? 1f : 0f, blend);
            if (!active && rightWeight <= 0f && bothWeight <= 0f)
            {
                Pose = ArmPose.None;
            }
        }

        /// <summary>
        /// The kick's own animation: the clip is one cycle (<see cref="CrackRules.KickSeconds"/>), cross-faded in when the leg starts to swing and
        /// anew at each cycle the rules start, so the blow (<see cref="CrackRules.KickHitSeconds"/> in) is where the boot is at the wall. Rule state only.
        /// </summary>
        private void UpdateKick()
        {
            bool kicking = Kicking;
            animator.SetBool("Kicking", kicking);
            int cycle = kicking ? rig.Kick.Cycle : 0;
            if (kicking && (!kickingBefore || cycle != kickCycleSeen))
            {
                animator.CrossFadeInFixedTime(CrackRules.KickClip, kickingBefore ? 0.05f : 0.1f, 0, 0f);
            }

            kickingBefore = kicking;
            kickCycleSeen = cycle;
        }

        /// <summary>The squat for a gel: cross-faded in when the placing's clock starts (the clip is its length, <see cref="CrackRules.GelClipSeconds"/>), back to walking when it ends.</summary>
        private void UpdateGel()
        {
            bool gelling = Gelling;
            animator.SetBool("Gelling", gelling);
            if (gelling && !gellingBefore)
            {
                animator.CrossFadeInFixedTime(CrackRules.GelClip, 0.1f, 0, 0f);
            }

            gellingBefore = gelling;
        }

        private bool gellingBefore;

        /// <summary>The look-only drivers of the push (how much the arms give) and the aim (how far the throw is drawn back).</summary>
        private void UpdatePoseDrivers(float dt, ThrowAim aim)
        {
            GrabStruggle struggle = rig.Grab != null ? rig.Grab.Struggle : null;
            if (Mode == HandMode.Push && struggle != null)
            {
                // Not gaining ground: the elbows collapse and the hands are pulled in; gaining: the arms go out.
                float want = struggle.ProgressRate <= 0f ? 1f : 0f;
                pulled = Mathf.MoveTowards(pulled, want, dt / PulledSeconds);
            }
            else
            {
                pulled = Mathf.MoveTowards(pulled, 0f, dt / PulledSeconds);
            }

            if (aim.IsAiming)
            {
                ThrowTuning tuning = ThrowAim.Tuning;
                aimCharge = Mathf.Clamp01((aim.HeldSeconds - tuning.TapSeconds) / tuning.ChargeSeconds);
            }
            else if (snapLeft <= 0f)
            {
                aimCharge = 0f;
            }
        }

        /// <summary>The local rotation a bone takes in a pose; the push and the aim are blends of their end takes.</summary>
        private Quaternion? Sample(ArmBone arm, ArmPose kind)
        {
            if (kind == ArmPose.Sprint)
            {
                // Cyclic between the two takes around the stride phase (take k sits at phase (1 + 2k) / 16, so they are 1/8 apart).
                float u = SprintPhase01(stridePhase) * SprintPoseCount - 0.5f;
                int k0 = Mathf.FloorToInt(u);
                float t = u - k0;
                Quaternion? a = arm.Rotation[(int)ArmPose.Sprint0 + ((k0 % SprintPoseCount) + SprintPoseCount) % SprintPoseCount];
                Quaternion? b = arm.Rotation[(int)ArmPose.Sprint0 + (((k0 + 1) % SprintPoseCount) + SprintPoseCount) % SprintPoseCount];
                if (a == null || b == null)
                {
                    return null;
                }

                return Quaternion.Slerp(a.Value, b.Value, t);
            }

            Quaternion? basis = arm.Rotation[(int)kind];
            if (basis == null)
            {
                return null;
            }

            Quaternion result = basis.Value;
            if (kind == ArmPose.Push)
            {
                GrabStruggle struggle = rig.Grab != null ? rig.Grab.Struggle : null;
                float progress = struggle != null ? Mathf.Clamp01(struggle.Progress) : 0f;
                Quaternion? far = arm.Rotation[(int)ArmPose.PushFar];
                if (far != null)
                {
                    result = Quaternion.Slerp(result, far.Value, progress);
                }

                Quaternion? pull = arm.Rotation[(int)ArmPose.PushPulled];
                if (pull != null)
                {
                    result = Quaternion.Slerp(result, pull.Value, pulled);
                }
            }
            else if (kind == ArmPose.ClimbGrab)
            {
                // The hands on the edge, then pressing down as the body goes over it (they leave the view).
                Quaternion? press = arm.Rotation[(int)ArmPose.ClimbPress];
                if (press != null && controller != null)
                {
                    PlayerClimb climb = controller.Climb;
                    float t = Mathf.InverseLerp(climb.EntrySeconds, ClimbRules.ClipSeconds, climb.ClipSeconds);
                    result = Quaternion.Slerp(result, press.Value, climb.IsClimbing ? t : 1f);
                }
            }
            else if (kind == ArmPose.PryInsert)
            {
                // The wedge, then the heave round the tip, then back for the next: PryBlend is 0 at the start of a cycle, 1 at the blow.
                Quaternion? heave = arm.Rotation[(int)ArmPose.PryHeave];
                if (heave != null)
                {
                    result = Quaternion.Slerp(result, heave.Value, PryBlend);
                }
            }
            else if (kind == ArmPose.GelPress)
            {
                // The tube on the point, then the ring taken (the gel is on the wall by now), then drawn back: the placing's own clock (GelPlaceRules).
                Quaternion? pinch = arm.Rotation[(int)ArmPose.GelPinch];
                if (pinch != null)
                {
                    result = Quaternion.Slerp(result, pinch.Value, GelPinchBlend);
                }

                Quaternion? pull = arm.Rotation[(int)ArmPose.GelPull];
                if (pull != null)
                {
                    result = Quaternion.Slerp(result, pull.Value, GelPullBlend);
                }
            }
            else if (kind == ArmPose.InjectRaise)
            {
                // Raised over the forearm, pressed down on it, and held for the rest of the time (PlayerRig.InjectProgress).
                Quaternion? stab = arm.Rotation[(int)ArmPose.InjectStab];
                if (stab != null)
                {
                    float t = Mathf.InverseLerp(InjectRaisedShare, InjectPressedShare, rig.InjectProgress);
                    result = Quaternion.Slerp(result, stab.Value, t * t);
                }
            }
            else if (kind == ArmPose.Aim)
            {
                Quaternion? start = arm.Rotation[(int)ArmPose.AimStart];
                if (start != null)
                {
                    result = Quaternion.Slerp(start.Value, result, aimCharge);
                }
            }

            return result;
        }

        /// <summary>
        /// Writes the pose onto the arm bones after the Animator has run (and before anything reads them). The first pass
        /// (<paramref name="torso"/>) also puts hips and spine at the rig's rest, which fixes where the hands are in the view;
        /// the second pass leaves the torso as animated and only poses the arms.
        /// </summary>
        private void ApplyArmPose(bool torso)
        {
            float rightBlend = Mathf.Clamp01(rightWeight + bothWeight);
            if (Pose == ArmPose.None || rightBlend <= 0f)
            {
                return;
            }

            foreach (ArmBone arm in armBones)
            {
                float weight = arm.Left ? bothWeight : rightBlend;
                // The gel's takes were authored on the squat clip's own trunk, which the game keeps: no torso bone of theirs is applied.
                if (weight <= 0f || (arm.Torso && !torso) || (arm.Torso && IsGelPose))
                {
                    continue;
                }

                Quaternion? to = Sample(arm, Pose);
                if (to == null)
                {
                    continue;
                }

                Quaternion target = to.Value;
                Quaternion? from = Sample(arm, previousPose);
                if (crossFade < 1f && from != null)
                {
                    target = Quaternion.Slerp(from.Value, target, crossFade);
                }

                arm.Bone.localRotation = Quaternion.Slerp(arm.Animated, target, weight);
                if (arm.Torso)
                {
                    arm.PassOne = arm.Bone.localRotation;
                }
            }
        }

        private static float SprintPhase01(float phase) => phase - Mathf.Floor(phase);

        /// <summary>The stride phase (0..1) the sprint fists follow: the fractional normalized time of the Animator's locomotion state.</summary>
        public float StridePhase => stridePhase;

        /// <summary>Test probe (off in play): the animated and the sprint-posed right hand, forward of the chest, metres, this frame.</summary>
        public static bool ProbeSprintPhase;
        public float ProbeAnimatedHandForward { get; private set; }
        public float ProbePosedHandForward { get; private set; }

        private float ReadStridePhase()
        {
            AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
            if (info.IsName("Locomotion"))
            {
                stridePhase = SprintPhase01(info.normalizedTime);
            }

            return stridePhase;
        }

        private bool IsPryPose => Pose == ArmPose.PryInsert || Pose == ArmPose.PryHeave;

        /// <summary>
        /// How far from the wedge to the heave the bar is (0 to 1): up to the blow at <see cref="CrackRules.PryHitSeconds"/> into the pry, back to the wedge by
        /// <see cref="CrackRules.PrySeconds"/>, each leg eased. Rule state only (<see cref="WallKick.PryPhase"/>), a look's timing.
        /// </summary>
        public float PryBlend
        {
            get
            {
                if (rig == null || rig.Kick == null || !rig.Kick.IsPrying)
                {
                    return 0f;
                }

                float t = rig.Kick.PryPhase * CrackRules.PrySeconds;
                float x = t < CrackRules.PryHitSeconds ? t / CrackRules.PryHitSeconds : 1f - (t - CrackRules.PryHitSeconds) / (CrackRules.PrySeconds - CrackRules.PryHitSeconds);
                x = Mathf.Clamp01(x);
                return x * x * (3f - 2f * x);
            }
        }

        private bool PoseActive => Pose != ArmPose.None && Mathf.Clamp01(rightWeight + bothWeight) > 0f;

        /// <summary>Remembers what the Animator did to the arms and the torso this frame.</summary>
        private void SnapshotAnimated()
        {
            float follow = 1f - Mathf.Exp(-TorsoMeanRate * Time.deltaTime);
            foreach (ArmBone arm in armBones)
            {
                arm.Animated = arm.Bone.localRotation;
                if (arm.Torso)
                {
                    // The clip's own average pose of this bone, followed slowly: what is left after taking it out is the sway.
                    arm.Mean = arm.MeanSet ? Quaternion.Slerp(arm.Mean, arm.Animated, follow) : arm.Animated;
                    arm.MeanSet = true;
                }
            }

            if (hips != null)
            {
                hipsAnimated = hips.localRotation;
            }

            for (int i = 0; i < spine.Length && i < spineAnimated.Length; i++)
            {
                spineAnimated[i] = spine[i].localRotation;
            }
        }

        /// <summary>Gives hips and spine back what the Animator did to them.</summary>
        private void RestoreAnimatedTorso()
        {
            if (hips != null)
            {
                hips.localRotation = hipsAnimated;
            }

            for (int i = 0; i < spine.Length && i < spineAnimated.Length; i++)
            {
                spine[i].localRotation = spineAnimated[i];
            }

            // The torso keeps the authored upright pose (pass one) on average, with the sway of the animation about its own average on top.
            // Carrying, not even the sway: both hands on a box hold the trunk still (the idle's twist took a shoulder 6.5 cm out of reach of the crate's side).
            float weight = (Pose == ArmPose.Carry && !Picking) || IsPryPose || IsGelPose ? 0f : Mathf.Clamp01(rightWeight + bothWeight);
            foreach (ArmBone arm in armBones)
            {
                if (arm.Torso)
                {
                    Quaternion sway = Quaternion.Inverse(arm.Mean) * arm.Animated;
                    Quaternion braced = arm.PassOne * Quaternion.Slerp(Quaternion.identity, sway, weight);
                    // Moving, the body leans with the clip (nobody runs bolt upright); braced in place (grab) or standing still it keeps the authored torso.
                    arm.Bone.localRotation = leanBlend > 0f ? Quaternion.Slerp(braced, arm.Animated, leanBlend) : braced;
                }
            }
        }

        /// <summary>Where each hand sits in the camera's frame right now (with the torso held at rest): the authored place in the view.</summary>
        private void CaptureHandTargets()
        {
            EnsurePinBones();

            Transform cam = rig.Camera.transform;
            for (int arm = 0; arm < 2; arm++)
            {
                Transform hand = pinBones[arm * 3 + 2];
                if (hand == null)
                {
                    continue;
                }

                // Measured from the head bone and put where the drafts had the head from the eye: the root is placed from the
                // animated torso, so the rest-torso head is not exactly there, but the hand's place against the head is.
                pinPosition[arm] = new Vector3(0f, -HeadBelowEye, -PoseBackOffset) + Quaternion.Inverse(cam.rotation) * (hand.position - head.position);
                pinRotation[arm] = Quaternion.Inverse(cam.rotation) * hand.rotation;

                // The carry's hands against the crate the draft was posed on (CarryPoseCrate in the body's frame).
                Quaternion body = transform.rotation;
                Vector3 crate = transform.position + body * CarryPoseCrate;
                carryPosition[arm] = Quaternion.Inverse(body) * (hand.position - crate);
                carryRotation[arm] = Quaternion.Inverse(body) * hand.rotation;
            }
        }

        /// <summary>
        /// Where the carry pose's crate is against the body's root (m: across, up, ahead): the centre of the 0.5 x 0.4 x 0.4 m crate
        /// the draft was authored on in FP_Body.blend (0.36 m ahead of the root at 1.05 m). The hands keep their place against it,
        /// laid onto wherever the carried prop really is.
        /// </summary>
        public static readonly Vector3 CarryPoseCrate = new Vector3(0f, 1.05f, 0.36f);

        /// <summary>For tests: how far each hand's place on the carried prop is beyond what the arm (shoulder to wrist) reaches, m (negative: in reach).</summary>
        public readonly float[] CarryShort = new float[2];

        /// <summary>How far below a prop's top the hands take it when picking it up (m): at its top edges, the deepest the squat's hands reach (0.08 m down was 8-9 cm out of reach).</summary>
        public const float GraspBelowTop = 0.02f;

        private readonly Vector3[] carryPosition = new Vector3[2];
        private readonly Quaternion[] carryRotation = { Quaternion.identity, Quaternion.identity };

        private bool pinsFound;
        private void EnsurePinBones()
        {
            if (pinsFound)
            {
                return;
            }

            pinsFound = true;
            HumanBodyBones[] ids =
            {
                HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
                HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand
            };
            for (int i = 0; i < ids.Length; i++)
            {
                pinBones[i] = animator.GetBoneTransform(ids[i]);
            }
        }

        /// <summary>Where the authored pose puts the right hand, in the camera's frame (valid while a pose is up); tests compare it with the real hand.</summary>
        public Vector3 RightHandTarget => pinPosition[0];

        /// <summary>The same for the left hand (posed only by the two-arm poses).</summary>
        public Vector3 LeftHandTarget => pinPosition[1];

        /// <summary>How far the eyes are lowered right now to follow the sprinting head (metres).</summary>
        public float EyeDrop => eyeDrop;

        /// <summary>
        /// A sprint crouches and leans the body well below the standing eye height: lower the eyes (look only, through
        /// <see cref="PlayerCameraBob.EyeDrop"/>) to where the head really is, so the view and the fists sit where the body's own
        /// eyes and chin are. Back up smoothly on any other gait.
        /// </summary>
        private void FollowSprintHead(Transform cam, float dt)
        {
            bool sprinting = controller != null && controller.CurrentGait == Gait.Sprint && controller.Posture == Posture.Stand
                && !controller.IsSliding && controller.PlanarVelocity.magnitude > 1f;
            float wanted = 0f;
            if (sprinting)
            {
                float lens = cam.position.y + eyeDrop;
                wanted = Mathf.Clamp(lens - HeadBelowEye - head.position.y, 0f, MaxEyeDrop);
            }

            eyeDrop = Mathf.Lerp(eyeDrop, wanted, 1f - Mathf.Exp(-EyeDropRate * dt));
            float handsBack = Pose == ArmPose.Sprint ? SprintHandsBack * bothWeight : 0f;
            if (viewmodel == null)
            {
                viewmodel = rig.Camera.GetComponentInChildren<ViewmodelCamera>();
            }

            if (viewmodel != null)
            {
                viewmodel.HandsBack = handsBack;
                viewmodel.HandsDown = Pose == ArmPose.Sprint ? SprintHandsDown * bothWeight : 0f;
            }
            if (bob == null)
            {
                bob = rig.GetComponent<PlayerCameraBob>();
            }

            if (bob != null)
            {
                bob.EyeDrop = eyeDrop;
            }
        }

        private float eyeDrop;
        private Vector3 sprintDrift;
        private bool sprintDriftSet;
        private PlayerCameraBob bob;
        private ViewmodelCamera viewmodel;

        /// <summary>How far back the hands camera draws the sprint fists from (metres), so the chin-high fists reach the view.</summary>
        public const float SprintHandsBack = 0.3f;

        /// <summary>How far below the eye the hands camera draws the sprint fists from (metres).</summary>
        public const float SprintHandsDown = 0.12f;
        private const float MaxEyeDrop = 0.3f;
        private const float EyeDropRate = 4f;

        /// <summary>
        /// The torso is animated again, so the hands moved with it: bring each posed hand back toward its authored place in the
        /// view by <see cref="HandPinWeight"/> (two-bone solve over upper arm and forearm, elbow kept on the authored side), and
        /// turn it to the authored rotation. The fingers are children of the hand and keep their pose.
        /// </summary>
        private void SolveHands()
        {
            // Sprint fists swing with the leaning chest as authored (pinned to the view they would reach out straight); the
            // owner sees them through the pulled-back hands camera instead (SprintHandsBack).
            if (Pose == ArmPose.Sprint || Pose == ArmPose.KickGuard || IsPryPose || IsGelPose)
            {
                return;
            }

            if (Pose == ArmPose.Carry)
            {
                SolveCarryHands();
                return;
            }

            if (Pose == ArmPose.Lean)
            {
                SolveLeanHands();
                return;
            }

            Transform cam = rig.Camera.transform;
            for (int arm = 0; arm < 2; arm++)
            {
                float fade = arm == 0 ? Mathf.Clamp01(rightWeight + bothWeight) : bothWeight;
                Transform upper = pinBones[arm * 3];
                Transform lower = pinBones[arm * 3 + 1];
                Transform hand = pinBones[arm * 3 + 2];
                if (fade <= 0f || upper == null || lower == null || hand == null)
                {
                    continue;
                }

                float pin = HandPinWeight;
                Vector3 raw = cam.InverseTransformPoint(hand.position) - pinPosition[arm];
                Vector3 wantedCam = pinPosition[arm] + (1f - pin) * raw;
                Vector3 target = Vector3.Lerp(hand.position, cam.TransformPoint(wantedCam), fade);
                Quaternion targetRotation = Quaternion.Slerp(hand.rotation, cam.rotation * pinRotation[arm], pin * fade);
                SolveTwoBone(upper, lower, hand, target);
                hand.rotation = targetRotation;
            }
        }

        /// <summary>
        /// Carrying, the hands stay on the prop: each goes to its place against the draft's crate (<see cref="CarryPoseCrate"/>),
        /// laid onto the held prop's centre of mass and turn, so the palms are on its sides however the body, the walk and the
        /// spring's sag move the two apart. Not pinned to the view: looking about does not move a carried box.
        /// </summary>
        private void SolveCarryHands()
        {
            PhysicalProp held = rig.Grip != null ? rig.Grip.Held : null;
            if (held == null || held.Body == null)
            {
                return;
            }

            Vector3 centre = held.Body.worldCenterOfMass;
            Quaternion turn = held.transform.rotation;
            // Picking it up off the floor the squat's hands take it by its sides' upper edges (the clip has them at about 0.44 m, a
            // crate's top) and slide down to the carry's place as it comes up; before they have it they reach for it.
            float reach = 1f, raised = 1f;
            if (rig.Grip.IsLifting)
            {
                reach = Mathf.Clamp01(rig.Grip.LiftSeconds / LiftRules.GraspSeconds);
                reach = reach * reach * (3f - 2f * reach);
                raised = LiftRules.Raised(rig.Grip.LiftSeconds);
            }

            float topEdge = held.transform.InverseTransformPoint(held.Body.worldCenterOfMass).y;
            topEdge = held.Spec.Height - topEdge - GraspBelowTop;
            for (int arm = 0; arm < 2; arm++)
            {
                Transform upper = pinBones[arm * 3];
                Transform lower = pinBones[arm * 3 + 1];
                Transform hand = pinBones[arm * 3 + 2];
                if (bothWeight <= 0f || upper == null || lower == null || hand == null)
                {
                    continue;
                }

                Vector3 local = carryPosition[arm];
                Vector3 grasp = new Vector3(local.x, topEdge, local.z);
                Vector3 onProp = centre + turn * Vector3.Lerp(grasp, local, raised);
                Vector3 target = Vector3.Lerp(hand.position, onProp, bothWeight * reach);
                CarryShort[arm] = (target - upper.position).magnitude - (Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, hand.position));
                Quaternion targetRotation = Quaternion.Slerp(hand.rotation, turn * carryRotation[arm], bothWeight);
                SolveTwoBone(upper, lower, hand, target);
                hand.rotation = targetRotation;
            }
        }

        /// <summary>How far the palm's skin is ahead of the hand bone in the lean draft (m): the bone sat 0.035 m off the wall.</summary>
        public const float PalmDepth = 0.035f;

        private static readonly RaycastHit[] leanHits = new RaycastHit[8];

        /// <summary>
        /// Leaning on something, each posed hand goes onto the face it pushes: from the hand's place in the pose a ray along the
        /// way the body faces finds the nearest face of a prop or a door leaf within reach (0.3 m behind to 0.4 m ahead of it), and
        /// the hand is laid there a palm's depth off it. Nothing there (a prop lower than the hands), the pose stays.
        /// </summary>
        private void SolvePeekHand()
        {
            if (Parts != null)
            {
                Parts.HeldDoor = peekWeight > 0f && rig.Peek != null ? rig.Peek.Current : null;
            }

            if (peekWeight <= 0f || rig.Peek == null)
            {
                gripLeaf = null;
                return;
            }

            EnsurePinBones();
            foreach (ArmBone arm in armBones)
            {
                Quaternion? posed = arm.Rotation[(int)ArmPose.Peek];
                if (arm.Left && !arm.Torso && posed != null)
                {
                    arm.Bone.localRotation = Quaternion.Slerp(arm.Bone.localRotation, posed.Value, peekWeight);
                }
            }

            Door door = rig.Peek.Current;
            Transform upper = pinBones[3];
            Transform lower = pinBones[4];
            Transform hand = pinBones[5];
            if (upper == null || lower == null || hand == null)
            {
                return;
            }

            // The hand stays where it was laid on the leaf however the body turns (the user's recording, 2026-11-07). A new place only
            // for a new door or when the arm can no longer reach the old one; letting go, it lifts off from where it was.
            HoldTrunkToTheDoor();
            float armLength = (lower.position - upper.position).magnitude + (hand.position - lower.position).magnitude;
            bool outOfReach = gripLeaf != null && (gripLeaf.TransformPoint(gripPoint) - upper.position).magnitude > armLength;
            if (door != null && (door != gripDoor || gripLeaf == null || outOfReach))
            {
                TakeGrip(door);
            }

            if (gripLeaf == null)
            {
                return;
            }

            gripShown = Vector3.MoveTowards(gripShown, gripPoint, PeekHandShiftSpeed * Time.deltaTime);
            Vector3 normal = gripLeaf.TransformDirection(gripNormal);
            Vector3 flat = new Vector3(normal.x, 0f, normal.z).normalized;
            SolveTwoBone(upper, lower, hand, Vector3.Lerp(hand.position, gripLeaf.TransformPoint(gripShown) + flat * PeekPalmDepth, peekWeight));

            // Square to the leaf, however the animated trunk has carried the arm: the palm (from its knuckles) goes flat on the face, the fingers
            // up and leaning a little toward the crack as in the draft. The knuckles are read after the solve, which moved the hand as a whole.
            Quaternion rotation = hand.rotation;
            Vector3 knuckles = animator.GetBoneTransform(HumanBodyBones.LeftMiddleProximal).position - hand.position;
            Vector3 across = animator.GetBoneTransform(HumanBodyBones.LeftIndexProximal).position - animator.GetBoneTransform(HumanBodyBones.LeftLittleProximal).position;
            Vector3 palm = Vector3.Cross(knuckles, across).normalized;
            if (Vector3.Dot(palm, flat) > 0f)
            {
                palm = -palm;
            }

            Quaternion square = Quaternion.LookRotation(-flat, gripLeaf.TransformDirection(gripFingers)) * Quaternion.Inverse(Quaternion.LookRotation(palm, knuckles));
            hand.rotation = Quaternion.Slerp(rotation, square * rotation, peekWeight);
        }

        /// <summary>
        /// With a hand on the door the head does the looking: the arm is all but straight, so a shoulder that turned with the view would pull the hand
        /// off the leaf. The trunk stays as it was when the hand went on, the head keeps the view, and a hand with an item goes back to its place in the view.
        /// </summary>
        private void HoldTrunkToTheDoor()
        {
            if (gripLeaf == null)
            {
                return;
            }

            Transform spine = animator.GetBoneTransform(HumanBodyBones.Spine);
            Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
            float away = Mathf.DeltaAngle(rig.transform.eulerAngles.y, gripYaw) * peekWeight;
            if (spine == null || head == null || Mathf.Abs(away) < 0.01f)
            {
                return;
            }

            Quaternion headWas = head.rotation;
            spine.rotation = Quaternion.AngleAxis(away, Vector3.up) * spine.rotation;
            head.rotation = headWas;
            if (rightWeight > 0f)
            {
                SolveHands();
            }
        }

        /// <summary>
        /// Finds the place for the hand: from where the draft has it (fixed from the lens, so it is the same in the view standing or crouched) a ray
        /// along the way the body faces, to the leaf. It is kept in the leaf's frame, so it swings with the leaf and not with the body. No leaf there, the old place stays.
        /// </summary>
        private void TakeGrip(Door door)
        {
            // On the same door the hand moves along with the trunk, which has not turned with the view.
            Quaternion facing = Quaternion.Euler(0f, door == gripDoor && gripLeaf != null ? gripYaw : rig.transform.eulerAngles.y, 0f);
            Vector3 forward = facing * Vector3.forward;
            Vector3 right = facing * Vector3.right;
            Vector3 from = rig.Camera.transform.position + right * -PeekHandAside + Vector3.up * -PeekHandBelow;
            int count = Physics.RaycastNonAlloc(from - forward * 0.3f, forward, leanHits, 1.2f, GrayboxLayers.Queries, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            RaycastHit face = default;
            for (int i = 0; i < count; i++)
            {
                Collider c = leanHits[i].collider;
                if (c != null && c.name.StartsWith("Leaf") && c.transform.IsChildOf(door.transform) && leanHits[i].distance < best)
                {
                    best = leanHits[i].distance;
                    face = leanHits[i];
                }
            }

            if (best == float.MaxValue)
            {
                return;
            }

            bool sameLeaf = gripLeaf == face.collider.transform;
            gripDoor = door;
            gripLeaf = face.collider.transform;
            gripPoint = gripLeaf.InverseTransformPoint(face.point);
            gripShown = sameLeaf ? gripShown : gripPoint;
            gripNormal = gripLeaf.InverseTransformDirection(face.normal);
            gripFingers = gripLeaf.InverseTransformDirection(Vector3.up + right * PeekFingerLean);
            gripYaw = facing.eulerAngles.y;
        }

        private Door gripDoor;
        private Transform gripLeaf;
        private Vector3 gripPoint;
        private Vector3 gripShown;
        private Vector3 gripNormal;
        private Vector3 gripFingers;
        private float gripYaw;

        /// <summary>How fast the hand moves to a new place on the same leaf (m/s).</summary>
        private const float PeekHandShiftSpeed = 1.5f;

        /// <summary>
        /// Holding a door ajar the left hand lies on the leaf (the take <c>peek</c>, the user's pick of the drafts, 2026-11-07, source
        /// <c>tools/blender/peek_arm_pose.py</c>; the right hand keeps its item): from the hand's place in the pose a ray along the way the
        /// body faces finds the leaf and the wrist goes <see cref="PeekPalmDepth"/> off its face, the hand turned square to it.
        /// </summary>
        private const float PeekPalmDepth = 0.022f;

        /// <summary>How far the fingers lean toward the crack, as the tangent of 25 degrees (the user's pick of the shots, 2026-11-07; straighter looked posed).</summary>
        private const float PeekFingerLean = 0.466f;

        /// <summary>The wrist in the draft, from the lens (m): to the left and below (the wrist at (0.17, 1.52), the lens at (0, 1.66)).</summary>
        private const float PeekHandAside = 0.17f;

        private const float PeekHandBelow = 0.14f;

        private float peekWeight;

        /// <summary>Of an injection's time (<see cref="PlayerRig.InjectSeconds"/>): raised until this share, pressed down by that one.</summary>
        private const float InjectRaisedShare = 0.3f;

        private const float InjectPressedShare = 0.45f;

        /// <summary>How far the left hand is laid on the door (0 to 1).</summary>
        public float PeekWeight => peekWeight;

        private void SolveLeanHands()
        {
            Vector3 forward = rig.transform.forward;
            forward.y = 0f;
            forward.Normalize();
            for (int arm = 0; arm < 2; arm++)
            {
                Transform upper = pinBones[arm * 3];
                Transform lower = pinBones[arm * 3 + 1];
                Transform hand = pinBones[arm * 3 + 2];
                if (bothWeight <= 0f || upper == null || lower == null || hand == null)
                {
                    continue;
                }

                Vector3 from = hand.position - forward * 0.3f;
                int count = Physics.RaycastNonAlloc(from, forward, leanHits, 0.7f, GrayboxLayers.Queries, QueryTriggerInteraction.Ignore);
                float best = float.MaxValue;
                RaycastHit face = default;
                for (int i = 0; i < count; i++)
                {
                    Collider c = leanHits[i].collider;
                    if (c == null || c.transform.IsChildOf(rig.transform) || c.GetComponentInParent<IPhysicalBody>() != null)
                    {
                        continue;
                    }

                    bool pushed = c.GetComponentInParent<PhysicalProp>() != null || c.name.StartsWith("Leaf");
                    if (pushed && leanHits[i].distance < best)
                    {
                        best = leanHits[i].distance;
                        face = leanHits[i];
                    }
                }

                if (best == float.MaxValue)
                {
                    continue;
                }

                Quaternion rotation = hand.rotation;
                Vector3 target = Vector3.Lerp(hand.position, face.point + face.normal * PalmDepth, bothWeight);
                SolveTwoBone(upper, lower, hand, target);
                hand.rotation = rotation;
            }
        }

        /// <summary>
        /// The clip's own speed (m/s back) of "Pull Heavy Object" (Unity's average root speed of the imported clip, logged by
        /// SurvivorImport): the drag plays at the body's real backward speed over this.
        /// </summary>
        public const float PullClipSpeed = 0.22f;

        /// <summary>
        /// The clip's own speed (m/s forward) of the Mixamo "Push" (<c>PushHeavy</c>): it is authored in place, so it is how fast a
        /// planted foot slides back under the hips (left 0.37 m and right 0.40 m in 20 frames at 30 fps, measured on the file in Blender).
        /// </summary>
        public const float PushClipSpeed = 0.57f;

        /// <summary>
        /// The fastest push the legs show with the push clip (m/s): where its steps reach the walk's cadence (the Mixamo "Walking", two
        /// steps in 31 frames, 1.94 steps/s; the push takes two in 51 frames, 1.18 steps/s at <see cref="PushClipSpeed"/>), about 0.94 m/s.
        /// </summary>
        /// <summary>
        /// Where in the push clip both feet are down (normalized time; frames 13 and 37 of 51, measured on the file in Blender: both
        /// ankles within 3 cm of their standing height). The state starts at the first, and a body all but stopped finishes its step
        /// to the next one and stands braced there (frozen wherever it stopped it stood on one leg, the other knee up).
        /// </summary>
        public static readonly float[] PushBothFeetDown = { 12f / 51f, 36f / 51f };

        /// <summary>Slower than this (m/s) the push's legs stand braced in a double stance.</summary>
        public const float PushStillSpeed = 0.05f;

        private float PushRate(float forward)
        {
            if (forward > PushStillSpeed)
            {
                return forward / PushClipSpeed;
            }

            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
            if (!state.IsName("Push") || animator.IsInTransition(0))
            {
                return 0f;
            }

            float phase = state.normalizedTime - Mathf.Floor(state.normalizedTime);
            foreach (float down in PushBothFeetDown)
            {
                if (Mathf.Abs(phase - down) < 0.02f)
                {
                    return 0f;
                }
            }

            // Finish the step at the clip's own pace.
            return 1f;
        }

        public const float PushMaxSpeed = PushClipSpeed * (2f / (31f / 30f)) / (2f / (51f / 30f));

        /// <summary>
        /// Dragging, the clip pulls with the whole body and the hands close on the grip point (the prop's point the hands took),
        /// a hand's width either side of it across the body.
        /// </summary>
        private void SolveDragHands()
        {
            EnsurePinBones();
            if (rig.Grip == null || rig.Grip.Held == null)
            {
                return;
            }

            Vector3 grip = rig.Grip.GripPoint;

            Vector3 right = rig.transform.right;
            for (int arm = 0; arm < 2; arm++)
            {
                Transform upper = pinBones[arm * 3];
                Transform lower = pinBones[arm * 3 + 1];
                Transform hand = pinBones[arm * 3 + 2];
                if (upper == null || lower == null || hand == null)
                {
                    continue;
                }

                Quaternion rotation = hand.rotation;
                Vector3 target = grip + right * (arm == 0 ? 0.08f : -0.08f);
                SolveTwoBone(upper, lower, hand, target);
                hand.rotation = rotation;
            }
        }

        // ---- hands that stop at things (D-060, spec 5.5) ----

        /// <summary>Tests switch this off to see where the authored pose puts the hands on its own.</summary>
        public static bool PullBackEnabled = true;

        /// <summary>How fast a pulled-back hand returns once nothing is in the way, metres per second; it goes back at once the moment something is.</summary>
        public const float HandReturnSpeed = 3f;

        private const int SweepSamples = 8;
        private const int SweepRefinements = 5;
        private readonly float[] handRetraction = new float[2];
        private static readonly RaycastHit[] sweepHits = new RaycastHit[16];

        /// <summary>How far arm 0 (right) or 1 (left) is held back from where the pose would put it, metres along the arm.</summary>
        public float HandRetraction(int arm) => handRetraction[arm];

        /// <summary>
        /// The pose pins each hand (and what it holds) out in front of the view, where a wall, a prop or another body may stand. From
        /// the shoulder to the farthest point of the hand and its item a sphere is swept as wide as the hand; if it touches something
        /// the hand's target is drawn back along the arm until the tip is <see cref="BodyPartSolver.ContactGap"/> clear and the two
        /// bones are solved again. It is recomputed from the pose every frame, so the hand cannot jitter between two targets; it
        /// goes back out smoothly. Runs after <see cref="SolveHands"/> and moves nothing but the arm; the held item follows the fingers.
        /// </summary>
        private void PullHandsBack(float dt)
        {
            for (int arm = 0; arm < 2; arm++)
            {
                float fade = arm == 0 ? Mathf.Clamp01(rightWeight + bothWeight) : bothWeight;
                Transform upper = pinBones[arm * 3];
                Transform lower = pinBones[arm * 3 + 1];
                Transform hand = pinBones[arm * 3 + 2];
                BodyPartShape handPart = Parts != null ? Parts.Find(BodyPartKind.Hand, 1 - arm) : null;
                bool ready = upper != null && lower != null && hand != null && handPart != null;
                // Each pass sweeps from the shoulder to where the hand and its item are now and draws the hand back what is in the way;
                // a contact that is not square to the arm needs a second or third pass to settle.
                float needed = 0f;
                if (ready && PullBackEnabled && fade > 0f && Pose != ArmPose.Sprint && !IsGelPose)
                {
                    for (int pass = 0; pass < PullBackPasses; pass++)
                    {
                        float back = ArmReachBlocked(arm, upper.position, hand.position, handPart);
                        if (back <= 1e-3f)
                        {
                            break;
                        }

                        DrawHandBack(upper, lower, hand, back);
                        needed += back;
                    }
                }

                // It comes back at once but goes out smoothly: a hand held further back than needed is only ever safer.
                float held = handRetraction[arm];
                held = needed > held ? needed : Mathf.MoveTowards(held, needed, HandReturnSpeed * dt);
                if (ready && held > needed)
                {
                    DrawHandBack(upper, lower, hand, held - needed);
                }

                handRetraction[arm] = held;
            }
        }

        private const int PullBackPasses = 3;

        /// <summary>Solves the arm again with the hand <paramref name="distance"/> nearer the shoulder along the arm; the hand keeps its turn.</summary>
        private static void DrawHandBack(Transform upper, Transform lower, Transform hand, float distance)
        {
            Vector3 along = (hand.position - upper.position).normalized;
            Quaternion keep = hand.rotation;
            SolveTwoBone(upper, lower, hand, hand.position - along * distance);
            hand.rotation = keep;
        }

        /// <summary>How far, along the arm, the hand must come back so that it and its item stop short of everything (0 when clear).</summary>
        private float ArmReachBlocked(int arm, Vector3 shoulder, Vector3 hand, BodyPartShape handPart)
        {
            Vector3 along = hand - shoulder;
            float armLength = along.magnitude;
            if (armLength < 1e-3f)
            {
                return 0f;
            }

            along /= armLength;
            // Two sweeps from the shoulder: the hand to its fingers, as wide as the hand, and in the right hand what it holds, as wide as the item.
            float blocked = SweepBlocked(shoulder, handPart.End, handPart.Radius, along);
            if (arm == 0 && ItemSegment(out Vector3 a, out Vector3 b, out float itemRadius))
            {
                Vector3 far = (a - shoulder).sqrMagnitude > (b - shoulder).sqrMagnitude ? a : b;
                blocked = Mathf.Max(blocked, SweepBlocked(shoulder, far, itemRadius, along));
            }

            return Mathf.Min(blocked, Mathf.Max(0f, armLength - MinHandReach));
        }

        /// <summary>How far short of <paramref name="tip"/> (swept from <paramref name="shoulder"/> by a sphere of <paramref name="radius"/>) the way is blocked, converted to a pull back along the arm.</summary>
        private float SweepBlocked(Vector3 shoulder, Vector3 tip, float radius, Vector3 along)
        {
            Vector3 path = tip - shoulder;
            float reach = path.magnitude;
            if (reach < 1e-3f)
            {
                return 0f;
            }

            Vector3 direction = path / reach;
            float free = reach;
            int count = Physics.SphereCastNonAlloc(shoulder, radius, direction, sweepHits, reach, GrayboxLayers.Queries, QueryTriggerInteraction.Ignore);
            BodyParts self = Parts;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = sweepHits[i];
                if (hit.distance > 1e-4f && hit.distance < free && BodyPartSolver.IsObstacle(self, hit.collider))
                {
                    free = hit.distance;
                }
            }

            free = Mathf.Min(free, FreeAmongBodies(self, shoulder, direction, free, radius));
            if (free >= reach)
            {
                return 0f;
            }

            float blocked = reach - Mathf.Max(0f, free - BodyPartSolver.ContactGap);
            // The tip is drawn back along the arm, which is not quite along the sweep.
            return blocked / Mathf.Max(0.3f, Vector3.Dot(along, direction));
        }

        /// <summary>The hand cannot come closer to the shoulder than this, metres.</summary>
        private const float MinHandReach = 0.1f;

        /// <summary>How far a sphere moving from <paramref name="from"/> along <paramref name="direction"/> gets before it touches another character's part, up to <paramref name="limit"/>.</summary>
        private static float FreeAmongBodies(BodyParts self, Vector3 from, Vector3 direction, float limit, float radius)
        {
            float free = limit;
            for (int c = 0; c < BodyParts.All.Count; c++)
            {
                BodyParts other = BodyParts.All[c];
                if (other == self || other == null || !other.isActiveAndEnabled || (other.Hips.position - from).sqrMagnitude > BodyPartSolver.Range * BodyPartSolver.Range)
                {
                    continue;
                }

                for (int p = 0; p < other.Parts.Count; p++)
                {
                    BodyPartShape theirs = other.Parts[p];
                    // The arms of the oni that holds this body are on it: they do not stop this arm, its trunk does.
                    if (other == self.GripPartner && (theirs.Kind == BodyPartKind.LowerArm || theirs.Kind == BodyPartKind.Hand || theirs.Kind == BodyPartKind.UpperArm))
                    {
                        continue;
                    }

                    Vector3 s = theirs.Start;
                    Vector3 e = theirs.End;
                    float touching = radius + theirs.Radius;
                    float previous = 0f;
                    for (int k = 1; k <= SweepSamples; k++)
                    {
                        float at = limit * k / SweepSamples;
                        if (at >= free)
                        {
                            break;
                        }

                        if (DistanceToSegment(from + direction * at, s, e) < touching)
                        {
                            float low = previous;
                            float high = at;
                            for (int r = 0; r < SweepRefinements; r++)
                            {
                                float mid = (low + high) * 0.5f;
                                if (DistanceToSegment(from + direction * mid, s, e) < touching)
                                {
                                    high = mid;
                                }
                                else
                                {
                                    low = mid;
                                }
                            }

                            free = Mathf.Min(free, low);
                            break;
                        }

                        previous = at;
                    }
                }
            }

            return free;
        }

        private static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float len2 = ab.sqrMagnitude;
            float t = len2 < 1e-10f ? 0f : Mathf.Clamp01(Vector3.Dot(p - a, ab) / len2);
            return Vector3.Distance(p, a + ab * t);
        }

        /// <summary>
        /// Thrown down and getting up (D-067): the eyes are the head's, not the controller's. The body lies and rises on its own
        /// spot (the capsule's, no head pinned to a lens height) and the camera goes over to the head's eye and the face's
        /// direction, fading in and out over <see cref="HeadCameraFadeSeconds"/>. Look only: the rules never read the camera here
        /// (the body is busy, it neither looks nor acts).
        /// </summary>
        /// <summary>
        /// How much the eyes follow the head while picking a prop up or dragging one (0..1, faded like <see cref="HeadCameraWeight"/>):
        /// both clips bend the body well below the standing eye, and a lens left there looked down on the body's own head.
        /// </summary>
        public float PickCameraWeight { get; private set; }

        private bool Dragging => rig != null && rig.Grip != null && rig.Grip.Mode == GripMode.Drag;

        /// <summary>How fast the eyes catch up with the head of a held body (1/s).</summary>
        public const float HeldEyeRate = 8f;

        private Vector3 heldEyeOffset;
        private bool heldEyeWasSet;

        private bool Held => rig != null && rig.IsActive && rig.Grab != null && rig.Grab.HandOn;

        private bool Plunging => controller != null && controller.IsPlunging;
        private bool plungeCued;

        /// <summary>
        /// How far the view tips as the body goes (degrees): up to the floor just left when the eyes face it, back over the top when they face away (walked out of a door they
        /// look into black): a body falling backwards, the lit room it left going up and away.
        /// </summary>
        public const float PlungeLookUpFacing = 35f;

        public const float PlungeLookUpAway = 135f;

        private float plungeLookUp;
        private bool plungedBefore;

        private float plungeWeight;

        /// <summary>
        /// Falling, the body is the clip's and hangs from the lens by the head, so the thrown-up arms come through the view; there is no floor for its feet to be on.
        /// </summary>
        private void FollowLensWhilePlunging(Transform cam, float dt)
        {
            plungeWeight = Mathf.MoveTowards(plungeWeight, Plunging ? 1f : 0f, dt / HeadCameraFadeSeconds);
            PlayerCameraBob viewBob = bob != null ? bob : bob = rig.GetComponent<PlayerCameraBob>();
            if (viewBob != null)
            {
                if (Plunging && !plungedBefore && rig.Map != null)
                {
                    Room left = rig.Map.Nearest(transform.position);
                    Vector3 toRoom = left != null ? Vector3.ProjectOnPlane(left.Center - transform.position, Vector3.up).normalized : Vector3.zero;
                    float away = (1f - Vector3.Dot(rig.transform.forward, toRoom)) * 0.5f;
                    plungeLookUp = Mathf.Lerp(PlungeLookUpFacing, PlungeLookUpAway, away);
                }

                plungedBefore = Plunging;
                viewBob.LookUp = Plunging ? plungeLookUp : (Gelling ? -GelLookDownDegrees * GelPlaceRules.ArmsUp(rig.Gel.Seconds) : 0f);
                viewBob.LookRight = Gelling && !Plunging ? GelLookRightDegrees * GelPlaceRules.ArmsUp(rig.Gel.Seconds) : 0f;
            }

            if (plungeWeight > 0f && head != null)
            {
                Vector3 wanted = cam.position - Vector3.up * HeadBelowLens - cam.forward * HeadBehindLens;
                transform.position += (wanted - head.position) * plungeWeight;
            }
        }

        private const float HeadBelowLens = 0.08f;

        private const float HeadBehindLens = 0.12f;

        private void FollowHeadWhileDown(Transform cam, Transform floor, float dt)
        {
            bool wanted = rig != null && rig.Grab != null && rig.Grab.IsThrownDown;
            heldEyeWasSet &= Held;
            HeadCameraWeight = Mathf.MoveTowards(HeadCameraWeight, wanted ? 1f : 0f, dt / HeadCameraFadeSeconds);
            // Picking something up or dragging it the eyes go down with the head (where they look stays the player's).
            PickCameraWeight = Mathf.MoveTowards(PickCameraWeight, Picking || Dragging || Held ? 1f : 0f, dt / HeadCameraFadeSeconds);
            if ((Climbing || Held || Kicking || Gelling) && head != null)
            {
                // The clip's hips over the capsule's axis, its lower foot on the capsule's feet.
                Transform leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                Transform rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
                Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                // Held from in front the trunk leans back out of the hands: the chest is what stays over the axis, in the oni's reach, and the legs brace away.
                Transform chest = animator.GetBoneTransform(HumanBodyBones.Chest);
                Transform over = Held && !rig.Grab.FromBehind && chest != null ? chest : hips;
                Vector3 onCapsule = transform.position + new Vector3(
                    floor.position.x - over.position.x,
                    // Held the height stays where the placement above put it: the feet already on the floor, the eyes following the head from there.
                    Held ? 0f : floor.position.y + ClimbAnkleHeight - Mathf.Min(leftFoot.position.y, rightFoot.position.y),
                    floor.position.z - over.position.z);
                transform.position = Vector3.Lerp(transform.position, onCapsule, PickCameraWeight);
            }

            if (animator != null && floor != null)
            {
                float floorY = floor.position.y;
                AnimatorStateInfo crawlState = animator.GetCurrentAnimatorStateInfo(0);
                bool inCrawlTrans = animator.IsInTransition(0);
                AnimatorStateInfo nextCrawlState = inCrawlTrans ? animator.GetNextAnimatorStateInfo(0) : default;
                bool standingUp = crawlState.IsName("CrawlStandUp")
                    || crawlState.IsName("CrawlBackStandUp")
                    || (inCrawlTrans && (nextCrawlState.IsName("CrawlStandUp") || nextCrawlState.IsName("CrawlBackStandUp")));

                if (Crawling && transform.position.y < floorY)
                {
                    transform.position = new Vector3(transform.position.x, floorY, transform.position.z);
                }

                standUpNeckWeight = Mathf.MoveTowards(standUpNeckWeight, (Crawling && standingUp) ? 1f : 0f, dt / 0.14f);
                if (standUpNeckWeight > 0.001f)
                {
                    if (neck != null)
                    {
                        Quaternion clampedNeck = Quaternion.RotateTowards(neckRestLocal, neck.localRotation, 8f);
                        neck.localRotation = Quaternion.Slerp(neck.localRotation, clampedNeck, standUpNeckWeight);
                    }
                    if (head != null)
                    {
                        Quaternion clampedHead = Quaternion.RotateTowards(headRestLocal, head.localRotation, 10f);
                        head.localRotation = Quaternion.Slerp(head.localRotation, clampedHead, standUpNeckWeight);
                    }
                }

                if (Crawling && (animator.GetBool("CrawlBack") || crawlState.IsName("CrawlBack")))
                {
                    ClampLegAboveFloor(
                        animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg),
                        animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg),
                        animator.GetBoneTransform(HumanBodyBones.LeftFoot),
                        animator.GetBoneTransform(HumanBodyBones.LeftToes),
                        floorY);
                    ClampLegAboveFloor(
                        animator.GetBoneTransform(HumanBodyBones.RightUpperLeg),
                        animator.GetBoneTransform(HumanBodyBones.RightLowerLeg),
                        animator.GetBoneTransform(HumanBodyBones.RightFoot),
                        animator.GetBoneTransform(HumanBodyBones.RightToes),
                        floorY);
                }
            }

            if (PickCameraWeight > 0f && head != null && HeadCameraWeight <= 0f)
            {
                Vector3 eyes;
                if (Held)
                {
                    // Held the eyes go with the head as the trunk leans back and the knees give (level with its place behind the lens, so the
                    // hands keep theirs), at a little lag: the struggle swings the head faster than a view can bear.
                    Vector3 ahead = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
                    Vector3 toHead = head.position + Vector3.up * HeadBelowEye + ahead * PoseBackOffset - cam.position;
                    heldEyeOffset = heldEyeWasSet ? Vector3.Lerp(heldEyeOffset, toHead, 1f - Mathf.Exp(-HeldEyeRate * dt)) : toHead;
                    heldEyeWasSet = true;
                    eyes = cam.position + heldEyeOffset;
                }
                else if (Picking)
                {
                    Vector3 headUp = head.rotation * headUpLocal;
                    Vector3 headAhead = head.rotation * headForwardLocal;
                    eyes = head.position + headUp * EyeAboveHead + headAhead * EyeAheadOfHead;
                }
                else
                {
                    // Dragging the body is still hung behind the lens (the clip's head sway averaged out): only the height follows,
                    // the eyes as far above the head as they are standing (the face's frame read at rest turns sideways with the
                    // clip's tilted head and put the lens 9 cm to the side).
                    eyes = new Vector3(cam.position.x, head.position.y + HeadBelowEye, cam.position.z);
                }

                cam.position = Vector3.Lerp(cam.position, eyes, PickCameraWeight);
            }

            if (HeadCameraWeight <= 0f || head == null)
            {
                return;
            }

            Vector3 spot = new Vector3(floor.position.x, Mathf.Min(transform.position.y, floor.position.y), floor.position.z);
            transform.position = Vector3.Lerp(transform.position, spot, HeadCameraWeight);
            Vector3 forward = head.rotation * headForwardLocal;
            Vector3 up = head.rotation * headUpLocal;
            Vector3 eye = head.position + up * EyeAboveHead + forward * EyeAheadOfHead;
            Quaternion look = Quaternion.LookRotation(forward, up);
            cam.SetPositionAndRotation(ClearOfThings(Vector3.Lerp(cam.position, eye, HeadCameraWeight)), Quaternion.Slerp(cam.rotation, look, HeadCameraWeight));
        }

        private static readonly RaycastHit[] downLensHits = new RaycastHit[16];

        /// <summary>
        /// Looks only: down on the floor the eyes follow the head, and a face-down head is a hand's width off the floor and often against a
        /// wall or a prop, so the lens's near plane went through them and showed what is under the floor (the user's playtest, 2026-11-09).
        /// The lens is cast as a ball the size of its near plane's corners from inside the body (over the capsule's feet) to where the head
        /// puts it, stops short of anything solid that is not this body, and never comes nearer the floor than that ball.
        /// </summary>
        private Vector3 ClearOfThings(Vector3 eye)
        {
            Camera lens = rig != null && rig.Controller != null ? rig.Controller.Cam : null;
            if (lens == null)
            {
                return eye;
            }

            float halfHeight = Mathf.Tan(lens.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float nearCorner = lens.nearClipPlane * Mathf.Sqrt(1f + halfHeight * halfHeight * (1f + lens.aspect * lens.aspect)) + 0.01f;
            Vector3 feet = rig.Controller.PhysicalPosition;
            float lowest = feet.y + nearCorner + 0.02f;
            Vector3 origin = new Vector3(feet.x, feet.y + 0.35f, feet.z);
            Vector3 target = new Vector3(eye.x, Mathf.Max(eye.y, lowest), eye.z);
            Vector3 toEye = target - origin;
            float distance = toEye.magnitude;
            if (distance < 1e-4f)
            {
                return target;
            }

            Vector3 dir = toEye / distance;
            Transform body = rig.Controller.transform;
            int count = Physics.SphereCastNonAlloc(origin, nearCorner, dir, downLensHits, distance, GrayboxLayers.Queries, QueryTriggerInteraction.Ignore);
            float free = distance;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = downLensHits[i];
                if (hit.collider == null || hit.collider.transform.IsChildOf(body) || hit.distance <= 0f)
                {
                    continue;
                }

                free = Mathf.Min(free, hit.distance);
            }

            Vector3 placed = origin + dir * free;
            placed.y = Mathf.Max(placed.y, lowest);
            return placed;
        }

        /// <summary>The held item's axis (the torch, a cylinder item, a card, the penknife's reach) and radius, worked out like <see cref="UpdateHeld"/> places it; false when nothing is held.</summary>
        private bool ItemSegment(out Vector3 a, out Vector3 b, out float radius)
        {
            a = b = Vector3.zero;
            radius = 0f;
            if (rightHandBone == null)
            {
                return false;
            }

            HandMode mode = Mode;
            PickupType slot = rig.Inventory != null ? rig.Inventory.Slot : PickupType.None;
            ItemLook look = ItemGrips.For(slot);
            bool torchOn = mode == HandMode.Flashlight;
            bool holding = (mode == HandMode.Hold || (mode == HandMode.Aim && rig.ThrowAim.IsAiming)) && look.Grip != GripKind.None;
            if (!torchOn && !holding)
            {
                return false;
            }

            GripKind grip = torchOn ? GripKind.Reverse : look.Grip;
            ItemInHand(grip, out Vector3 centre, out Vector3 axis, out _);
            // A card: its long edge; anything else: a cylinder.
            float length = grip == GripKind.Card ? look.Size.z : look.Size.y;
            radius = (grip == GripKind.Card ? look.Size.y : look.Size.x) * 0.5f;
            a = centre - axis * (length * 0.5f);
            b = centre + axis * (length * 0.5f);
            GameObject model = torchOn ? (torchIsModel ? torch : null) : ModelOf(slot);
            if (model != null)
            {
                // The model's own reach: its origin is where the hand holds it, not its middle, and its head is wider than its handle.
                Bounds bounds = model.GetComponent<MeshFilter>().sharedMesh.bounds;
                radius = Mathf.Max(bounds.extents.x, bounds.extents.z);
                a = centre + axis * (bounds.min.y + radius);
                b = centre + axis * (bounds.max.y - radius);
            }

            return true;
        }

        internal static void SolveTwoBone(Transform upper, Transform lower, Transform hand, Vector3 target)
        {
            Vector3 a = upper.position;
            Vector3 b = lower.position;
            Vector3 c = hand.position;
            float l1 = (b - a).magnitude;
            float l2 = (c - b).magnitude;
            Vector3 toTarget = target - a;
            float d = toTarget.magnitude;
            if (l1 < 1e-4f || l2 < 1e-4f || d < 1e-4f)
            {
                return;
            }

            Vector3 dir = toTarget / d;
            d = Mathf.Clamp(d, Mathf.Abs(l1 - l2) + 1e-3f, l1 + l2 - 1e-3f);

            // The elbow stays on the side of the shoulder-hand line it was on.
            Vector3 line = (c - a).normalized;
            Vector3 pole = (b - a) - line * Vector3.Dot(b - a, line);
            pole -= dir * Vector3.Dot(pole, dir);
            if (pole.sqrMagnitude < 1e-8f)
            {
                pole = Vector3.Cross(dir, Vector3.up);
                if (pole.sqrMagnitude < 1e-8f)
                {
                    pole = Vector3.right;
                }
            }

            pole.Normalize();
            float along = (l1 * l1 - l2 * l2 + d * d) / (2f * d);
            float height = Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - along * along));
            Vector3 elbow = a + dir * along + pole * height;
            upper.rotation = Quaternion.FromToRotation(b - a, elbow - a) * upper.rotation;
            // The forearm now starts at the new elbow: point it at the hand's wanted place.
            lower.rotation = Quaternion.FromToRotation(hand.position - lower.position, a + dir * d - lower.position) * lower.rotation;
        }

        /// <summary>How much of an arm pose is blended in (0..1): the larger of the two.</summary>
        public float PoseWeight => Mathf.Max(rightWeight, bothWeight);

        /// <summary>How much the right-arm-only poses (flashlight and items) are blended in.</summary>
        public float RightPoseWeight => rightWeight;

        /// <summary>How much the two-arm poses (push, aim) are blended in.</summary>
        public float BothPoseWeight => bothWeight;

        /// <summary>The camera pitch (degrees, down positive) the torso is tilted by right now, already weighted and clamped.</summary>
        public float AimPitch { get; private set; }

        private void OnAnimatorIK(int layerIndex)
        {
            if (rig == null || rig.Camera == null)
            {
                return;
            }

            // Kicking, the body is put on the capsule by its lower foot (FollowHeadWhileDown): lifting a foot that is below the floor there
            // would read as the foot being high, and the body would sink after it, further each frame.
            if (Kicking || Gelling || Crawling || LadderClimbing || KneelWorking)
            {
                animator.SetIKPositionWeight(AvatarIKGoal.LeftFoot, 0f);
                animator.SetIKPositionWeight(AvatarIKGoal.RightFoot, 0f);
                return;
            }

            PlantFeet();
        }

        /// <summary>
        /// The poses are body-relative, so looking up or down would leave the item out of view: while one is active the
        /// torso (spine, chest, upper chest) tilts by the camera pitch about the player's right axis, as a person bends to look.
        /// Written onto the bones in LateUpdate, after the Animator and the pose (the parent frames are the ones the chain has by then).
        /// </summary>
        private void ApplyAimOffset()
        {
            float pitch = rig.Camera.transform.localEulerAngles.x;
            if (pitch > 180f)
            {
                pitch -= 360f;
            }

            // A carried prop is held before the belly, not in the view: looking down at it does not bow the back.
            // Nor does looking about bow the back over a prop being pushed: the hands are on its face, not in the view.
            AimPitch = Pose == ArmPose.Carry || Pose == ArmPose.Lean || IsPryPose || IsGelPose ? 0f : Mathf.Clamp(pitch, -MaxAimPitch, MaxAimPitch) * PoseWeight;
            if (spine.Length == 0 || Mathf.Abs(AimPitch) < 0.01f)
            {
                return;
            }

            Vector3 axis = rig.transform.right;
            float each = AimPitch / spine.Length;
            foreach (Transform bone in spine)
            {
                // Same axis in the parent's frame for every bone of the chain, whatever the ones below it have already turned by.
                Vector3 local = Quaternion.Inverse(bone.parent.rotation) * axis;
                bone.localRotation = Quaternion.AngleAxis(each, local) * bone.localRotation;
            }
        }

        private GripKind WantedGrip()
        {
            if (Mode == HandMode.Hold || Mode == HandMode.Flashlight || Mode == HandMode.Aim)
            {
                PickupType slot = rig.Inventory != null ? rig.Inventory.Slot : PickupType.None;
                return ItemGrips.For(slot).Grip;
            }

            return GripKind.None;
        }

        /// <summary>
        /// When the body sinks to follow a low camera, the animated feet would go through the floor: lift each foot that is
        /// below it back up (legs bend more) and leave the others exactly as animated.
        /// </summary>
        private static void LiftChildToMinY(Transform parent, Transform child, float minY)
        {
            if (parent == null || child == null || child.position.y >= minY)
            {
                return;
            }

            Vector3 v = child.position - parent.position;
            float len = v.magnitude;
            if (len < 1e-4f)
            {
                return;
            }

            float dy = Mathf.Clamp(minY - parent.position.y, -len * 0.98f, len * 0.98f);
            Vector3 flat = new Vector3(v.x, 0f, v.z);
            float flatLen = Mathf.Sqrt(Mathf.Max(0f, len * len - dy * dy));
            Vector3 targetV = flat.sqrMagnitude > 1e-6f
                ? flat.normalized * flatLen + Vector3.up * dy
                : Vector3.up * dy;
            parent.rotation = Quaternion.FromToRotation(v, targetV) * parent.rotation;
        }

        private static void ClampLegAboveFloor(Transform upperLeg, Transform lowerLeg, Transform foot, Transform toes, float floorY)
        {
            LiftChildToMinY(upperLeg, lowerLeg, floorY + 0.085f);
            LiftChildToMinY(lowerLeg, foot, floorY + 0.095f);
            LiftChildToMinY(foot, toes, floorY + 0.055f);
        }

        private void PlantFeet()
        {
            float floorY = rig.transform.position.y + ankleHeight;
            foreach (AvatarIKGoal goal in new[] { AvatarIKGoal.LeftFoot, AvatarIKGoal.RightFoot })
            {
                Vector3 position = animator.GetIKPosition(goal);
                float weight = Mathf.Clamp01((floorY + 0.03f - position.y) / 0.03f);
                if (weight > 0f)
                {
                    // Only a foot that would go through the floor is touched; the others keep the states' own foot IK.
                    animator.SetIKPositionWeight(goal, weight);
                    position.y = Mathf.Max(position.y, floorY);
                    animator.SetIKPosition(goal, position);
                }
            }
        }

        /// <summary>
        /// While an arm pose is active (any layer weight above zero) the forearms are drawn by the hands camera; otherwise they hang
        /// on the self body layer and the main camera draws them, so the arms meet the shoulders when looking down.
        /// </summary>
        private PhysicalProp proxied;
        private GameObject heldProxy;

        /// <summary>
        /// Looks only (the user's report, 2026-11-04: the fingers sat on the crate's face in first person and on its side from
        /// outside): the owner's hands are drawn by the hands camera over the frame, in front of everything, so a palm on a carried
        /// crate's side covered the crate's face. While carrying, a copy of the prop's meshes is drawn on the owner's hands layer too,
        /// the same place and the same projection, so hands and prop meet with depth there; the prop itself stays on its own layer
        /// for every other camera.
        /// </summary>
        private void UpdateHeldProxy()
        {
            PhysicalProp held = rig != null && rig.Grip != null && rig.Grip.Mode == GripMode.Carry ? rig.Grip.Held : null;
            if (held == proxied)
            {
                return;
            }

            if (heldProxy != null)
            {
                Destroy(heldProxy);
                heldProxy = null;
            }

            proxied = held;
            if (held == null)
            {
                return;
            }

            heldProxy = new GameObject("HeldProxy");
            heldProxy.transform.SetParent(held.transform, false);
            int layer = ViewmodelCamera.HandsLayerFor(rig.Id);
            foreach (MeshRenderer source in held.GetComponentsInChildren<MeshRenderer>())
            {
                MeshFilter filter = source.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null || source.gameObject.layer == GrayboxLayers.MapWall || source.transform.IsChildOf(heldProxy.transform))
                {
                    continue;
                }

                var copy = new GameObject(source.name + "_Hands");
                copy.layer = layer;
                copy.transform.SetParent(source.transform, false);
                copy.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                MeshRenderer renderer = copy.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = source.sharedMaterials;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = source.receiveShadows;
                copy.transform.SetParent(heldProxy.transform, true);
            }
        }

        private void OnDestroy()
        {
            if (heldProxy != null)
            {
                Destroy(heldProxy);
            }
        }

        private void SwitchArmsLayer()
        {
            UpdateHeldProxy();
            bool handMode = rightWeight > 0f || bothWeight > 0f || peekWeight > 0f;
            int layer = handMode ? ViewmodelCamera.HandsLayerFor(rig.Id) : GrayboxLayers.SelfBody + rig.Id;
            if (armsRenderer != null && armsRenderer.gameObject.layer != layer)
            {
                armsRenderer.gameObject.layer = layer;
            }
        }

        /// <summary>The body's frame tilted by the torso aim offset: what "upright" and "forward" mean to the hands.</summary>
        private Quaternion PoseFrame() => Quaternion.AngleAxis(AimPitch, rig.transform.right) * rig.transform.rotation;

        private static void SetWorldScale(Transform t, Vector3 world)
        {
            Vector3 parent = t.parent != null ? t.parent.lossyScale : Vector3.one;
            t.localScale = new Vector3(world.x / Mathf.Max(1e-4f, parent.x), world.y / Mathf.Max(1e-4f, parent.y), world.z / Mathf.Max(1e-4f, parent.z));
        }

        private Vector3 BoneEnd(Transform bone, Transform before)
        {
            if (bone.childCount > 0)
            {
                return bone.GetChild(0).position;
            }

            return bone.position + (bone.position - before.position).normalized * 0.02f;
        }

        /// <summary>
        /// Shows the held item (a placeholder until real models) where the approved Blender drafts had it, worked out from the
        /// finger bones: the pose owns the fingers, the item only follows them.
        /// </summary>
        private void UpdateHeld()
        {
            HasPryChisel = false;
            UpdateGelRing();
            if (itemBox == null || rightHandBone == null)
            {
                return;
            }

            HandMode mode = Mode;
            bool first = rig.IsActive && rig.View == PlayerView.FirstPerson && rig.Camera.enabled;
            bool aimingItem = mode == HandMode.Aim && rig.ThrowAim.IsAiming;
            PickupType slot = rig.Inventory != null ? rig.Inventory.Slot : PickupType.None;
            if (slot != shownItem)
            {
                shownItem = slot;
                shownLook = ItemGrips.For(slot);
                foreach (GameObject prop in new[] { itemBox, itemCylinder, torch })
                {
                    if (prop != torch || !torchIsModel)
                    {
                        prop.GetComponent<Renderer>().sharedMaterial.color = shownLook.Tint;
                    }
                }
            }

            bool prying = first && Prying;
            // Pressing the gel on the wall the tube is in the right fist (the approved bar grip) until the press puts it on the wall (the item leaves the belt then).
            bool gelHeld = first && mode == HandMode.Gel && slot == PickupType.BreachGel;
            bool holding = first && (mode == HandMode.Hold || aimingItem || prying || gelHeld) && shownLook.Grip != GripKind.None;
            bool torchOn = first && mode == HandMode.Flashlight;
            // The pen has already left the belt: it shows until the injection is over.
            if (mode == HandMode.Inject)
            {
                shownItem = PickupType.None;
                shownLook = ItemGrips.For(rig.InjectedItem);
                itemCylinder.GetComponent<Renderer>().sharedMaterial.color = shownLook.Tint;
                holding = first;
            }

            PickupType shownFor = mode == HandMode.Inject ? rig.InjectedItem : slot;
            GameObject model = holding ? ModelOf(shownFor) : null;
            if (heldModel != null && heldModel != model)
            {
                heldModel.SetActive(false);
            }

            heldModel = model;
            if (heldModel != null)
            {
                heldModel.SetActive(true);
            }

            itemBox.SetActive(holding && model == null && shownLook.Shape == PropShape.Box);
            itemCylinder.SetActive(holding && model == null && shownLook.Shape == PropShape.Cylinder);
            torch.SetActive(torchOn);
            if (!itemBox.activeSelf && !itemCylinder.activeSelf && !torch.activeSelf && heldModel == null)
            {
                return;
            }

            Vector3 size = shownLook.Size;
            GripKind grip = torchOn ? GripKind.Reverse : shownLook.Grip;
            ItemInHand(grip, out Vector3 center, out Vector3 axis, out Vector3 thin);
            if (torchOn && torchIsModel)
            {
                PlaceModel(torch.transform, center, axis, ItemGrips.Model(PickupType.TacticalFlashlight).Value.Front);
            }
            else if (heldModel != null && prying && PlacePryBar(heldModel.transform))
            {
                // Both fists on the shank: the bar lies along the line between them (PlacePryBar).
            }
            else if (heldModel != null)
            {
                PlaceModel(heldModel.transform, center, axis, ItemGrips.Model(shownFor).Value.Front);
            }
            else if (grip == GripKind.Card)
            {
                itemBox.transform.SetPositionAndRotation(center, Quaternion.LookRotation(axis, Vector3.Cross(axis, thin)));
                SetWorldScale(itemBox.transform, size);
            }
            else
            {
                PlaceCylinder(torchOn ? torch.transform : itemCylinder.transform, center, axis, size.x, size.y);
            }
        }

        /// <summary>
        /// The gel as the right fist holds it just now: where its nozzle is, which way the tube points (toward the nozzle) and how the model is turned. False when the
        /// hand holds no gel model (no body, a capsule look, the model not shown yet). The wall's copy of the charge is laid exactly there.
        /// </summary>
        public bool TryGetHeldGel(out Vector3 nozzle, out Vector3 axis, out Quaternion rotation)
        {
            nozzle = default;
            axis = default;
            rotation = Quaternion.identity;
            if (heldModel == null || !heldModel.activeSelf || shownItem != PickupType.BreachGel)
            {
                return false;
            }

            rotation = heldModel.transform.rotation;
            axis = heldModel.transform.up;
            nozzle = heldModel.transform.position + axis * GelNozzleFromOrigin;
            return true;
        }

        /// <summary>The gel model's nozzle end from its origin (Gel.fbx: y up to 0.0919 m).</summary>
        public const float GelNozzleFromOrigin = 0.0919f;

        /// <summary>The pull ring's measure from the gel model (Gel.fbx: part 1, a flat ring 21 mm across and 2.2 mm thick; tools/blender/gel_arm_poses.py).</summary>
        public const float GelRingMajorRadius = 0.0094f;

        public const float GelRingMinorRadius = 0.0011f;

        /// <summary>Where the ring is while it is held, drawn each frame from the left thumb and index (a look only: nothing reads it).</summary>
        public Vector3 GelRingPosition { get; private set; }

        public bool GelRingShown { get; private set; }

        private GameObject gelRing;

        /// <summary>
        /// The ring the left hand has taken: a small separate torus between the tips of the thumb and the index (the gel on the wall keeps its own ring), from the press
        /// until the placing ends. Its plane stands square to the line between the two tips. Owner's hands layer only.
        /// </summary>
        private void UpdateGelRing()
        {
            bool first = rig != null && rig.IsActive && rig.View == PlayerView.FirstPerson && rig.Camera != null && rig.Camera.enabled;
            bool show = first && rig.Gel != null && rig.Gel.Pressed && GelWorking;
            GelRingShown = show;
            if (!show)
            {
                if (gelRing != null && gelRing.activeSelf)
                {
                    gelRing.SetActive(false);
                }

                return;
            }

            Transform thumbTip = animator.GetBoneTransform(HumanBodyBones.LeftThumbDistal);
            Transform thumbBefore = animator.GetBoneTransform(HumanBodyBones.LeftThumbIntermediate);
            Transform indexTip = animator.GetBoneTransform(HumanBodyBones.LeftIndexDistal);
            Transform indexBefore = animator.GetBoneTransform(HumanBodyBones.LeftIndexIntermediate);
            if (thumbTip == null || thumbBefore == null || indexTip == null || indexBefore == null)
            {
                return;
            }

            if (gelRing == null)
            {
                gelRing = new GameObject("GelRing");
                gelRing.AddComponent<MeshFilter>().sharedMesh = TorusMesh(GelRingMajorRadius, GelRingMinorRadius);
                MeshRenderer renderer = gelRing.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = new Material(Shader.Find("Standard")) { name = "GelRingMat", color = new Color(0.78f, 0.78f, 0.8f) };
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                gelRing.layer = ViewmodelCamera.HandsLayerFor(rig.Id);
                gelRing.transform.SetParent(transform, false);
            }

            Vector3 a = BoneEnd(thumbTip, thumbBefore);
            Vector3 b = BoneEnd(indexTip, indexBefore);
            Vector3 across = b - a;
            Vector3 centre = (a + b) * 0.5f;
            Vector3 normal = across.sqrMagnitude > 1e-8f ? across.normalized : Vector3.up;
            // The rim is what the pads hold (tools/blender/gel_arm_poses.py: 2 mm in from its outer edge): the ring's centre is a rim's depth further toward the palm's side.
            Transform leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            Transform leftIndex = animator.GetBoneTransform(HumanBodyBones.LeftIndexProximal);
            Transform leftMiddle = animator.GetBoneTransform(HumanBodyBones.LeftMiddleProximal);
            Transform leftLittle = animator.GetBoneTransform(HumanBodyBones.LeftLittleProximal);
            if (leftHand != null && leftIndex != null && leftMiddle != null && leftLittle != null)
            {
                Vector3 y = (leftMiddle.position - leftHand.position).normalized;
                Vector3 x = Vector3.ProjectOnPlane(leftIndex.position - leftLittle.position, y).normalized;
                centre += -Vector3.Cross(y, x) * (GelRingMajorRadius + GelRingMinorRadius - 0.002f);
            }

            gelRing.transform.SetPositionAndRotation(centre, Quaternion.FromToRotation(Vector3.up, normal));
            gelRing.transform.localScale = Vector3.one;
            GelRingPosition = centre;
            gelRing.SetActive(true);
        }

        /// <summary>A torus lying flat (axis up), <paramref name="major"/> to the tube's middle and <paramref name="minor"/> the tube's radius.</summary>
        private static Mesh TorusMesh(float major, float minor)
        {
            const int Around = 28, Tube = 8;
            var vertices = new Vector3[Around * Tube];
            var triangles = new int[Around * Tube * 6];
            for (int i = 0; i < Around; i++)
            {
                float u = i / (float)Around * Mathf.PI * 2f;
                for (int j = 0; j < Tube; j++)
                {
                    float v = j / (float)Tube * Mathf.PI * 2f;
                    float r = major + minor * Mathf.Cos(v);
                    vertices[i * Tube + j] = new Vector3(r * Mathf.Cos(u), minor * Mathf.Sin(v), r * Mathf.Sin(u));
                    int next = (i + 1) % Around, nextJ = (j + 1) % Tube;
                    int t = (i * Tube + j) * 6;
                    triangles[t] = i * Tube + j;
                    triangles[t + 1] = next * Tube + j;
                    triangles[t + 2] = i * Tube + nextJ;
                    triangles[t + 3] = i * Tube + nextJ;
                    triangles[t + 4] = next * Tube + j;
                    triangles[t + 5] = next * Tube + nextJ;
                }
            }

            var mesh = new Mesh { name = "GelRing", vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Where along the bar each fist is, from the chisel (m): the takes' LEFT_FROM_TIP and RIGHT_FROM_TIP in tools/blender/pry_arm_poses.py.</summary>
        public const float PryLeftFromChisel = 0.26f;

        public const float PryRightFromChisel = 0.42f;

        /// <summary>The crowbar model's origin (the taped middle) to its chisel end (m): measured on Assets/Resources/Items/Crowbar.fbx (its +Y end, 0.222 m).</summary>
        public const float PryChiselFromOrigin = 0.22f;

        /// <summary>Where the crowbar's chisel stands this frame while prying, as the fists put it (valid when <see cref="HasPryChisel"/>); tests compare it with the wall.</summary>
        public Vector3 PryChisel { get; private set; }

        public bool HasPryChisel { get; private set; }

        /// <summary>
        /// Lays the crowbar between the two fists: along the line through the grip centres of the right fist (the approved <c>bar</c> grip) and the left (the same fist mirrored),
        /// its chisel <see cref="PryLeftFromChisel"/> and <see cref="PryRightFromChisel"/> from the fists, so it is always in the hands whatever the pose is. False when a bone is missing.
        /// </summary>
        private bool PlacePryBar(Transform model)
        {
            HasPryChisel = false;
            Transform leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            Transform leftIndex = animator.GetBoneTransform(HumanBodyBones.LeftIndexProximal);
            Transform leftMiddle = animator.GetBoneTransform(HumanBodyBones.LeftMiddleProximal);
            Transform leftLittle = animator.GetBoneTransform(HumanBodyBones.LeftLittleProximal);
            if (leftHand == null || leftIndex == null || leftMiddle == null || leftLittle == null || rightHandBone == null)
            {
                return false;
            }

            ItemInHand(GripKind.Bar, out Vector3 right, out _, out _);
            // The left hand's frame as ItemInHand reads the right's; the palm is the other way round for a mirrored hand.
            Vector3 y = (leftMiddle.position - leftHand.position).normalized;
            Vector3 x = Vector3.ProjectOnPlane(leftIndex.position - leftLittle.position, y).normalized;
            Vector3 palm = -Vector3.Cross(y, x);
            GripPlace place = GripPlace.For(GripKind.Bar);
            Vector3 left = leftHand.position + x * place.Center.x + y * place.Center.y + palm * place.Center.z;
            Vector3 toChisel = (left - right).normalized;
            Vector3 chisel = (left + right) * 0.5f + toChisel * (0.5f * (PryLeftFromChisel + PryRightFromChisel));
            Vector3 handY = (fistBones[1, 0].position - rightHandBone.position).normalized;
            model.SetPositionAndRotation(chisel - toChisel * PryChiselFromOrigin, Quaternion.LookRotation(-handY, toChisel));
            SetWorldScale(model, Vector3.one);
            PryChisel = chisel;
            HasPryChisel = true;
            return true;
        }

        /// <summary>Where the placeholder of a grip lies now: from the hand's own bones and the table the grips were authored with (<see cref="GripPlace"/>).</summary>
        private void ItemInHand(GripKind grip, out Vector3 center, out Vector3 axis, out Vector3 thin)
        {
            Transform index = fistBones[0, 0];
            Transform middle = fistBones[1, 0];
            Transform little = fistBones[3, 0];
            Vector3 wrist = rightHandBone.position;
            Vector3 y = (middle.position - wrist).normalized;
            Vector3 x = Vector3.ProjectOnPlane(index.position - little.position, y).normalized;
            // Blender's frame is right-handed and the game's left-handed: the same palm direction is the other way round here.
            Vector3 z = Vector3.Cross(y, x);
            GripPlace place = GripPlace.For(grip);
            center = wrist + x * place.Center.x + y * place.Center.y + z * place.Center.z;
            axis = x * place.Axis.x + y * place.Axis.y + z * place.Axis.z;
            thin = x;
        }

        private void PlaceCylinder(Transform t, Vector3 center, Vector3 axis, float diameter, float length)
        {
            t.SetPositionAndRotation(center, Quaternion.FromToRotation(Vector3.up, axis));
            SetWorldScale(t, new Vector3(diameter, length * 0.5f, diameter));
        }
    }
}

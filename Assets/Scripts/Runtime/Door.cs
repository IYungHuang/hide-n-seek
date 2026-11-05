using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    public enum DoorKind
    {
        StandardSwing = 0,
        TurnstileGate = 1,
        RollupGrate = 2,
        BulkheadDoor = 3
    }

    /// <summary>
    /// A door in a hex wall: standard two-leaf swing, one-way turnstile, roll-up security grate, or pneumatic bulkhead door.
    /// </summary>
    public class Door : MonoBehaviour
    {
        public DoorKind Kind { get; private set; } = DoorKind.StandardSwing;
        public bool IsOneWay => Kind == DoorKind.TurnstileGate;
        public float TurnstileAngle => turnstileAngle;
        public bool IsGrateLifted => Kind == DoorKind.RollupGrate && grateLiftProgress >= 1f;
        public float GrateLiftProgress => grateLiftProgress;
        public bool IsBulkheadOpen => Kind == DoorKind.BulkheadDoor && bulkheadSlideProgress >= 0.95f;
        public float BulkheadSlideProgress => bulkheadSlideProgress;
        public PickupType RequiredKeycard { get; private set; } = PickupType.BlueKeycard;
        public bool RequiresFuse { get; private set; } = false;
        public bool HasPower { get; private set; } = true;

        /// <summary>Unity layer of the leaves (the map camera hides it). Leaves collide with layer 0, the characters' (project layer matrix).</summary>
        public const int LeafLayer = 6;

        private const float PushRadius = 1.0f;
        private const float PushApproachSpeed = 0.3f;
        private const float LeafHeightBelowBeam = 0.3f;
        private const float LeafThickness = 0.08f;
        private const float LeafOverlap = 0.03f;
        private const float PushHoldSeconds = 0.3f;

        private sealed class Leaf
        {
            public Transform Pivot;

            /// <summary>The leaf is a real body (D-059, plan 3b): 50 kg on a hinge, turned by a motor whose torque is what the pusher or the closer can give.</summary>
            public Rigidbody Body;

            public HingeJoint Joint;
            public LeafContacts Contacts;
            public Collider Collider;
            /// <summary>The door this leaf hangs on; its root moves with the room that owns the door.</summary>
            public Door Owner;

            /// <summary>The hinge in the door root's frame (the root turns with its room).</summary>
            public Vector3 HingeLocal;

            /// <summary>Where the hinge is now, in the world: the room it hangs in may have moved.</summary>
            public Vector3 Hinge => Owner.transform.TransformPoint(HingeLocal);

            /// <summary>The direction from the hinge along the closed leaf, in the door root's frame.</summary>
            public Vector3 ClosedDirLocal;

            /// <summary>The same direction in the world as the door stands now (the room may be turned).</summary>
            public Vector3 ClosedDir => Owner.transform.TransformDirection(ClosedDirLocal);

            public float RotateSign;
            public int TowardPositiveSwing;

            /// <summary>Moment of inertia about the hinge axis (kg m2): the engine's tensor about the centre of mass plus m d^2 to the hinge.</summary>
            public float Inertia;

            /// <summary>Where the leaf is, in the door model's sign (degrees), read in the last physics step.</summary>
            public float Angle;
        }

        /// <summary>What a leaf is pressed against this step: contacts that push the leaf back against the way it is driven.</summary>
        private sealed class LeafContacts : MonoBehaviour
        {
            /// <summary>Contact points (world) with something other than the floor and frame that the leaf met in the last physics step, with the other body.</summary>
            public readonly List<(Vector3 Point, Vector3 Normal)> Points = new List<(Vector3, Vector3)>();

            private void OnCollisionEnter(Collision collision) => Collect(collision);

            private void OnCollisionStay(Collision collision) => Collect(collision);

            private void Collect(Collision collision)
            {
                for (int i = 0; i < collision.contactCount; i++)
                {
                    ContactPoint contact = collision.GetContact(i);
                    Points.Add((contact.point, contact.normal));
                }
            }
        }

        private readonly List<Leaf> leaves = new List<Leaf>();
        private readonly List<IDoorBody> bodies = new List<IDoorBody>();
        private DoorNoiseLog noiseLog;
        private IDoorBody peeker;
        private int peekSide;
        private bool solid;
        private float leafLength;
        private DoorPush heldPush;
        private IDoorBody heldPusher;
        private float heldUntil;
        private readonly IDoorBody[] kicked = new IDoorBody[4];
        private int kickedCount;
        private float impactLoudness;

        // Turnstile Gate fields
        private Transform turnstileRotor;
        private float turnstileAngle;
        private float lastRatchetClickAngle;
        private BoxCollider turnstileOniBlocker;

        /// <summary>Every solid bar of the turnstile (posts, comb, cage, wings); the oni blocker is separate.</summary>
        private readonly List<Collider> turnstileBars = new List<Collider>();

        /// <summary>Players who stepped in from the entry side and are still inside: the bars let them through.</summary>
        private readonly HashSet<PlayerController> turnstilePassing = new HashSet<PlayerController>();

        // Rollup Grate fields
        private Transform grateMovingRoot;
        private float grateLiftProgress = 0f;
        private float crankInteractionTimer = 0f;
        private float nextCrankSoundTime = 0f;
        private const float CrankDuration = 2.0f;

        // Bulkhead Door fields
        private Transform bulkheadLeftLeaf;
        private Transform bulkheadRightLeaf;
        private float bulkheadSlideProgress = 0f;
        private bool bulkheadTargetOpen = false;
        private const float BulkheadSlideSpeed = 2.4f;
        private Material rfidScreenMat;
        private Material fuseIndicatorMat;
        private bool lastBulkheadInteract = false;
        private BoxCollider bulkheadSolidBarrier;

        public RoomId RoomA { get; private set; }
        public RoomId RoomB { get; private set; }
        public DoorDefinition Definition { get; private set; }
        public SwingDoor Model { get; private set; }

        // The door's axes are kept in the frame of its root, which turns with the room that owns it (moving rooms).
        private Vector3 normalLocal = Vector3.forward;
        private Vector3 directionLocal = Vector3.right;

        /// <summary>Points from room A toward room B.</summary>
        public Vector3 Normal => transform.TransformDirection(normalLocal);

        /// <summary>Along the wall.</summary>
        public Vector3 Direction => transform.TransformDirection(directionLocal);

        /// <summary>Takes the door's axes from world vectors given while the root stands as it will stay in its room.</summary>
        private void SetAxes(Vector3 direction, Vector3 normal)
        {
            directionLocal = transform.InverseTransformDirection(direction.normalized);
            normalLocal = transform.InverseTransformDirection(normal.normalized);
        }

        /// <summary>A sealed door is locked shut: its leaves cannot swing and nothing opens it (a door that faces the abyss).</summary>
        public bool IsSealed { get; private set; }

        /// <summary>Which rooms the door joins now: A is the room that owns it, B the one across (the same room while nothing is across).</summary>
        public void Reassign(RoomId a, RoomId b)
        {
            RoomA = a;
            RoomB = b;
        }

        /// <summary>Whether the door is drawn and in play. A room's door that its neighbour's door replaces is hidden.</summary>
        public void SetShown(bool shown)
        {
            if (gameObject.activeSelf == shown)
            {
                return;
            }

            if (!shown)
            {
                // Whoever was holding it open or pushing it lets go; it is shut when it comes back.
                ForceClose();
            }

            gameObject.SetActive(shown);
            if (shown)
            {
                // The colliders of a door that was switched off are made again with it, and the pairs that were ignored are forgotten.
                frameLinked = false;
            }
        }

        /// <summary>
        /// Locks the door shut (a closed leaf stays closed, hinge limits of zero) or lets it swing again. A sealed door lets go of whoever
        /// was peeking or pushing it, and the oni cannot pass it.
        /// </summary>
        public void SetSealed(bool sealedShut)
        {
            if (IsSealed == sealedShut)
            {
                return;
            }

            IsSealed = sealedShut;
            if (sealedShut)
            {
                ForceClose();
            }

            if (Kind != DoorKind.StandardSwing)
            {
                return;
            }

            float max = sealedShut ? 0f : Definition.MaxAngle;
            foreach (Leaf leaf in leaves)
            {
                leaf.Joint.limits = new JointLimits { min = -max, max = max, bounciness = 0f };
            }
        }

        public Vector3 Midpoint => transform.position;
        public bool IsJammed => Model != null && Model.IsJammed;

        /// <summary>Hinge to tip of one swinging leaf (m): what an opened leaf sweeps on either side of the doorway.</summary>
        public float LeafLength => leafLength;
        public float Angle => Kind == DoorKind.TurnstileGate ? turnstileAngle : (Model != null ? Model.Angle : 0f);
        public bool LeavesBlockMovement => solid;
        public IList<IDoorBody> Bodies => bodies;
        /// <summary>Where a leaf's hinge is now (the room that owns the door may have moved), in the world.</summary>
        public Vector3 Hinge(int leaf) => (leaves != null && leaf >= 0 && leaf < leaves.Count) ? leaves[leaf].Hinge : Midpoint;

        /// <summary>
        /// The door's room is a moving platform: the hinges are on its body, not in the world. The leaves are bodies of their own and
        /// are carried by the joints; they are drawn in step with the platform.
        /// </summary>
        public void RideOn(Rigidbody platform)
        {
            foreach (Leaf leaf in leaves)
            {
                leaf.Body.interpolation = RigidbodyInterpolation.Interpolate;
                leaf.Joint.connectedBody = platform;
                leaf.Joint.autoConfigureConnectedAnchor = false;
                leaf.Joint.connectedAnchor = platform.transform.InverseTransformPoint(leaf.Hinge);
            }
        }

        public Vector3 HingeA => (leaves != null && leaves.Count > 0) ? leaves[0].Hinge : Midpoint - Direction * (Definition != null ? Definition.OpeningWidth * 0.5f : 0.9f);
        public Vector3 HingeB => (leaves != null && leaves.Count > 1) ? leaves[1].Hinge : Midpoint + Direction * (Definition != null ? Definition.OpeningWidth * 0.5f : 0.9f);
        /// <summary>Moment of inertia (kg m2) of a leaf about its hinge, from the engine's tensor of the slab.</summary>
        public float LeafInertia(int index) => (leaves != null && index >= 0 && index < leaves.Count) ? leaves[index].Inertia : 0f;

        public Collider LeafCollider(int index) => (leaves != null && index >= 0 && index < leaves.Count) ? leaves[index].Collider : null;
        public bool IsClosed => Kind == DoorKind.TurnstileGate ? (turnstileAngle % 90f < 5f) : (Kind == DoorKind.RollupGrate ? (grateLiftProgress < 1f) : (Kind == DoorKind.BulkheadDoor ? (bulkheadSlideProgress < 0.95f) : (Model != null && Model.IsClosed)));
        public bool IsBarricaded => Model != null && Model.IsBarricaded;
        public int BarricadeHealth => Model != null ? Model.BarricadeHealth : 0;

        /// <summary>
        /// Whether the oni can physically pass through this doorway.
        /// Turnstiles, closed roll-up grates, and sealed bulkhead blast doors are impassable.
        /// </summary>
        public bool CanOniPass()
        {
            if (IsSealed)
            {
                return false;
            }

            switch (Kind)
            {
                case DoorKind.TurnstileGate:
                    return false;
                case DoorKind.RollupGrate:
                    return IsGrateLifted;
                case DoorKind.BulkheadDoor:
                    return IsBulkheadOpen || bulkheadTargetOpen;
                default:
                    return true;
            }
        }

        private GameObject barricadeVisual;

        public void InstallBarricade(int hits = 3)
        {
            if (Model != null)
            {
                Model.Barricade(hits);
                foreach (Leaf leaf in leaves)
                {
                    if (!leaf.Body.isKinematic)
                    {
                        leaf.Body.linearVelocity = Vector3.zero;
                        leaf.Body.angularVelocity = Vector3.zero;
                    }

                    leaf.Pivot.rotation = transform.rotation;
                    leaf.Body.rotation = transform.rotation;
                    leaf.Angle = 0f;
                }

                SetSolid(true);
                Physics.SyncTransforms();
                UpdateBarricadeVisual();
            }
        }

        public bool TakeBarricadeHit(int damage = 1)
        {
            if (Model == null || !Model.IsBarricaded) return true;
            bool broken = Model.HitBarricade(damage);
            UpdateBarricadeVisual();
            if (broken)
            {
                SetSolid(false);
                Physics.SyncTransforms();
            }
            return broken;
        }

        private void UpdateBarricadeVisual()
        {
            if (barricadeVisual == null && IsBarricaded)
            {
                BuildBarricadeVisual();
            }
            if (barricadeVisual != null)
            {
                barricadeVisual.SetActive(IsBarricaded);
            }
        }

        private void BuildBarricadeVisual()
        {
            barricadeVisual = new GameObject("BarricadeJammer");
            barricadeVisual.transform.SetParent(transform, false);
            barricadeVisual.transform.localPosition = new Vector3(0f, 1.15f, 0f);
            barricadeVisual.transform.localRotation = Quaternion.LookRotation(Normal, Vector3.up);

            GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bar.name = "Bar";
            bar.transform.SetParent(barricadeVisual.transform, false);
            float width = Definition != null ? Definition.OpeningWidth * 1.05f : 1.8f;
            bar.transform.localScale = new Vector3(width, 0.16f, 0.14f);
            Material mat = new Material(Shader.Find("Standard"))
            {
                name = "JammerBarMat",
                color = new Color(0.92f, 0.58f, 0.16f)
            };
            mat.SetFloat("_Metallic", 0.85f);
            mat.SetFloat("_Glossiness", 0.65f);
            bar.GetComponent<Renderer>().sharedMaterial = mat;
            Destroy(bar.GetComponent<Collider>());
        }

        public void Build(
            DoorDefinition definition, RoomId a, RoomId b, Vector3 midpoint, Vector3 direction, Vector3 normal,
            float wallHeight, Material material, DoorNoiseLog log)
        {
            Definition = definition;
            RoomA = a;
            RoomB = b;
            noiseLog = log;
            Model = new SwingDoor(definition);
            transform.position = midpoint;
            // The root stands as its room does (the room may be turned when a door is added), so the axes below are in its frame.
            transform.localRotation = Quaternion.identity;
            SetAxes(direction, normal);

            float half = definition.OpeningWidth * 0.5f;
            leafLength = half + LeafOverlap;
            float height = wallHeight - LeafHeightBelowBeam;

            Vector3 along = Direction;
            leaves.Add(BuildLeaf("LeafA", midpoint - along * half, along, height, material));
            leaves.Add(BuildLeaf("LeafB", midpoint + along * half, -along, height, material));
            foreach (Leaf leaf in leaves)
            {
                leaf.Inertia = HingeInertia(leaf);
            }

            // Leaves are solid for every body (D-061): a pusher leans on the leaf while it swings away, an opened leaf is in
            // the way like a wall. Only a body caught inside a leaf's line passes it (UpdateLeafContacts), or a leaf
            // swung onto it would shove it out sideways.
        }

        private Leaf BuildLeaf(string leafName, Vector3 hinge, Vector3 closedDir, float height, Material material)
        {
            GameObject pivotObject = new GameObject(leafName + "Pivot");
            pivotObject.transform.SetParent(transform, true);
            pivotObject.transform.position = hinge;
            // Closed, a leaf stands as the door's root does: its swing is the turn from there.
            pivotObject.transform.rotation = transform.rotation;

            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = leafName;
            cube.transform.rotation = Quaternion.LookRotation(Normal, Vector3.up);
            cube.transform.localScale = new Vector3(leafLength, height, LeafThickness);
            cube.transform.position = hinge + closedDir * (leafLength * 0.5f) + Vector3.up * (height * 0.5f);
            cube.transform.SetParent(pivotObject.transform, true);
            cube.GetComponent<Renderer>().sharedMaterial = material;
            cube.layer = LeafLayer;

            Vector3 turned = Quaternion.AngleAxis(10f, Vector3.up) * closedDir;
            Vector2 d2 = new Vector2(closedDir.x, closedDir.z);
            Vector2 n2 = new Vector2(Normal.x, Normal.z);
            Vector2 perpendicular = new Vector2(-d2.y, d2.x);

            // A real leaf (plan 3b): the rigidbody's mass is the leaf's, its inertia the engine's from the slab (about the hinge it comes
            // to m w^2 / 3 = DoorLeaf.Inertia). Gravity is off and the hinge holds it upright; no damping of its own (the closer is the motor).
            Rigidbody body = pivotObject.AddComponent<Rigidbody>();
            body.mass = Definition.Leaf.Mass;
            body.useGravity = false;
            body.linearDamping = 0f;
            body.angularDamping = 0f;
            body.interpolation = RigidbodyInterpolation.None;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            // Perfectly inelastic against a shoulder (D-058) and no friction of its own: a leaf pushes along its normal.
            PhysicsMaterial leafMaterial = new PhysicsMaterial("DoorLeaf")
            {
                staticFriction = 0f,
                dynamicFriction = 0f,
                bounciness = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounceCombine = PhysicsMaterialCombine.Minimum
            };
            cube.GetComponent<Collider>().sharedMaterial = leafMaterial;

            HingeJoint joint = pivotObject.AddComponent<HingeJoint>();
            joint.autoConfigureConnectedAnchor = false;
            joint.connectedBody = null;
            joint.anchor = Vector3.zero;
            joint.connectedAnchor = hinge;
            joint.axis = Vector3.up;
            joint.useLimits = true;
            joint.limits = new JointLimits { min = -Definition.MaxAngle, max = Definition.MaxAngle, bounciness = 0f };
            joint.useMotor = false;
            LeafContacts contacts = pivotObject.AddComponent<LeafContacts>();

            return new Leaf
            {
                Pivot = pivotObject.transform,
                Body = body,
                Joint = joint,
                Contacts = contacts,
                Collider = cube.GetComponent<Collider>(),
                Owner = this,
                HingeLocal = transform.InverseTransformPoint(hinge),
                ClosedDirLocal = transform.InverseTransformDirection(closedDir),
                RotateSign = Vector3.Dot(turned, Normal) > 0f ? 1f : -1f,
                TowardPositiveSwing = Vector2.Dot(perpendicular, n2) > 0f ? 1 : -1
            };
        }

        public static bool IsAlive(IDoorBody body)
        {
            if (body == null)
            {
                return false;
            }

            if (body is Object unityObj)
            {
                return unityObj != null;
            }

            return true;
        }

        private void PruneDeadBodies()
        {
            for (int i = bodies.Count - 1; i >= 0; i--)
            {
                if (!IsAlive(bodies[i]))
                {
                    bodies.RemoveAt(i);
                }
            }

            if (!IsAlive(peeker))
            {
                peeker = null;
                peekSide = 0;
            }

            if (!IsAlive(heldPusher))
            {
                heldPusher = null;
                heldUntil = 0f;
            }
        }

        private void IgnorePlayerCollisionWithOniBlocker(IDoorBody b)
        {
            if (turnstileOniBlocker == null) return;
            if (b is PlayerController pc)
            {
                foreach (Collider col in pc.BodyColliders)
                {
                    if (col != null)
                    {
                        Physics.IgnoreCollision(col, turnstileOniBlocker, true);
                    }
                }
            }
        }

        public void SetBodies(IEnumerable<IDoorBody> doorBodies)
        {
            bodies.Clear();
            if (doorBodies != null)
            {
                foreach (IDoorBody b in doorBodies)
                {
                    if (IsAlive(b) && !bodies.Contains(b))
                    {
                        bodies.Add(b);
                        IgnorePlayerCollisionWithOniBlocker(b);
                    }
                }
            }
        }

        public void AddBody(IDoorBody who)
        {
            if (IsAlive(who) && !bodies.Contains(who))
            {
                bodies.Add(who);
                IgnorePlayerCollisionWithOniBlocker(who);
            }
        }

        public void RemoveBody(IDoorBody who)
        {
            bodies.Remove(who);
            if (peeker == who)
            {
                peeker = null;
            }

            if (heldPusher == who)
            {
                heldPusher = null;
            }
        }

        public void SetPeek(IDoorBody who, int side, bool on)
        {
            if (on)
            {
                peeker = who;
                peekSide = side;
            }
            else if (peeker == who)
            {
                peeker = null;
                peekSide = 0;
            }
        }

        public void ForceClose()
        {
            if (Model == null)
            {
                return;
            }

            Model.Reset();
            heldUntil = 0f;
            ForgetKicks();
            heldPusher = null;
            peeker = null;
            peekSide = 0;
            foreach (Leaf leaf in leaves)
            {
                leaf.Body.angularVelocity = Vector3.zero;
                leaf.Body.linearVelocity = Vector3.zero;
                leaf.Pivot.rotation = transform.rotation;
                leaf.Body.rotation = transform.rotation;
                leaf.Angle = 0f;
                leaf.Contacts.Points.Clear();
            }

            SetSolid(false);
            UpdateBarricadeVisual();
            Physics.SyncTransforms();
        }

        /// <summary>The door runs in the physics step: the rules read where the leaves are, the hinge motors say where they should go.</summary>
        private void FixedUpdate()
        {
            if (GrayboxGame.Instance != null && GrayboxGame.Instance.IsPaused)
            {
                return;
            }

            UpdateSwing();
        }

        private void Update()
        {
            if (GrayboxGame.Instance != null && GrayboxGame.Instance.IsPaused)
            {
                return;
            }

            if (Kind == DoorKind.TurnstileGate)
            {
                UpdateTurnstile();
                return;
            }

            if (Kind == DoorKind.RollupGrate)
            {
                UpdateRollupGrate();
                return;
            }

            if (Kind == DoorKind.BulkheadDoor)
            {
                UpdateBulkheadDoor();
                return;
            }
        }

        /// <summary>
        /// A swinging door runs in the physics step (D-061): the rules turn it and the kinematic leaves are moved there in
        /// the same step, so what the rules say, what rays hit and what bodies meet are one pose at every frame.
        /// </summary>
        private void UpdateSwing()
        {
            if (Model == null || leaves.Count == 0)
            {
                return;
            }

            LinkFrame();
            if (IsSealed)
            {
                // Locked shut: the hinge limits hold the leaves, so no rule turns them and nobody pushes or peeks.
                return;
            }

            PruneDeadBodies();

            DoorPush push = FindPush(out IDoorBody pusher);
            if (pusher != null)
            {
                if (Model.PreviewPushSide(push.Side) != push.Side)
                {
                    if (Time.time < heldUntil && heldPusher != null)
                    {
                        // Someone else is holding the door open from the other side. This body fights it: it is an
                        // obstacle, not the pusher, and does not get credit for the noise or the drag.
                        push = heldPush;
                        pusher = heldPusher;
                    }
                    else
                    {
                        // The holder has gone; the new body takes over.
                        Model.ClearActiveSide();
                        Hold(push, pusher);
                    }
                }
                else
                {
                    Hold(push, pusher);
                }
            }
            else if (Time.time < heldUntil)
            {
                // A blocked pusher stops moving; keep treating it as pushing for a moment so a jam does not flicker.
                push = heldPush;
                pusher = heldPusher;
            }

            int swingToward = push.Side != 0 ? -push.Side : (peekSide != 0 ? -peekSide : System.Math.Sign(Model.Angle));
            float maxOpen = MaxOpenAngle(swingToward, pusher);

            // Every body that starts shouldering the door has it bang as loud as the bodies were moving.
            NoteNewPushers();
            if (pusher != null && System.Array.IndexOf(kicked, pusher, 0, kickedCount) >= 0)
            {
                push.Loudness = Mathf.Max(push.Loudness, impactLoudness);
            }

            MeasureLeaves();
            float measured = 0f;
            foreach (Leaf leaf in leaves)
            {
                if (Mathf.Abs(leaf.Angle) > Mathf.Abs(measured))
                {
                    measured = leaf.Angle;
                }
            }

            Model.Tick(Time.fixedDeltaTime, push, peekSide, maxOpen, AnyBodyInDoorway(), measured);
            if (Model.IsClosed && push.Side == 0)
            {
                ForgetKicks();
            }

            if (Model.TryTakeNoise(out float loudness))
            {
                IDoorBody source = pusher ?? peeker;
                noiseLog?.Add(RoomA, RoomB, loudness, Midpoint, source);
            }

            DriveLeaves(pusher, push);
            bool solidChanged = SetSolid(Model.IsJammed && !AnyBodyInsideLeaves());
            UpdateLeafContacts();

            // Auto-sync of transforms is off in this project, so tell physics now or rays and movement see an old pose.
            if (solidChanged)
            {
                Physics.SyncTransforms();
            }
        }

        private void ForgetKicks()
        {
            System.Array.Clear(kicked, 0, kicked.Length);
            kickedCount = 0;
            impactLoudness = 0f;
        }

        private void Hold(DoorPush push, IDoorBody pusher)
        {
            heldPush = push;
            heldPusher = pusher;
            heldUntil = Time.time + PushHoldSeconds;
            if (pusher is PlayerController player)
            {
                player.LastDoorPushTime = Time.time;
            }
        }

        private DoorPush FindPush(out IDoorBody pusher)
        {
            pusher = null;
            DoorPush best = default;
            foreach (IDoorBody body in bodies)
            {
                if (!IsAlive(body) || !IsPushing(body, out int side))
                {
                    continue;
                }

                if (pusher == null || body.PushLoudness > best.Loudness)
                {
                    pusher = body;
                    best = new DoorPush { Side = side, Loudness = body.PushLoudness };
                }
            }

            return best;
        }

        /// <summary>Close to the door and heading into it, by what it carries or what it presses with.</summary>
        private bool IsPushing(IDoorBody body, out int side)
        {
            side = 0;
            if (!IsAlive(body))
            {
                return false;
            }

            Vector3 relative = body.Position - Midpoint;
            relative.y = 0f;
            float maxRadius = (body is OniController) ? 1.6f : PushRadius;
            if (relative.magnitude > maxRadius)
            {
                return false;
            }

            float across = Vector3.Dot(relative, Normal);
            float sign = Mathf.Sign(across);
            float approach = Mathf.Min(Vector3.Dot(body.Velocity, Normal) * sign, Vector3.Dot(body.Pressing, Normal) * sign);
            if (approach > -PushApproachSpeed)
            {
                return false;
            }

            side = across >= 0f ? 1 : -1;
            return true;
        }

        /// <summary>
        /// Every body that starts shouldering the door is noted once, until the door has closed again: the bang is as loud as the
        /// loudest of them. The momentum it gives up is the contact with the leaf, the physics engine's.
        /// </summary>
        private void NoteNewPushers()
        {
            for (int i = 0; i < kickedCount; i++)
            {
                if (!IsAlive(kicked[i]))
                {
                    kicked[i] = kicked[--kickedCount];
                    kicked[kickedCount] = null;
                    i--;
                }
            }

            foreach (IDoorBody body in bodies)
            {
                if (!IsAlive(body) || kickedCount >= kicked.Length || System.Array.IndexOf(kicked, body, 0, kickedCount) >= 0 ||
                    !IsPushing(body, out _))
                {
                    continue;
                }

                kicked[kickedCount++] = body;
                impactLoudness = Mathf.Max(impactLoudness, body.PushLoudness);
            }
        }

        /// <summary>How fast the body is heading into the door, by what it carries or presses with, whichever is less.</summary>
        private float ApproachSpeed(IDoorBody body)
        {
            Vector3 relative = body.Position - Midpoint;
            float sign = Mathf.Sign(Vector3.Dot(relative, Normal));
            return Mathf.Max(0f, -Mathf.Min(Vector3.Dot(body.Velocity, Normal) * sign, Vector3.Dot(body.Pressing, Normal) * sign));
        }

        /// <summary>
        /// Which leaves the body meets and how far from each hinge: the leaf spans half the opening each side of the
        /// middle, hinged at the posts; the arm is measured along the door to the leaf's span nearest the body.
        /// </summary>
        private bool LeafReach(IDoorBody body, out float r1, out float r2, out bool touches1, out bool touches2)
        {
            float half = Definition.OpeningWidth * 0.5f;
            float along = Vector3.Dot(body.Position - Midpoint, Direction);
            float reach = half * 0.5f + body.Radius;
            touches1 = Mathf.Abs(along + half * 0.5f) <= reach;
            touches2 = Mathf.Abs(along - half * 0.5f) <= reach;
            r1 = Mathf.Clamp(along, -half, 0f) + half;
            r2 = half - Mathf.Clamp(along, 0f, half);
            return touches1 || touches2;
        }

        /// <summary>Smallest opening any body on the swing side leaves; <see cref="DoorDefinition.MaxAngle"/> when clear.</summary>
        private float MaxOpenAngle(int swingToward, IDoorBody pusher)
        {
            float limit = Definition.MaxAngle;
            if (swingToward == 0)
            {
                return limit;
            }

            foreach (IDoorBody body in bodies)
            {
                if (!IsAlive(body) || body == pusher || body == peeker)
                {
                    continue;
                }

                // If an oni is pushing the door, another ally oni should not jam the door
                if (pusher is OniController && body is OniController)
                {
                    continue;
                }

                foreach (Leaf leaf in leaves)
                {
                    limit = Mathf.Min(limit, DoorGeometry.MaxClearAngle(
                        leaf.Hinge.x, leaf.Hinge.z, leaf.ClosedDir.x, leaf.ClosedDir.z, leafLength,
                        body.Position.x, body.Position.z, body.Radius,
                        leaf.TowardPositiveSwing * swingToward, Definition.MaxAngle));
                }
            }

            return limit;
        }

        /// <summary>Someone's body is in the opening itself (within its radius of the door plane), so the leaves must not swing back onto them.</summary>
        private bool AnyBodyInDoorway()
        {
            foreach (IDoorBody who in bodies)
            {
                if (!IsAlive(who))
                {
                    continue;
                }

                Vector3 relative = who.Position - Midpoint;
                relative.y = 0f;
                float across = Mathf.Abs(Vector3.Dot(relative, Normal));
                float along = Mathf.Abs(Vector3.Dot(relative, Direction));
                if (across < who.Radius + LeafThickness * 0.5f + 0.1f && along < Definition.OpeningWidth * 0.5f + who.Radius)
                {
                    return true;
                }
            }

            return false;
        }

        private readonly Dictionary<IDoorBody, Collider[]> bodyColliders = new Dictionary<IDoorBody, Collider[]>();
        private readonly Dictionary<IDoorBody, int> bodyVersions = new Dictionary<IDoorBody, int>();
        private readonly Dictionary<(IDoorBody, Collider), bool> leafIgnored = new Dictionary<(IDoorBody, Collider), bool>();

        /// <summary>A body clearly inside a leaf's line passes through that leaf until it is out; every other body collides with it.</summary>
        private void UpdateLeafContacts()
        {
            foreach (IDoorBody who in bodies)
            {
                if (!IsAlive(who) || !(who is Component component))
                {
                    continue;
                }

                // An oni's colliders change with its archetype (chest armour, arms): the list is read again when they do.
                int version = who is OniController oniBody ? oniBody.ColliderVersion : 0;
                if (!bodyColliders.TryGetValue(who, out Collider[] colliders) || bodyVersions.TryGetValue(who, out int known) && known != version)
                {
                    colliders = component.GetComponentsInChildren<Collider>(true);
                    bodyColliders[who] = colliders;
                    bodyVersions[who] = version;
                    foreach (Leaf each in leaves)
                    {
                        // Start over with the new list: nothing ignored, so the usual rule below ignores what it should.
                        if (leafIgnored.TryGetValue((who, each.Collider), out bool wasIgnored) && wasIgnored)
                        {
                            foreach (Collider other in colliders)
                            {
                                if (other != null && !other.isTrigger)
                                {
                                    Physics.IgnoreCollision(other, each.Collider, false);
                                }
                            }
                        }

                        leafIgnored.Remove((who, each.Collider));
                    }
                }

                foreach (Leaf leaf in leaves)
                {
                    bool inside = IsInsideLeaf(who, leaf);
                    leafIgnored.TryGetValue((who, leaf.Collider), out bool was);
                    if (inside == was)
                    {
                        continue;
                    }

                    leafIgnored[(who, leaf.Collider)] = inside;
                    foreach (Collider each in colliders)
                    {
                        if (each != null && !each.isTrigger)
                        {
                            Physics.IgnoreCollision(each, leaf.Collider, inside);
                        }
                    }
                }
            }
        }

        private bool IsInsideLeaf(IDoorBody who, Leaf leaf)
        {
            Vector3 tip = leaf.Hinge + leaf.Pivot.rotation * leaf.ClosedDirLocal * leafLength;
            Vector3 segment = tip - leaf.Hinge;
            Vector3 toBody = who.Position - leaf.Hinge;
            segment.y = 0f;
            toBody.y = 0f;
            float t = Mathf.Clamp01(Vector3.Dot(toBody, segment) / Mathf.Max(0.0001f, segment.sqrMagnitude));

            // Resting against a solid leaf sits at about one radius; only count someone clearly inside it.
            return (toBody - segment * t).magnitude < who.Radius * 0.6f;
        }

        /// <summary>True if any body is clearly inside a leaf's swept line; solid leaves there would shove or trap it.</summary>
        private bool AnyBodyInsideLeaves()
        {
            foreach (IDoorBody who in bodies)
            {
                if (!IsAlive(who))
                {
                    continue;
                }

                foreach (Leaf leaf in leaves)
                {
                    Vector3 tip = leaf.Hinge + leaf.Pivot.rotation * leaf.ClosedDirLocal * leafLength;
                    Vector3 segment = tip - leaf.Hinge;
                    Vector3 toBody = who.Position - leaf.Hinge;
                    segment.y = 0f;
                    toBody.y = 0f;
                    float t = Mathf.Clamp01(Vector3.Dot(toBody, segment) / Mathf.Max(0.0001f, segment.sqrMagnitude));

                    // Resting against a solid leaf sits at about one radius; only count someone clearly inside it.
                    if ((toBody - segment * t).magnitude < who.Radius * 0.6f)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>Puts both leaves at this angle (the door model's sign) at rest, e.g. to start a test or a scene with the door open.</summary>
        public void PlaceLeaves(float modelAngle)
        {
            foreach (Leaf leaf in leaves)
            {
                leaf.Body.linearVelocity = Vector3.zero;
                leaf.Body.angularVelocity = Vector3.zero;
                Quaternion turn = transform.rotation * Quaternion.AngleAxis(modelAngle * leaf.RotateSign, Vector3.up);
                leaf.Pivot.rotation = turn;
                leaf.Body.rotation = turn;
                leaf.Angle = modelAngle;
            }

            Physics.SyncTransforms();
        }

        private static float HingeInertia(Leaf leaf)
        {
            Rigidbody body = leaf.Body;
            Quaternion principal = body.transform.rotation * body.inertiaTensorRotation;
            Vector3 tensor = body.inertiaTensor;
            Vector3 up = Vector3.up;
            float about = tensor.x * Mathf.Pow(Vector3.Dot(up, principal * Vector3.right), 2f)
                          + tensor.y * Mathf.Pow(Vector3.Dot(up, principal * Vector3.up), 2f)
                          + tensor.z * Mathf.Pow(Vector3.Dot(up, principal * Vector3.forward), 2f);
            Vector3 offset = body.worldCenterOfMass - leaf.Hinge;
            offset.y = 0f;
            return about + body.mass * offset.sqrMagnitude;
        }

        private bool frameLinked;

        /// <summary>The floor colliders of the whole map (set by the builder): leaves do not collide with them.</summary>
        public IReadOnlyList<Collider> Floors;

        /// <summary>
        /// The leaves hang on the frame: the hinge sits inside the post and the two leaves overlap at the middle (the astragal),
        /// so every fixed collider the closed leaf overlaps (post, beam) and the other leaf do not collide with it. Everything
        /// else, the bodies and the props, does. Done once, on the first step, when the frame exists.
        /// </summary>
        private void LinkFrame()
        {
            if (frameLinked)
            {
                return;
            }

            frameLinked = true;
            Physics.SyncTransforms();

            // A leaf hangs a hair above the floor and never needs it: it ignores every floor of the map, not just the ones under it now
            // (rooms move, and a floor that comes up to the door would otherwise hold the leaf shut).
            if (Floors != null)
            {
                foreach (Leaf leaf in leaves)
                {
                    foreach (Collider floorCollider in Floors)
                    {
                        if (floorCollider != null)
                        {
                            Physics.IgnoreCollision(leaf.Collider, floorCollider, true);
                        }
                    }
                }
            }

            for (int i = 0; i < leaves.Count; i++)
            {
                for (int j = i + 1; j < leaves.Count; j++)
                {
                    Physics.IgnoreCollision(leaves[i].Collider, leaves[j].Collider, true);
                }
            }

            foreach (Leaf leaf in leaves)
            {
                BoxCollider box = (BoxCollider)leaf.Collider;
                Vector3 half = Vector3.Scale(box.size, box.transform.lossyScale) * 0.5f;
                Collider[] hits = Physics.OverlapBox(box.transform.TransformPoint(box.center), half, box.transform.rotation, GrayboxLayers.Queries, QueryTriggerInteraction.Ignore);
                foreach (Collider hit in hits)
                {
                    bool fixedFrame = hit.attachedRigidbody == null || hit.attachedRigidbody.isKinematic;
                    bool otherLeaf = false;
                    foreach (Leaf each in leaves)
                    {
                        otherLeaf |= each != leaf && each.Collider == hit;
                    }

                    if (hit != leaf.Collider && (fixedFrame || otherLeaf))
                    {
                        Physics.IgnoreCollision(leaf.Collider, hit, true);
                    }
                }
            }
        }

        /// <summary>Reads where each leaf is, in the door model's sign.</summary>
        private void MeasureLeaves()
        {
            foreach (Leaf leaf in leaves)
            {
                float yaw = Mathf.DeltaAngle(transform.eulerAngles.y, leaf.Body.rotation.eulerAngles.y);
                leaf.Angle = yaw / leaf.RotateSign;
            }
        }

        /// <summary>
        /// A door opens only by contact: a body (or a prop) that leans on a leaf turns it, nothing else (D-059). What the leaf
        /// feels besides is the closer, a double-acting spring hinge, torque = -k theta - c omega about the hinge (theta in radians
        /// from shut): k is the stiffness that closes a full opening in <see cref="DoorDefinition.CloseSeconds"/> (<see cref="ClosingStiffness"/>), c is critical damping
        /// for the leaf's own inertia, 2 sqrt(k I). A peeker holds its leaf at the crack with a hand spring (the grip's, critically damped over
        /// <see cref="GripSpring.Seconds"/>) limited to the hand's hold force times its arm from the hinge.
        /// </summary>
        private void DriveLeaves(IDoorBody pusher, DoorPush push)
        {
            bool barricaded = Model.IsBarricaded;
            float dt = Time.fixedDeltaTime;
            bool peeking = push.Side == 0 && peekSide != 0 && peeker != null;
            IPushSource source = peeking ? peeker as IPushSource : null;
            float r1 = 0f, r2 = 0f;
            if (peeking)
            {
                LeafReach(peeker, out r1, out r2, out _, out _);
            }

            float k = ClosingStiffness;
            bool anyJam = false;
            for (int i = 0; i < leaves.Count; i++)
            {
                Leaf leaf = leaves[i];
                if (barricaded)
                {
                    if (!leaf.Body.isKinematic)
                    {
                        leaf.Body.isKinematic = true;
                    }

                    leaf.Body.rotation = transform.rotation;
                    continue;
                }

                if (leaf.Body.isKinematic)
                {
                    leaf.Body.isKinematic = false;
                }

                float yaw = Mathf.DeltaAngle(transform.eulerAngles.y, leaf.Body.rotation.eulerAngles.y) * Mathf.Deg2Rad;
                float c = 2f * Mathf.Sqrt(k * leaf.Inertia);
                float closing = -k * yaw - c * leaf.Body.angularVelocity.y;
                leaf.Body.AddTorque(Vector3.up * closing, ForceMode.Force);

                // The hand: the same critically damped spring as every grip (GripSpring.Seconds), about the hinge, its torque no more
                // than the hold force times the arm.
                if (peeking && source != null)
                {
                    float omega = 1f / GripSpring.Seconds;
                    float limit = source.HoldForce / 2f * (i == 0 ? r1 : r2);
                    float wantedYaw = Model.TargetAngle * leaf.RotateSign * Mathf.Deg2Rad;
                    float hold = leaf.Inertia * omega * omega * (wantedYaw - yaw) - 2f * leaf.Inertia * omega * leaf.Body.angularVelocity.y;
                    leaf.Body.AddTorque(Vector3.up * Mathf.Clamp(hold, -limit, limit), ForceMode.Force);
                }

                // Jammed: the door is being pushed open and something other than the pusher holds a leaf back.
                float wantsOpen = push.Side != 0 ? Mathf.Sign(Model.TargetAngle - leaf.Angle) : 0f;
                anyJam |= LeafIsBlocked(leaf, wantsOpen);
                leaf.Contacts.Points.Clear();
            }

            Model.SetPhysicalJam(anyJam);
        }

        /// <summary>
        /// Closer stiffness (N*m per radian): the spring that, critically damped on the leaf's inertia, closes a leaf from
        /// <see cref="DoorDefinition.MaxAngle"/> to under <see cref="DoorDefinition.ClosedDegrees"/> in
        /// <see cref="DoorDefinition.CloseSeconds"/>: k = I w^2, w = x / T, where (1 + x) exp(-x) is the angle ratio.
        /// </summary>
        public float ClosingStiffness
        {
            get
            {
                float omega = CriticalSettle(Definition.ClosedDegrees / Definition.MaxAngle) / Definition.CloseSeconds;
                return LeafInertia(0) * omega * omega;
            }
        }

        /// <summary>
        /// Seconds the closer takes to bring a leaf at rest at <paramref name="fromDegrees"/> to under <paramref name="toDegrees"/>:
        /// critically damped, theta = theta0 (1 + w t) exp(-w t) with w = sqrt(k / I).
        /// </summary>
        public float ClosingSeconds(float fromDegrees, float toDegrees)
        {
            float omega = Mathf.Sqrt(ClosingStiffness / LeafInertia(0));
            return CriticalSettle(Mathf.Clamp01(toDegrees / Mathf.Max(toDegrees, fromDegrees))) / omega;
        }

        /// <summary>
        /// Where a peeker's hand holds the leaf (degrees from shut): the hand is a spring of stiffness I / GripSpring.Seconds^2
        /// and the closer pulls back with k theta, so it settles at PeekAngle * k_hand / (k_hand + k).
        /// </summary>
        public float HeldPeekAngle
        {
            get
            {
                float hand = LeafInertia(0) / (GripSpring.Seconds * GripSpring.Seconds);
                return Definition.PeekAngle * hand / (hand + ClosingStiffness);
            }
        }

        /// <summary>The x (= w t) at which a critically damped return from rest, (1 + x) exp(-x), has fallen to <paramref name="ratio"/>.</summary>
        public static float CriticalSettle(float ratio)
        {
            float lo = 0f, hi = 40f;
            for (int n = 0; n < 60; n++)
            {
                float mid = 0.5f * (lo + hi);
                if ((1f + mid) * Mathf.Exp(-mid) > ratio) lo = mid; else hi = mid;
            }

            return hi;
        }

        /// <summary>Damping (N*m*s per radian) of leaf <paramref name="index"/>: critical for its own inertia.</summary>
        public float ClosingDamping(int index) => 2f * Mathf.Sqrt(ClosingStiffness * LeafInertia(index));

        /// <summary>
        /// True when the leaf is driven one way and something it touched in the last step pushes back: a contact whose normal
        /// points against the way the leaf moves at that point.
        /// </summary>
        private bool LeafIsBlocked(Leaf leaf, float direction)
        {
            if (direction == 0f)
            {
                return false;
            }

            foreach ((Vector3 point, Vector3 normal) in leaf.Contacts.Points)
            {
                Vector3 arm = point - leaf.Hinge;
                arm.y = 0f;
                // The point moves along up x arm times the yaw rate (model sign * rotate sign).
                Vector3 tangent = Vector3.Cross(Vector3.up, arm).normalized * (direction * leaf.RotateSign);
                if (Vector3.Dot(normal, tangent) < -0.5f)
                {
                    return true;
                }
            }

            return false;
        }

        private bool SetSolid(bool value)
        {
            if (solid == value)
            {
                return false;
            }

            solid = value;
            foreach (Leaf leaf in leaves)
            {
            }

            return true;
        }

        public void BuildTurnstile(
            DoorDefinition definition, RoomId a, RoomId b, Vector3 midpoint, Vector3 direction, Vector3 normal,
            float wallHeight, DoorNoiseLog log)
        {
            Kind = DoorKind.TurnstileGate;
            Definition = definition;
            RoomA = a;
            RoomB = b;
            noiseLog = log;
            transform.position = midpoint;
            transform.rotation = Quaternion.LookRotation(normal.normalized, Vector3.up);
            SetAxes(direction, normal);

            Material steelMat = MakeSteelMaterial("Mat_TurnstileSteel", new Color(0.22f, 0.25f, 0.28f));
            Material greenLed = MakeEmissiveMaterial("Mat_TurnstileGreen", new Color(0.1f, 0.95f, 0.3f));
            Material redLed = MakeEmissiveMaterial("Mat_TurnstileRed", new Color(0.95f, 0.15f, 0.15f));

            float halfWidth = 0.95f;
            float height = 2.4f;

            // Frame Left & Right Posts
            CreateCylinder("Post_L", new Vector3(-halfWidth, height * 0.5f, 0f), new Vector3(0.1f, height * 0.5f, 0.1f), steelMat, true, default, transform);
            CreateCylinder("Post_R", new Vector3(halfWidth, height * 0.5f, 0f), new Vector3(0.1f, height * 0.5f, 0.1f), steelMat, true, default, transform);

            // Overhead Ratchet Housing Box
            CreateCube("HeaderBox", new Vector3(0f, height + 0.15f, 0f), new Vector3(halfWidth * 2f + 0.1f, 0.3f, 0.6f), steelMat, true, default, transform);

            // Status LED indicators
            // Entrance (Room A side, -Z in local coords since forward = +Normal = +Z)
            CreateCube("Indicator_Entry", new Vector3(0f, height + 0.15f, -0.31f), new Vector3(0.32f, 0.14f, 0.02f), greenLed, false, default, transform);
            // Exit (Room B side, +Z in local coords)
            CreateCube("Indicator_ExitLocked", new Vector3(0f, height + 0.15f, 0.31f), new Vector3(0.32f, 0.14f, 0.02f), redLed, false, default, transform);

            // Stationary Comb Barrier on -X side (blocks non-transit half of doorway)
            float combWidth = 0.82f;
            for (int i = 0; i < 5; i++)
            {
                float barY = 0.35f + i * 0.42f;
                CreateCylinder("Comb_Bar_" + i, new Vector3(-combWidth * 0.5f, barY, 0f), new Vector3(0.035f, combWidth * 0.5f, 0.035f), steelMat, true, Quaternion.Euler(0f, 0f, 90f), transform);
            }

            // Outer Curved Cage on the pass-through quadrant (+X side)
            float cageRadius = 0.72f;
            int cageBarCount = 5;
            for (int i = 0; i <= cageBarCount; i++)
            {
                float angle = -75f + (150f / cageBarCount) * i;
                float rad = angle * Mathf.Deg2Rad;
                Vector3 barPos = new Vector3(cageRadius * Mathf.Cos(rad), height * 0.5f, cageRadius * Mathf.Sin(rad));
                CreateCylinder("Cage_Bar_" + i, barPos, new Vector3(0.035f, height * 0.5f, 0.035f), steelMat, true, default, transform);
            }

            // Central Rotor
            GameObject rotorObj = new GameObject("TurnstileRotor");
            rotorObj.transform.SetParent(transform, false);
            rotorObj.transform.localPosition = Vector3.zero;
            turnstileRotor = rotorObj.transform;

            // Rotor Center Shaft
            CreateCylinder("Shaft", new Vector3(0f, height * 0.5f, 0f), new Vector3(0.08f, height * 0.5f, 0.08f), steelMat, false, Quaternion.identity, turnstileRotor);

            // 4 Radial Wings (at 0, 90, 180, 270 degrees)
            float armLen = 0.62f;
            for (int w = 0; w < 4; w++)
            {
                float wingAngle = w * 90f;
                Quaternion wingRot = Quaternion.Euler(0f, wingAngle, 0f);
                for (int barIdx = 0; barIdx < 4; barIdx++)
                {
                    float barY = 0.38f + barIdx * 0.45f;
                    Vector3 localArm = wingRot * new Vector3(armLen * 0.5f, 0f, 0f);
                    localArm.y = barY;
                    CreateCylinder("Wing_" + w + "_Bar_" + barIdx, localArm, new Vector3(0.035f, armLen * 0.5f, 0.035f), steelMat, true, wingRot * Quaternion.Euler(0f, 0f, 90f), turnstileRotor);
                }
            }

            // Oni Blocker: Solid collider blocking Oni from entering the human-sized turnstile cage
            GameObject oniObj = new GameObject("Wall_OniTurnstileBarrier");
            oniObj.transform.SetParent(transform, false);
            oniObj.transform.localPosition = new Vector3(0f, height * 0.5f, 0f);
            BoxCollider oniCol = oniObj.AddComponent<BoxCollider>();
            oniCol.size = new Vector3(2.0f, height, 0.6f);
            oniObj.layer = GrayboxLayers.TallWall;
            turnstileOniBlocker = oniCol;
            turnstileBars.Clear();
            foreach (Collider bar in GetComponentsInChildren<Collider>(true))
            {
                if (bar != oniCol)
                {
                    turnstileBars.Add(bar);
                }
            }
        }

        private void UpdateTurnstile()
        {
            PruneDeadBodies();
            UpdateTurnstilePassage();

            PlayerController targetPlayer = null;
            float closestDist = float.MaxValue;

            for (int i = 0; i < bodies.Count; i++)
            {
                IDoorBody b = bodies[i];
                if (b is PlayerController pc)
                {
                    float d = Vector3.Distance(pc.transform.position, Midpoint);
                    if (d < 2.2f && d < closestDist)
                    {
                        closestDist = d;
                        targetPlayer = pc;
                    }
                }
            }

            if (targetPlayer != null)
            {
                IgnorePlayerCollisionWithOniBlocker(targetPlayer);
                Vector3 localPos = transform.InverseTransformPoint(targetPlayer.transform.position);
                // What the player presses with, not what it achieves: the bars stop the body until the rotor turns.
                float fwdVel = Vector3.Dot(((IDoorBody)targetPlayer).Pressing, Normal);

                // Player entering from Room A side (-Z) and pushing towards +Z
                if (localPos.z < 0.25f && localPos.z > -1.4f && fwdVel > 0.02f)
                {
                    float pushSpeed = Mathf.Clamp(fwdVel * 125f, 70f, 260f);
                    turnstileAngle += pushSpeed * Time.deltaTime;
                    if (turnstileRotor != null)
                    {
                        turnstileRotor.localRotation = Quaternion.Euler(0f, turnstileAngle, 0f);
                    }

                    if (turnstileAngle - lastRatchetClickAngle >= 45f)
                    {
                        lastRatchetClickAngle = turnstileAngle;
                        noiseLog?.Add(RoomA, RoomB, 0.45f, Midpoint, targetPlayer);
                        if (GrayboxAudio.Instance != null)
                        {
                            GrayboxAudio.Instance.PlayLockpickTick();
                        }
                    }
                }
                // When player emerges into Room B (+Z), smoothly complete rotation to nearest 90 deg detent
                else if (localPos.z >= 0.25f)
                {
                    float targetDetent = Mathf.Ceil(turnstileAngle / 90f) * 90f;
                    if (targetDetent - turnstileAngle > 0.5f)
                    {
                        turnstileAngle = Mathf.MoveTowards(turnstileAngle, targetDetent, 180f * Time.deltaTime);
                        if (turnstileRotor != null)
                        {
                            turnstileRotor.localRotation = Quaternion.Euler(0f, turnstileAngle, 0f);
                        }

                        if (Mathf.Abs(targetDetent - turnstileAngle) <= 0.5f && GrayboxAudio.Instance != null)
                        {
                            GrayboxAudio.Instance.PlayDoorBarricade();
                        }
                    }
                }
            }
        }

        /// <summary>
        /// One way: a player pressing in from the entry side (room A, -Z) passes through the bars until it is clear on the far
        /// side; from the exit side the bars stay solid. Without this the wings stop the body before the rotor can turn.
        /// </summary>
        private void UpdateTurnstilePassage()
        {
            for (int i = 0; i < bodies.Count; i++)
            {
                if (!(bodies[i] is PlayerController pc))
                {
                    continue;
                }

                Vector3 local = transform.InverseTransformPoint(pc.transform.position);
                bool inGate = Mathf.Abs(local.x) < 1.1f && local.z > -1.4f && local.z < TurnstileClearZ;
                bool passing = turnstilePassing.Contains(pc);
                if (!passing && inGate && local.z < 0f && Vector3.Dot(((IDoorBody)pc).Pressing, Normal) > 0.02f)
                {
                    passing = true;
                    turnstilePassing.Add(pc);
                    SetBarsIgnored(pc, true);
                }
                else if (passing && (!inGate || (local.z < -0.9f && Vector3.Dot(((IDoorBody)pc).Pressing, Normal) <= 0f)))
                {
                    // Out the far side, or backed out of the entry: the bars are solid for this player again.
                    turnstilePassing.Remove(pc);
                    SetBarsIgnored(pc, false);
                }
                else if (passing)
                {
                    // Re-applied every frame: a teleport or a disabled controller resets ignored pairs.
                    SetBarsIgnored(pc, true);
                }
            }
        }

        /// <summary>Far enough past the gate (local +Z) that the body clears every bar.</summary>
        private const float TurnstileClearZ = 1.1f;

        private void SetBarsIgnored(PlayerController pc, bool ignored)
        {
            if (pc == null)
            {
                return;
            }

            foreach (Collider body in pc.BodyColliders)
            {
                if (body == null)
                {
                    continue;
                }

                foreach (Collider bar in turnstileBars)
                {
                    if (bar != null)
                    {
                        Physics.IgnoreCollision(body, bar, ignored);
                    }
                }
            }
        }

        public void BuildRollupGrate(
            DoorDefinition definition, RoomId a, RoomId b, Vector3 midpoint, Vector3 direction, Vector3 normal,
            float wallHeight, DoorNoiseLog log)
        {
            Kind = DoorKind.RollupGrate;
            Definition = definition;
            RoomA = a;
            RoomB = b;
            noiseLog = log;
            transform.position = midpoint;
            transform.rotation = Quaternion.LookRotation(normal.normalized, Vector3.up);
            SetAxes(direction, normal);

            Material steelMat = MakeSteelMaterial("Mat_GrateSteel", new Color(0.24f, 0.27f, 0.30f));
            Material brassMat = MakeSteelMaterial("Mat_GrateBrass", new Color(0.85f, 0.65f, 0.20f));
            Material drumMat = MakeSteelMaterial("Mat_GrateDrum", new Color(0.18f, 0.20f, 0.22f));
            Material hazardMat = MakeEmissiveMaterial("Mat_GrateHazard", new Color(0.95f, 0.75f, 0.1f));

            float halfWidth = 0.95f;
            float height = 2.5f;

            // 1. Left and Right Vertical Guide Rails (U-Channels)
            CreateCube("Rail_L", new Vector3(-halfWidth, height * 0.5f, 0f), new Vector3(0.12f, height, 0.16f), steelMat, true, default, transform);
            CreateCube("Rail_R", new Vector3(halfWidth, height * 0.5f, 0f), new Vector3(0.12f, height, 0.16f), steelMat, true, default, transform);

            // 2. Top Cylindrical Drum Roll Housing Box (Ceiling Canister)
            CreateCylinder("Drum_Canister", new Vector3(0f, height + 0.12f, 0f), new Vector3(0.22f, halfWidth + 0.05f, 0.22f), drumMat, true, Quaternion.Euler(0f, 0f, 90f), transform);

            // 3. Side Mechanical Gearbox (Right rail, waist height y = 1.05m)
            CreateCube("Gearbox_Housing", new Vector3(halfWidth + 0.08f, 1.05f, 0f), new Vector3(0.18f, 0.32f, 0.26f), steelMat, true, default, transform);
            // Brass crank sockets on both sides
            CreateCylinder("Gearbox_Socket_A", new Vector3(halfWidth + 0.08f, 1.05f, -0.14f), new Vector3(0.06f, 0.02f, 0.06f), brassMat, false, Quaternion.Euler(90f, 0f, 0f), transform);
            CreateCylinder("Gearbox_Socket_B", new Vector3(halfWidth + 0.08f, 1.05f, 0.14f), new Vector3(0.06f, 0.02f, 0.06f), brassMat, false, Quaternion.Euler(90f, 0f, 0f), transform);

            // 4. Moving Grate Root
            GameObject movingObj = new GameObject("Grate_MovingRoot");
            movingObj.transform.SetParent(transform, false);
            movingObj.transform.localPosition = Vector3.zero;
            grateMovingRoot = movingObj.transform;

            // Moving Grate Bars:
            // Top crossbar at y = 2.35f
            CreateCube("Crossbar_Top", new Vector3(0f, 2.35f, 0f), new Vector3(halfWidth * 2f - 0.08f, 0.06f, 0.06f), steelMat, false, default, grateMovingRoot);
            // Middle crossbar at y = 1.90f
            CreateCube("Crossbar_Mid", new Vector3(0f, 1.90f, 0f), new Vector3(halfWidth * 2f - 0.08f, 0.05f, 0.05f), steelMat, false, default, grateMovingRoot);
            // Bottom heavy reinforced footer beam at y = 1.45m
            CreateCube("Footer_Beam", new Vector3(0f, 1.45f, 0f), new Vector3(halfWidth * 2f - 0.08f, 0.08f, 0.08f), hazardMat, false, default, grateMovingRoot);

            // 9 Vertical Cold-Rolled Steel Bars (spaced across 1.68m)
            float rodSpan = 1.68f;
            int rodCount = 9;
            float rodStep = rodSpan / (rodCount - 1);
            float rodH = 2.35f - 1.45f;
            float rodMidY = 1.45f + rodH * 0.5f;
            for (int r = 0; r < rodCount; r++)
            {
                float rx = -rodSpan * 0.5f + r * rodStep;
                CreateCylinder("Grate_Rod_" + r, new Vector3(rx, rodMidY, 0f), new Vector3(0.035f, rodH * 0.5f, 0.035f), steelMat, false, default, grateMovingRoot);
            }

            // Grate Solid Collider (Spans from y = 1.45m up to y = 2.55m; leaving 0m..1.45m clear for crouch-walk & sliding!)
            GameObject colObj = new GameObject("Wall_Grate_Collider");
            colObj.transform.SetParent(grateMovingRoot, false);
            colObj.transform.localPosition = new Vector3(0f, 2.00f, 0f);
            BoxCollider grateCol = colObj.AddComponent<BoxCollider>();
            grateCol.size = new Vector3(halfWidth * 2f - 0.05f, 1.10f, 0.40f);
            colObj.layer = GrayboxLayers.TallWall;
        }

        private void UpdateRollupGrate()
        {
            if (IsGrateLifted) return;

            PlayerRig closestRig = null;
            PlayerController closestPc = null;
            float closestDist = float.MaxValue;

            PruneDeadBodies();
            for (int i = 0; i < bodies.Count; i++)
            {
                if (bodies[i] is PlayerController pc)
                {
                    float d = Vector3.Distance(pc.transform.position, Midpoint);
                    if (d < 2.5f && d < closestDist)
                    {
                        closestDist = d;
                        closestPc = pc;
                        closestRig = pc.GetComponent<PlayerRig>();
                    }
                }
            }

            if (closestRig == null && GrayboxGame.Instance != null && GrayboxGame.Instance.Players != null)
            {
                foreach (PlayerRig rig in GrayboxGame.Instance.Players)
                {
                    if (rig != null && rig.IsInPlay && rig.Controller != null)
                    {
                        float d = Vector3.Distance(rig.transform.position, Midpoint);
                        if (d < 2.5f && d < closestDist)
                        {
                            closestDist = d;
                            closestRig = rig;
                            closestPc = rig.Controller;
                        }
                    }
                }
            }

            if (closestRig != null)
            {
                bool hasCrank = closestRig.Inventory != null && closestRig.Inventory.HasKeyItem(PickupType.ManualCrank);
                bool isPressingE = Input.GetKey(KeyCode.E) || (closestPc != null && closestPc.CurrentFrame.Interact);

                if (hasCrank && isPressingE)
                {
                    crankInteractionTimer += Time.deltaTime;
                    grateLiftProgress = Mathf.Clamp01(crankInteractionTimer / CrankDuration);
                    if (grateMovingRoot != null)
                    {
                        grateMovingRoot.localPosition = Vector3.up * (grateLiftProgress * 1.35f);
                        Physics.SyncTransforms();
                    }

                    if (Time.time >= nextCrankSoundTime)
                    {
                        nextCrankSoundTime = Time.time + 0.22f;
                        if (GrayboxAudio.Instance != null)
                        {
                            GrayboxAudio.Instance.PlayLockpickTick();
                        }
                        noiseLog?.Add(RoomA, RoomB, 0.45f, Midpoint, closestPc);
                    }

                    if (grateLiftProgress >= 1.0f)
                    {
                        if (GrayboxAudio.Instance != null)
                        {
                            GrayboxAudio.Instance.PlayDoorBarricade();
                        }
                        noiseLog?.Add(RoomA, RoomB, 0.7f, Midpoint, closestPc);
                    }
                }
            }
        }

        public void SetBulkheadOpen(bool open)
        {
            if (Kind != DoorKind.BulkheadDoor) return;
            bulkheadTargetOpen = open;
            if (bulkheadSolidBarrier != null)
            {
                bulkheadSolidBarrier.enabled = !open;
            }
            if (rfidScreenMat != null)
            {
                rfidScreenMat.color = bulkheadTargetOpen ? new Color(0.2f, 1f, 0.4f) :
                    (RequiredKeycard == PickupType.RedKeycard ? new Color(1f, 0.2f, 0.25f) : new Color(0.1f, 0.8f, 1f));
                rfidScreenMat.SetColor("_EmissionColor", rfidScreenMat.color * 2.2f);
            }
        }

        public void RepairFuse()
        {
            if (Kind != DoorKind.BulkheadDoor) return;
            HasPower = true;
            if (fuseIndicatorMat != null)
            {
                fuseIndicatorMat.color = new Color(0.2f, 1f, 0.4f);
                fuseIndicatorMat.SetColor("_EmissionColor", fuseIndicatorMat.color * 2.2f);
            }
            if (rfidScreenMat != null)
            {
                rfidScreenMat.color = RequiredKeycard == PickupType.RedKeycard ? new Color(1f, 0.2f, 0.25f) : new Color(0.1f, 0.8f, 1f);
                rfidScreenMat.SetColor("_EmissionColor", rfidScreenMat.color * 2.2f);
            }
        }

        public void BuildBulkheadDoor(
            DoorDefinition definition, RoomId a, RoomId b, Vector3 midpoint, Vector3 direction, Vector3 normal,
            float wallHeight, DoorNoiseLog log, PickupType requiredKey = PickupType.BlueKeycard, bool requiresFuse = false)
        {
            Kind = DoorKind.BulkheadDoor;
            Definition = definition;
            RoomA = a;
            RoomB = b;
            noiseLog = log;
            RequiredKeycard = requiredKey;
            RequiresFuse = requiresFuse;
            HasPower = !requiresFuse;
            transform.position = midpoint;
            transform.rotation = Quaternion.LookRotation(normal.normalized, Vector3.up);
            SetAxes(direction, normal);

            Material steelMat = MakeSteelMaterial("Mat_BulkheadSteel", new Color(0.18f, 0.20f, 0.23f));
            Material frameMat = MakeSteelMaterial("Mat_BulkheadFrame", new Color(0.14f, 0.15f, 0.17f));
            Material pistonMat = MakeSteelMaterial("Mat_BulkheadPiston", new Color(0.72f, 0.75f, 0.80f));
            Material hazardMat = MakeEmissiveMaterial("Mat_BulkheadHazard", new Color(0.95f, 0.72f, 0.08f));

            Color rfidColor = !HasPower ? new Color(0.85f, 0.45f, 0.05f) :
                (RequiredKeycard == PickupType.RedKeycard ? new Color(1f, 0.2f, 0.25f) : new Color(0.1f, 0.8f, 1f));
            rfidScreenMat = MakeEmissiveMaterial("Mat_BulkheadRFID", rfidColor);
            fuseIndicatorMat = MakeEmissiveMaterial("Mat_BulkheadFuseLED", HasPower ? new Color(0.2f, 1f, 0.4f) : new Color(0.9f, 0.15f, 0.15f));

            float halfWidth = 0.98f;
            float height = 2.5f;

            // 1. Reinforced Outer Archway / Frame Posts
            CreateCube("DoorPost_Bulkhead_L", new Vector3(-halfWidth - 0.08f, height * 0.5f, 0f), new Vector3(0.18f, height, 0.28f), frameMat, true, default, transform);
            CreateCube("DoorPost_Bulkhead_R", new Vector3(halfWidth + 0.08f, height * 0.5f, 0f), new Vector3(0.18f, height, 0.28f), frameMat, true, default, transform);

            // Heavy Chamfered Overhead Lintel
            CreateCube("Wall_Bulkhead_Lintel", new Vector3(0f, height + 0.12f, 0f), new Vector3(halfWidth * 2f + 0.36f, 0.24f, 0.32f), frameMat, true, default, transform);
            // Threshold Sill on Floor
            CreateCube("Threshold_Sill", new Vector3(0f, 0.02f, 0f), new Vector3(halfWidth * 2f + 0.16f, 0.04f, 0.24f), frameMat, false, default, transform);

            // 2. Overhead Pneumatic Actuator Cylinder Housing
            CreateCylinder("Pneumatic_Housing", new Vector3(0f, height + 0.28f, 0f), new Vector3(0.11f, halfWidth + 0.05f, 0.11f), steelMat, false, Quaternion.Euler(0f, 0f, 90f), transform);

            // 3. RFID Card Access Reader Console (Mounted at left post, x = -1.05m, y = 1.25m)
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 consolePos = new Vector3(-halfWidth - 0.06f, 1.25f, side * 0.16f);
                CreateCube("RFID_Body_" + side, consolePos, new Vector3(0.14f, 0.26f, 0.06f), frameMat, false, default, transform);
                CreateCube("RFID_Screen_" + side, consolePos + new Vector3(0f, 0.02f, side * 0.035f), new Vector3(0.09f, 0.14f, 0.015f), rfidScreenMat, false, default, transform);
                CreateCube("RFID_Slot_" + side, consolePos + new Vector3(0f, -0.07f, side * 0.035f), new Vector3(0.08f, 0.015f, 0.015f), steelMat, false, default, transform);
            }

            // 4. Power Junction Box / Fuse Box (Mounted at right post, x = 1.05m, y = 1.25m)
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 boxPos = new Vector3(halfWidth + 0.06f, 1.25f, side * 0.16f);
                CreateCube("FuseBox_Body_" + side, boxPos, new Vector3(0.16f, 0.30f, 0.07f), steelMat, false, default, transform);
                CreateCube("FuseBox_LED_" + side, boxPos + new Vector3(0f, 0.08f, side * 0.04f), new Vector3(0.04f, 0.04f, 0.02f), fuseIndicatorMat, false, default, transform);
                CreateCube("FuseBox_Slot_" + side, boxPos + new Vector3(0f, -0.04f, side * 0.04f), new Vector3(0.07f, 0.12f, 0.02f), frameMat, false, default, transform);
            }

            // 5. Left Bi-Parting Door Leaf
            GameObject leftObj = new GameObject("Wall_Bulkhead_Leaf_L");
            leftObj.transform.SetParent(transform, false);
            leftObj.transform.localPosition = new Vector3(-0.47f, 1.25f, 0f);
            bulkheadLeftLeaf = leftObj.transform;

            CreateCube("Slab_L", Vector3.zero, new Vector3(0.95f, 2.45f, 0.14f), steelMat, false, default, bulkheadLeftLeaf);
            CreateCube("Rib_Top_L", new Vector3(0f, 0.85f, 0f), new Vector3(0.93f, 0.08f, 0.18f), frameMat, false, default, bulkheadLeftLeaf);
            CreateCube("Rib_Mid_L", new Vector3(0f, 0f, 0f), new Vector3(0.93f, 0.08f, 0.18f), frameMat, false, default, bulkheadLeftLeaf);
            CreateCube("Rib_Bot_L", new Vector3(0f, -0.85f, 0f), new Vector3(0.93f, 0.08f, 0.18f), frameMat, false, default, bulkheadLeftLeaf);
            CreateCube("Hazard_Trim_L", new Vector3(0.44f, 0f, 0f), new Vector3(0.06f, 2.43f, 0.15f), hazardMat, false, default, bulkheadLeftLeaf);
            CreateCylinder("Piston_L", new Vector3(0f, 1.35f, 0f), new Vector3(0.04f, 0.15f, 0.04f), pistonMat, false, Quaternion.Euler(0f, 0f, 90f), bulkheadLeftLeaf);

            BoxCollider colL = leftObj.AddComponent<BoxCollider>();
            colL.size = new Vector3(0.95f, 2.45f, 0.28f);
            leftObj.layer = GrayboxLayers.TallWall;

            // 6. Right Bi-Parting Door Leaf
            GameObject rightObj = new GameObject("Wall_Bulkhead_Leaf_R");
            rightObj.transform.SetParent(transform, false);
            rightObj.transform.localPosition = new Vector3(0.47f, 1.25f, 0f);
            bulkheadRightLeaf = rightObj.transform;

            CreateCube("Slab_R", Vector3.zero, new Vector3(0.95f, 2.45f, 0.14f), steelMat, false, default, bulkheadRightLeaf);
            CreateCube("Rib_Top_R", new Vector3(0f, 0.85f, 0f), new Vector3(0.93f, 0.08f, 0.18f), frameMat, false, default, bulkheadRightLeaf);
            CreateCube("Rib_Mid_R", new Vector3(0f, 0f, 0f), new Vector3(0.93f, 0.08f, 0.18f), frameMat, false, default, bulkheadRightLeaf);
            CreateCube("Rib_Bot_R", new Vector3(0f, -0.85f, 0f), new Vector3(0.93f, 0.08f, 0.18f), frameMat, false, default, bulkheadRightLeaf);
            CreateCube("Hazard_Trim_R", new Vector3(-0.44f, 0f, 0f), new Vector3(0.06f, 2.43f, 0.15f), hazardMat, false, default, bulkheadRightLeaf);
            CreateCylinder("Piston_R", new Vector3(0f, 1.35f, 0f), new Vector3(0.04f, 0.15f, 0.04f), pistonMat, false, Quaternion.Euler(0f, 0f, 90f), bulkheadRightLeaf);

            BoxCollider colR = rightObj.AddComponent<BoxCollider>();
            colR.size = new Vector3(0.95f, 2.45f, 0.28f);
            rightObj.layer = GrayboxLayers.TallWall;

            // 7. Unified Solid Barrier Collider across the entire door opening (No center seam, 0.8m thick!)
            GameObject barrierObj = new GameObject("Wall_Bulkhead_Barrier");
            barrierObj.transform.SetParent(transform, false);
            barrierObj.transform.localPosition = new Vector3(0f, height * 0.5f, 0f);
            BoxCollider barrierCol = barrierObj.AddComponent<BoxCollider>();
            barrierCol.size = new Vector3(halfWidth * 2f + 0.1f, height, 0.8f);
            barrierObj.layer = GrayboxLayers.TallWall;
            bulkheadSolidBarrier = barrierCol;
        }

        private void UpdateBulkheadDoor()
        {
            PlayerRig closestRig = null;
            PlayerController closestPc = null;
            float closestDist = float.MaxValue;

            PruneDeadBodies();
            for (int i = 0; i < bodies.Count; i++)
            {
                if (bodies[i] is PlayerController pc)
                {
                    float d = Vector3.Distance(pc.transform.position, Midpoint);
                    if (d < 2.5f && d < closestDist)
                    {
                        closestDist = d;
                        closestPc = pc;
                        closestRig = pc.GetComponent<PlayerRig>();
                    }
                }
            }

            if (closestRig == null && GrayboxGame.Instance != null && GrayboxGame.Instance.Players != null)
            {
                foreach (PlayerRig rig in GrayboxGame.Instance.Players)
                {
                    if (rig != null && rig.IsInPlay && rig.Controller != null)
                    {
                        float d = Vector3.Distance(rig.transform.position, Midpoint);
                        if (d < 2.5f && d < closestDist)
                        {
                            closestDist = d;
                            closestRig = rig;
                            closestPc = rig.Controller;
                        }
                    }
                }
            }

            if (closestRig != null)
            {
                bool rawInteract = Input.GetKey(KeyCode.E) || (closestPc != null && closestPc.CurrentFrame.Interact);
                bool interactJustPressed = rawInteract && !lastBulkheadInteract;
                lastBulkheadInteract = rawInteract;

                // 1. Repair Fuse if unpowered
                if (RequiresFuse && !HasPower)
                {
                    bool hasFuse = closestRig.Inventory != null && closestRig.Inventory.HasKeyItem(PickupType.FuseCell);
                    if (hasFuse && interactJustPressed)
                    {
                        closestRig.Inventory.RemoveKeyItem(PickupType.FuseCell);
                        RepairFuse();
                        if (GrayboxAudio.Instance != null)
                        {
                            GrayboxAudio.Instance.PlayLockpickTick();
                        }
                        noiseLog?.Add(RoomA, RoomB, 0.35f, Midpoint, closestPc);
                    }
                }
                // 2. Open / Close with RFID keycard
                else if (HasPower && interactJustPressed)
                {
                    bool hasCard = closestRig.Inventory != null && closestRig.Inventory.HasKeyItem(RequiredKeycard);
                    if (hasCard)
                    {
                        bulkheadTargetOpen = !bulkheadTargetOpen;
                        if (GrayboxAudio.Instance != null)
                        {
                            if (bulkheadTargetOpen)
                            {
                                GrayboxAudio.Instance.PlayLockSuccess();
                                GrayboxAudio.Instance.PlaySmokeHiss();
                            }
                            else
                            {
                                GrayboxAudio.Instance.PlayDoorBarricade();
                                GrayboxAudio.Instance.PlaySmokeHiss();
                            }
                        }
                        if (rfidScreenMat != null)
                        {
                            rfidScreenMat.color = bulkheadTargetOpen ? new Color(0.2f, 1f, 0.4f) :
                                (RequiredKeycard == PickupType.RedKeycard ? new Color(1f, 0.2f, 0.25f) : new Color(0.1f, 0.8f, 1f));
                            rfidScreenMat.SetColor("_EmissionColor", rfidScreenMat.color * 2.2f);
                        }
                        noiseLog?.Add(RoomA, RoomB, 0.5f, Midpoint, closestPc);
                    }
                    else if (!bulkheadTargetOpen)
                    {
                        if (GrayboxAudio.Instance != null)
                        {
                            GrayboxAudio.Instance.PlayFlashlightClick();
                        }
                    }
                }
            }
            else
            {
                lastBulkheadInteract = false;
            }

            // Slide Animation
            float targetProgress = bulkheadTargetOpen ? 1.0f : 0.0f;
            if (Mathf.Abs(bulkheadSlideProgress - targetProgress) > 0.001f)
            {
                bulkheadSlideProgress = Mathf.MoveTowards(bulkheadSlideProgress, targetProgress, Time.deltaTime * BulkheadSlideSpeed);
                float slideOffset = bulkheadSlideProgress * 0.95f;
                if (bulkheadLeftLeaf != null)
                {
                    bulkheadLeftLeaf.localPosition = new Vector3(-0.47f - slideOffset, 1.25f, 0f);
                }
                if (bulkheadRightLeaf != null)
                {
                    bulkheadRightLeaf.localPosition = new Vector3(0.47f + slideOffset, 1.25f, 0f);
                }
                if (bulkheadSolidBarrier != null)
                {
                    bulkheadSolidBarrier.enabled = bulkheadSlideProgress < 0.95f;
                }
                Physics.SyncTransforms();
            }
        }

        private static GameObject CreateCylinder(string name, Vector3 localPos, Vector3 localScale, Material mat, bool addCollider = false, Quaternion localRot = default, Transform parent = null)
        {
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            obj.name = name;
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = localPos;
            obj.transform.localScale = localScale;
            if (localRot != default) obj.transform.localRotation = localRot;
            obj.GetComponent<Renderer>().sharedMaterial = mat;
            Collider col = obj.GetComponent<Collider>();
            if (col != null)
            {
                if (!addCollider)
                {
                    col.enabled = false;
                    if (Application.isPlaying) Destroy(col);
                    else DestroyImmediate(col);
                }
            }
            return obj;
        }

        private static GameObject CreateCube(string name, Vector3 localPos, Vector3 localScale, Material mat, bool addCollider = false, Quaternion localRot = default, Transform parent = null)
        {
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = name;
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = localPos;
            obj.transform.localScale = localScale;
            if (localRot != default) obj.transform.localRotation = localRot;
            obj.GetComponent<Renderer>().sharedMaterial = mat;
            Collider col = obj.GetComponent<Collider>();
            if (col != null)
            {
                if (!addCollider)
                {
                    col.enabled = false;
                    if (Application.isPlaying) Destroy(col);
                    else DestroyImmediate(col);
                }
            }
            return obj;
        }

        private static Material MakeSteelMaterial(string name, Color color)
        {
            Material mat = new Material(Shader.Find("Standard"))
            {
                name = name,
                color = color
            };
            mat.SetFloat("_Metallic", 0.85f);
            mat.SetFloat("_Glossiness", 0.65f);
            return mat;
        }

        private static Material MakeEmissiveMaterial(string name, Color color)
        {
            Material mat = new Material(Shader.Find("Standard"))
            {
                name = name,
                color = color
            };
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", color * 2.2f);
            return mat;
        }
    }
}

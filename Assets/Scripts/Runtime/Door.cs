using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    public enum DoorKind
    {
        StandardSwing = 0,
        TurnstileGate = 1,
        RollupGrate = 2
    }

    /// <summary>
    /// A door in a hex wall: standard two-leaf swing, one-way turnstile, or vertical roll-up security grate.
    /// </summary>
    public class Door : MonoBehaviour
    {
        public DoorKind Kind { get; private set; } = DoorKind.StandardSwing;
        public bool IsOneWay => Kind == DoorKind.TurnstileGate;
        public float TurnstileAngle => turnstileAngle;
        public bool IsGrateLifted => Kind == DoorKind.RollupGrate && grateLiftProgress >= 1f;
        public float GrateLiftProgress => grateLiftProgress;

        /// <summary>Unity layer for leaves while they do not block movement (rays still hit them).</summary>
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
            public Collider Collider;
            public Vector3 Hinge;
            public Vector3 ClosedDir;
            public float RotateSign;
            public int TowardPositiveSwing;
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
        private float appliedAngle;

        // Turnstile Gate fields
        private Transform turnstileRotor;
        private float turnstileAngle;
        private float lastRatchetClickAngle;
        private BoxCollider turnstileOniBlocker;

        // Rollup Grate fields
        private Transform grateMovingRoot;
        private float grateLiftProgress = 0f;
        private float crankInteractionTimer = 0f;
        private float nextCrankSoundTime = 0f;
        private const float CrankDuration = 2.0f;

        public RoomId RoomA { get; private set; }
        public RoomId RoomB { get; private set; }
        public DoorDefinition Definition { get; private set; }
        public SwingDoor Model { get; private set; }

        /// <summary>Points from room A toward room B.</summary>
        public Vector3 Normal { get; private set; }

        /// <summary>Along the wall.</summary>
        public Vector3 Direction { get; private set; }

        public Vector3 Midpoint => transform.position;
        public bool IsJammed => Model != null && Model.IsJammed;
        public float Angle => Kind == DoorKind.TurnstileGate ? turnstileAngle : (Model != null ? Model.Angle : 0f);
        public bool LeavesBlockMovement => solid;
        public IList<IDoorBody> Bodies => bodies;
        public Vector3 HingeA => (leaves != null && leaves.Count > 0) ? leaves[0].Hinge : Midpoint - Direction * (Definition != null ? Definition.OpeningWidth * 0.5f : 0.9f);
        public Vector3 HingeB => (leaves != null && leaves.Count > 1) ? leaves[1].Hinge : Midpoint + Direction * (Definition != null ? Definition.OpeningWidth * 0.5f : 0.9f);
        public Collider LeafCollider(int index) => (leaves != null && index >= 0 && index < leaves.Count) ? leaves[index].Collider : null;
        public bool IsClosed => Kind == DoorKind.TurnstileGate ? (turnstileAngle % 90f < 5f) : (Kind == DoorKind.RollupGrate ? (grateLiftProgress < 1f) : (Model != null && Model.IsClosed));
        public bool IsBarricaded => Model != null && Model.IsBarricaded;
        public int BarricadeHealth => Model != null ? Model.BarricadeHealth : 0;

        private GameObject barricadeVisual;

        public void InstallBarricade(int hits = 3)
        {
            if (Model != null)
            {
                Model.Barricade(hits);
                ApplyPose();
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
            Direction = direction.normalized;
            Normal = normal.normalized;
            noiseLog = log;
            Model = new SwingDoor(definition);
            transform.position = midpoint;

            float half = definition.OpeningWidth * 0.5f;
            leafLength = half + LeafOverlap;
            float height = wallHeight - LeafHeightBelowBeam;

            leaves.Add(BuildLeaf("LeafA", midpoint - Direction * half, Direction, height, material));
            leaves.Add(BuildLeaf("LeafB", midpoint + Direction * half, -Direction, height, material));

            Physics.IgnoreLayerCollision(LeafLayer, 0, true);
        }

        private Leaf BuildLeaf(string leafName, Vector3 hinge, Vector3 closedDir, float height, Material material)
        {
            GameObject pivotObject = new GameObject(leafName + "Pivot");
            pivotObject.transform.SetParent(transform, true);
            pivotObject.transform.position = hinge;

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

            return new Leaf
            {
                Pivot = pivotObject.transform,
                Collider = cube.GetComponent<Collider>(),
                Hinge = hinge,
                ClosedDir = closedDir,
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
                Collider col = pc.GetComponent<Collider>();
                if (col != null)
                {
                    Physics.IgnoreCollision(col, turnstileOniBlocker, true);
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
            ApplyPose();
            SetSolid(false);
            UpdateBarricadeVisual();
            Physics.SyncTransforms();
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

            if (Model == null || leaves.Count == 0)
            {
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

            // Shouldering the door open costs a fixed kick, once per body, and bangs as loud as the bodies were moving.
            KickNewPushers();
            if (pusher != null && System.Array.IndexOf(kicked, pusher, 0, kickedCount) >= 0)
            {
                push.Loudness = Mathf.Max(push.Loudness, impactLoudness);
            }

            Model.Tick(Time.deltaTime, push, peekSide, maxOpen, AnyBodyInDoorway());
            if (Model.IsClosed && push.Side == 0)
            {
                ForgetKicks();
            }

            if (Model.TryTakeNoise(out float loudness))
            {
                IDoorBody source = pusher ?? peeker;
                noiseLog?.Add(RoomA, RoomB, loudness, Midpoint, source);
            }

            bool posed = ApplyPose();
            bool solidChanged = SetSolid(Model.IsJammed && !AnyBodyInsideLeaves());

            // Auto-sync of transforms is off in this project, so tell physics now or rays and movement see an old pose.
            if (posed || solidChanged)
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

        /// <summary>Every body that starts shouldering the door pays its kick once, until the door has closed again.</summary>
        private void KickNewPushers()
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
                body.TakeDoorImpulse(Definition.OpenImpulse);
            }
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
                    Vector3 tip = leaf.Hinge + leaf.Pivot.rotation * leaf.ClosedDir * leafLength;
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

        private bool ApplyPose()
        {
            bool changed = !Mathf.Approximately(appliedAngle, Model.Angle);
            appliedAngle = Model.Angle;
            foreach (Leaf leaf in leaves)
            {
                leaf.Pivot.rotation = Quaternion.AngleAxis(Model.Angle * leaf.RotateSign, Vector3.up);
            }

            return changed;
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
                leaf.Collider.gameObject.layer = value ? 0 : LeafLayer;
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
            Direction = direction.normalized;
            Normal = normal.normalized;
            noiseLog = log;
            transform.position = midpoint;
            transform.rotation = Quaternion.LookRotation(Normal, Vector3.up);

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
            GameObject oniObj = new GameObject("OniTurnstileBarrier");
            oniObj.transform.SetParent(transform, false);
            oniObj.transform.localPosition = new Vector3(0f, height * 0.5f, 0f);
            BoxCollider oniCol = oniObj.AddComponent<BoxCollider>();
            oniCol.size = new Vector3(2.0f, height, 0.6f);
            oniObj.layer = GrayboxLayers.TallWall;
            turnstileOniBlocker = oniCol;
        }

        private void UpdateTurnstile()
        {
            PruneDeadBodies();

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
                Vector3 localPos = transform.InverseTransformPoint(targetPlayer.transform.position);
                float fwdVel = Vector3.Dot(targetPlayer.Velocity, Normal);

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

        public void BuildRollupGrate(
            DoorDefinition definition, RoomId a, RoomId b, Vector3 midpoint, Vector3 direction, Vector3 normal,
            float wallHeight, DoorNoiseLog log)
        {
            Kind = DoorKind.RollupGrate;
            Definition = definition;
            RoomA = a;
            RoomB = b;
            Direction = direction.normalized;
            Normal = normal.normalized;
            noiseLog = log;
            transform.position = midpoint;
            transform.rotation = Quaternion.LookRotation(Normal, Vector3.up);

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
            // Top crossbar at y = 2.3f
            CreateCube("Crossbar_Top", new Vector3(0f, 2.3f, 0f), new Vector3(halfWidth * 2f - 0.08f, 0.06f, 0.06f), steelMat, false, default, grateMovingRoot);
            // Middle crossbar at y = 1.45f
            CreateCube("Crossbar_Mid", new Vector3(0f, 1.45f, 0f), new Vector3(halfWidth * 2f - 0.08f, 0.05f, 0.05f), steelMat, false, default, grateMovingRoot);
            // Bottom heavy reinforced footer beam at y = 0.72m
            CreateCube("Footer_Beam", new Vector3(0f, 0.72f, 0f), new Vector3(halfWidth * 2f - 0.08f, 0.08f, 0.08f), hazardMat, false, default, grateMovingRoot);

            // 9 Vertical Cold-Rolled Steel Bars (spaced across 1.68m)
            float rodSpan = 1.68f;
            int rodCount = 9;
            float rodStep = rodSpan / (rodCount - 1);
            float rodH = 2.3f - 0.72f;
            float rodMidY = 0.72f + rodH * 0.5f;
            for (int r = 0; r < rodCount; r++)
            {
                float rx = -rodSpan * 0.5f + r * rodStep;
                CreateCylinder("Grate_Rod_" + r, new Vector3(rx, rodMidY, 0f), new Vector3(0.035f, rodH * 0.5f, 0.035f), steelMat, false, default, grateMovingRoot);
            }

            // Grate Solid Collider (Spans from y = 0.72m up to y = 2.45m; leaving 0m..0.72m clear for sliding!)
            GameObject colObj = new GameObject("Grate_Collider");
            colObj.transform.SetParent(grateMovingRoot, false);
            colObj.transform.localPosition = new Vector3(0f, 1.58f, 0f);
            BoxCollider grateCol = colObj.AddComponent<BoxCollider>();
            grateCol.size = new Vector3(halfWidth * 2f - 0.05f, 1.72f, 0.12f);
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
                    if (rig != null && rig.IsActive && rig.Controller != null)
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
                        grateMovingRoot.localPosition = Vector3.up * (grateLiftProgress * 1.8f);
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
            else
            {
                // Debug log why closestRig is null
                // Debug.Log($"[Door] UpdateRollupGrate closestRig is null! bodies count={bodies.Count}");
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
            if (!addCollider) Destroy(obj.GetComponent<Collider>());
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
            if (!addCollider) Destroy(obj.GetComponent<Collider>());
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

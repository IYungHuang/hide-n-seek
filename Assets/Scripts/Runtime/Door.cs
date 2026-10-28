using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// A two-leaf swinging door in a hex wall. The leaves block sight at all times but only block movement while
    /// something behind them jams the door. Opening is scripted by <see cref="SwingDoor"/>; this class feeds it pushes
    /// and obstacles and shows the result.
    /// </summary>
    public class Door : MonoBehaviour
    {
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
        public float Angle => Model != null ? Model.Angle : 0f;
        public bool LeavesBlockMovement => solid;
        public IList<IDoorBody> Bodies => bodies;
        public Vector3 HingeA => leaves[0].Hinge;
        public Vector3 HingeB => leaves[1].Hinge;
        public Collider LeafCollider(int index) => leaves[index].Collider;
        public bool IsClosed => Model != null && Model.IsClosed;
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
                    }
                }
            }
        }

        public void AddBody(IDoorBody who)
        {
            if (IsAlive(who) && !bodies.Contains(who))
            {
                bodies.Add(who);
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
            if (Model == null || leaves.Count == 0)
            {
                return;
            }

            if (GrayboxGame.Instance != null && GrayboxGame.Instance.IsPaused)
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
    }
}

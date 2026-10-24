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
        private IDoorBody impacted;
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

        public void SetBodies(IEnumerable<IDoorBody> doorBodies)
        {
            bodies.Clear();
            bodies.AddRange(doorBodies);
        }

        public void AddBody(IDoorBody who)
        {
            if (who != null && !bodies.Contains(who))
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
            impacted = null;
            heldPusher = null;
            peeker = null;
            peekSide = 0;
            ApplyPose();
            SetSolid(false);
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

            DoorPush push = FindPush(out IDoorBody pusher);
            IDoorBody shoving = pusher;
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

            // Shouldering the door open costs a fixed kick, once per push, and bangs as loud as the body was moving.
            if (shoving != null && shoving != impacted)
            {
                impacted = shoving;
                impactLoudness = shoving.PushLoudness;
                shoving.TakeDoorImpulse(Definition.OpenImpulse);
            }

            if (pusher != null && pusher == impacted)
            {
                push.Loudness = Mathf.Max(push.Loudness, impactLoudness);
            }

            Model.Tick(Time.deltaTime, push, peekSide, maxOpen, AnyBodyInDoorway());
            if (Model.IsClosed && push.Side == 0)
            {
                impacted = null;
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
                Vector3 relative = body.Position - Midpoint;
                relative.y = 0f;
                if (relative.magnitude > PushRadius)
                {
                    continue;
                }

                float across = Vector3.Dot(relative, Normal);
                float approach = Vector3.Dot(body.Velocity, Normal) * Mathf.Sign(across);
                if (approach > -PushApproachSpeed)
                {
                    continue;
                }

                if (pusher == null || body.PushLoudness > best.Loudness)
                {
                    pusher = body;
                    best = new DoorPush { Side = across >= 0f ? 1 : -1, Loudness = body.PushLoudness };
                }
            }

            return best;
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
                if (body == pusher || body == peeker)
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

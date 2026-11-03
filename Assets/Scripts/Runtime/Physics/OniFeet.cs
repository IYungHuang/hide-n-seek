using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// The oni's shins and feet meet movable props (the user's report and pick, 2026-11-03, "腳加碰撞體": a Breaker's foot went
    /// into a small crate and the crate did not move). The walk clips swing the feet up to about 1 m off the body's axis, outside
    /// the capsule and below the lower-body box (which starts at a step's height, <see cref="RigidCharacter.MaxStep"/>), so the
    /// engine had nothing there to meet the crate with.
    ///
    /// The model, stated: each shin and each foot is a small rigid body (a capsule, the measured limb part of
    /// <see cref="BodyParts"/>) with its segment's mass (<see cref="ShinMassShare"/>, <see cref="FootMassShare"/>), no gravity,
    /// that goes where the animation puts it (<see cref="Drive"/>: the force that reaches the pose by the end of the step) unless
    /// that takes more than the soles can pass to the floor (<see cref="BodyMotion.TractionLimit"/>): a foot pushes no harder
    /// than the whole body could. A spring with the segment's own mass was tried first (<see cref="GripSpring"/>, 0.04 s): about
    /// 2000 N/m, 6 cm of give per 100 N, and a foot touching a 15 kg crate a hundred times moved it 3 cm. The drive is the leg's
    /// own joint, inside the body, so it puts nothing on the oni; what a prop does to a foot (the contact impulse) is passed on
    /// to the oni's body, so the momentum a kicked crate takes is the oni's. The pose followed is the animation's, before the
    /// limbs are pushed clear for the look (<see cref="BodyPartSolver"/>), so the foot that is drawn beside the crate is the one
    /// that kicked it.
    ///
    /// Only movable props: the segments are on their own layer (<see cref="Layer"/>), which meets only the walls-and-props layer
    /// (<see cref="GrayboxLayers.TallWall"/>), and a pair with anything that does not move (a wall, a post, an anchored prop, the
    /// fallen door frame) is ignored after its first touch, which is not passed on: the clips' wide feet would otherwise shove
    /// the body off every wall and door post it walks by (D-062 keeps that overlap a looks-only trade-off). Characters, door leaves
    /// and other onis' feet are on other layers and never meet them. Queries skip the layer (<see cref="GrayboxLayers.Queries"/>).
    /// </summary>
    [DefaultExecutionOrder(9999)]
    public sealed class OniFeet : MonoBehaviour
    {
        /// <summary>The layer the shin and foot bodies are on; it collides with <see cref="GrayboxLayers.TallWall"/> only.</summary>
        public const int Layer = 23;

        /// <summary>Segment masses as shares of the whole body (Dempster's cadaver data as tabled by Winter, Biomechanics and Motor Control of Human Movement: leg 0.0465, foot 0.0145).</summary>
        public const float ShinMassShare = 0.0465f;
        public const float FootMassShare = 0.0145f;

        /// <summary>The fastest the engine may push a segment out of something it was put inside (m/s): a walk.</summary>
        public const float MaxDepenetrationSpeed = 1f;

        /// <summary>A segment further than this from its pose (a teleport, a reset) jumps there instead of being pulled.</summary>
        public const float SnapDistance = 0.5f;

        private static readonly Dictionary<Collider, OniFeet> owners = new Dictionary<Collider, OniFeet>();

        private OniController oni;
        private BodyParts parts;
        private readonly List<Segment> segments = new List<Segment>();

        public OniController Oni => oni;

        /// <summary>The shin and foot bodies (for tests), left shin, left foot, right shin, right foot when the model has them.</summary>
        public IReadOnlyList<Segment> Segments => segments;

        public sealed class Segment
        {
            public BodyPartShape Part;
            public Rigidbody Body;
            public CapsuleCollider Capsule;
            public float MassShare;
            /// <summary>The pose's centre against the oni's physical position.</summary>
            internal Vector3 target;
            internal Quaternion targetRotation = Quaternion.identity;
            /// <summary>The segment's own swing about the body (m/s), from the last two frames.</summary>
            internal Vector3 swingVelocity;
            internal bool hasTarget;
            internal bool hadSample;
            internal Vector3 lastSample;
        }

        /// <summary>The oni whose shin or foot <paramref name="collider"/> is, or null.</summary>
        public static OniController OwnerOf(Collider collider)
        {
            return collider != null && owners.TryGetValue(collider, out OniFeet feet) && feet != null ? feet.oni : null;
        }

        /// <summary>
        /// Turns the feet layer's collisions off against every layer but walls-and-props. Asked of the engine each time, not
        /// remembered: leaving play mode puts the project's own matrix back (the test runner does so between fixtures), and a
        /// remembered "done" then left the feet meeting everything, their own body and the door leaves included.
        /// </summary>
        public static void SetUpLayer()
        {
            if (Physics.GetIgnoreLayerCollision(Layer, 0) && !Physics.GetIgnoreLayerCollision(Layer, GrayboxLayers.TallWall))
            {
                return;
            }

            for (int i = 0; i < 32; i++)
            {
                Physics.IgnoreLayerCollision(Layer, i, i != GrayboxLayers.TallWall);
            }
        }

        private void Awake()
        {
            oni = GetComponent<OniController>();
            SetUpLayer();
        }

        private void OnEnable()
        {
            foreach (Segment s in segments)
            {
                if (s.Body != null)
                {
                    s.Body.gameObject.SetActive(true);
                    s.hasTarget = false;
                    s.hadSample = false;
                }
            }
        }

        private void OnDisable()
        {
            foreach (Segment s in segments)
            {
                if (s.Body != null)
                {
                    s.Body.gameObject.SetActive(false);
                }
            }
        }

        private void OnDestroy()
        {
            foreach (Segment s in segments)
            {
                if (s.Capsule != null)
                {
                    owners.Remove(s.Capsule);
                }

                if (s.Body != null)
                {
                    Destroy(s.Body.gameObject);
                }
            }

            segments.Clear();
        }

        /// <summary>Takes the animated pose of each segment (after the Animator and the feet's IK, before the limbs are pushed clear).</summary>
        private void LateUpdate()
        {
            if (parts == null)
            {
                parts = GetComponentInChildren<BodyParts>();
                if (parts == null)
                {
                    return;
                }

                Rebuild();
            }

            float dt = Time.deltaTime;
            foreach (Segment s in segments)
            {
                if (s.Part == null || s.Part.StartBone == null)
                {
                    continue;
                }

                Vector3 a = s.Part.Start, b = s.Part.End;
                Vector3 centre = (a + b) * 0.5f;
                Vector3 axis = b - a;
                s.Capsule.radius = s.Part.Radius;
                s.Capsule.height = axis.magnitude + 2f * s.Part.Radius;
                s.targetRotation = axis.sqrMagnitude > 1e-8f ? Quaternion.FromToRotation(Vector3.forward, axis.normalized) : Quaternion.identity;
                // Kept against the body (the bones hang under the drawn, interpolated transform; the physics step puts them on the
                // physical one), so a body moved before the next step (a teleport, a reset) takes its feet along, and the pose's
                // velocity is the body's plus the segment's own swing about it: a teleport is no speed.
                Vector3 offset = centre - (oni != null ? oni.transform.position : Vector3.zero);
                bool swing = s.hadSample && dt > 0f && (offset - s.lastSample).magnitude < SnapDistance;
                s.swingVelocity = swing ? (offset - s.lastSample) / dt : Vector3.zero;
                s.lastSample = offset;
                s.hadSample = true;
                s.target = offset;
                s.hasTarget = true;
            }
        }

        private void FixedUpdate()
        {
            if (oni == null)
            {
                return;
            }

            float limit = BodyMotion.TractionLimit(oni.Body);
            foreach (Segment s in segments)
            {
                if (!s.hasTarget || s.Body == null)
                {
                    continue;
                }

                s.Body.mass = Mathf.Max(0.1f, oni.Body.Mass * s.MassShare);
                Vector3 target = oni.PhysicalPosition + s.target;
                Vector3 poseVelocity = oni.Velocity + s.swingVelocity;
                Vector3 error = target - s.Body.position;
                if (error.magnitude > SnapDistance)
                {
                    s.Body.position = target;
                    s.Body.rotation = s.targetRotation;
                    s.Body.linearVelocity = oni.Velocity;
                    s.Body.angularVelocity = Vector3.zero;
                    continue;
                }

                s.Body.AddForce(Drive(error, s.Body.linearVelocity, poseVelocity, s.Body.mass, Time.fixedDeltaTime, limit));
                s.Body.MoveRotation(s.targetRotation);
                s.Body.angularVelocity = Vector3.zero;
            }
        }

        /// <summary>
        /// The force that puts a segment on its pose by the end of this step, moving with it: the velocity it needs is the pose's
        /// own plus what closes the gap in one step, F = m (v_wanted - v) / dt, no larger than <paramref name="limit"/>. Unblocked,
        /// that is the animation exactly; against a prop, the most the leg pushes with.
        /// </summary>
        public static Vector3 Drive(Vector3 error, Vector3 velocity, Vector3 poseVelocity, float mass, float dt, float limit)
        {
            if (dt <= 0f)
            {
                return Vector3.zero;
            }

            Vector3 wanted = poseVelocity + error / dt;
            return Vector3.ClampMagnitude(mass * (wanted - velocity) / dt, limit);
        }

        private void Rebuild()
        {
            OnDestroy();
            for (int leg = 2; leg < 4; leg++)
            {
                Add(parts.LimbParts[leg, 0], ShinMassShare, leg == 2 ? "LeftShin" : "RightShin");
                Add(parts.LimbParts[leg, 1], FootMassShare, leg == 2 ? "LeftFoot" : "RightFoot");
            }
        }

        private void Add(BodyPartShape part, float share, string name)
        {
            if (part == null)
            {
                return;
            }

            var go = new GameObject("OniFoot_" + name);
            go.layer = Layer;
            go.transform.SetPositionAndRotation(part.Start, Quaternion.identity);
            var capsule = go.AddComponent<CapsuleCollider>();
            capsule.direction = 2;
            capsule.radius = part.Radius;
            capsule.height = Vector3.Distance(part.Start, part.End) + 2f * part.Radius;
            var body = go.AddComponent<Rigidbody>();
            body.useGravity = false;
            body.mass = Mathf.Max(0.1f, (oni != null ? oni.Body.Mass : 100f) * share);
            body.interpolation = RigidbodyInterpolation.None;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            // Found inside something (a teleport, a prop set down on it), a foot is eased out at a walk, not fired out: the engine's
            // default 10 m/s sent one 350 m away and a gas cylinder array on top of it 0.4 m aside.
            body.maxDepenetrationVelocity = MaxDepenetrationSpeed;
            go.AddComponent<OniFootContact>().Feet = this;
            owners[capsule] = this;
            go.SetActive(isActiveAndEnabled);
            segments.Add(new Segment { Part = part, Body = body, Capsule = capsule, MassShare = share });
        }

        /// <summary>Passes what a movable prop does to a foot on to the oni; anything that does not move is ignored from then on.</summary>
        internal void Contact(Collider foot, Collision collision)
        {
            Rigidbody other = collision.rigidbody;
            if (other == null || other.isKinematic)
            {
                Physics.IgnoreCollision(foot, collision.collider);
                return;
            }

            if (oni == null || oni.Rigid == null || oni.Rigid.isKinematic || collision.contactCount == 0)
            {
                return;
            }

            // The contact normal points from the other body toward this one: the impulse on the foot is the one along it.
            Vector3 impulse = collision.impulse;
            if (Vector3.Dot(impulse, collision.GetContact(0).normal) < 0f)
            {
                impulse = -impulse;
            }

            // The leg passes on no more than it can hold in a step: the soles' traction. Past that it gives way (a prop set down
            // on a foot, or a body put down inside one, is pushed apart by the engine, not by the leg).
            impulse = Vector3.ClampMagnitude(impulse, BodyMotion.TractionLimit(oni.Body) * Time.fixedDeltaTime);
            oni.Rigid.AddForce(impulse, ForceMode.Impulse);
        }
    }

    /// <summary>The collision callbacks of one shin or foot body (<see cref="OniFeet"/>).</summary>
    public sealed class OniFootContact : MonoBehaviour
    {
        public OniFeet Feet;
        private Collider own;

        private void Awake()
        {
            own = GetComponent<Collider>();
        }

        private void OnCollisionEnter(Collision collision)
        {
            Feet?.Contact(own, collision);
        }

        private void OnCollisionStay(Collision collision)
        {
            Feet?.Contact(own, collision);
        }
    }
}

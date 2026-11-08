using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>Everything that describes a moving prop, readable and writable whole (spec 5.9: the host runs the physics, others copy the state).</summary>
    public struct PropState
    {
        public Vector3 Position;
        public Quaternion Rotation;
        public Vector3 Velocity;
        public Vector3 AngularVelocity;
        public bool Asleep;
        public bool Toppled;
    }

    /// <summary>
    /// A movable prop: a Unity rigidbody sized from <see cref="PhysicalPropSpec"/>. PhysX decides how it slides, rocks and
    /// falls (spec 5.4); this component only feeds it the spec's mass, centre of mass and materials, and, once the prop
    /// has been still for <see cref="SettleSeconds"/>, tells the room where its blocks now are so the oni's navigation follows.
    /// </summary>
    public sealed class PhysicalProp : MonoBehaviour, IPhysicalProp
    {
        public const float SettleSeconds = 0.5f;

        private const float RestSpeed = 0.05f;

        // Under this height above the floor a block counts as standing on it (no roof gap underneath).
        private const float FloorSlack = 0.05f;

        private Rigidbody body;
        private Collider[] colliders;
        private RoomMap map;
        private float floorY;
        private PropState spawn;
        private PropBox[] spawnBlocks;
        private bool unsettled;
        private float restTime;
        private Vector3 velocityBeforeStep;
        private readonly Dictionary<Object, float> lastContact = new Dictionary<Object, float>();

        /// <summary>An impact or a fall at least this hard (newton-seconds) makes a noise the oni can hear.</summary>
        public const float NoiseImpulse = 60f;

        /// <summary>A prop must be apart this long (s) before it can hurt the same body again.</summary>
        public const float ReHitSeconds = 0.2f;

        public const string ImpactSource = "被重物撞擊";

        public PhysicalPropSpec Spec { get; private set; }

        /// <summary>Who set it moving last (the source of its noise).</summary>
        public IPhysicalBody LastTouchedBy { get; private set; }

        /// <summary>The up axis is more than 45 degrees from vertical.</summary>
        public bool IsToppled => transform.up.y < 0.7071f;

        public Rigidbody Body => body;

        /// <summary>Colliders must already be on the prop's root or below it.</summary>
        public static PhysicalProp Attach(GameObject root, PhysicalPropSpec spec, RoomMap map)
        {
            PhysicalProp prop = root.AddComponent<PhysicalProp>();
            prop.Initialize(spec, map);
            return prop;
        }

        private void Initialize(PhysicalPropSpec spec, RoomMap roomMap)
        {
            Spec = spec;
            map = roomMap;
            floorY = transform.position.y;
            colliders = GetComponentsInChildren<Collider>();

            PhysicsMaterial material = new PhysicsMaterial("Prop_" + spec.Kind)
            {
                staticFriction = spec.Friction,
                dynamicFriction = spec.Friction,
                bounciness = spec.Restitution,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounceCombine = PhysicsMaterialCombine.Minimum
            };
            foreach (Collider each in colliders)
            {
                each.sharedMaterial = material;
            }

            body = gameObject.AddComponent<Rigidbody>();
            body.mass = spec.Mass;
            body.centerOfMass = new Vector3(0f, spec.CenterOfMassHeight, 0f);
            body.interpolation = RigidbodyInterpolation.Interpolate;
            // Characters are continuous too, so a fast body and a prop meet at the instant of touching, not a step later inside each other.
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.maxDepenetrationVelocity = 0.3f;

            Physics.SyncTransforms();
            spawn = Capture();
            spawnBlocks = CurrentBlocks();
            FileBlocks(spawnBlocks);
        }

        /// <summary>Tells the room where the prop's blocks are, unless it lies low enough to step over (a fallen turnstile frame is no obstacle for the navigation).</summary>
        private void FileBlocks(PropBox[] blocks)
        {
            if (Spec.StepOver)
            {
                return;
            }

            map?.SetPropBlocks(this, blocks);
        }

        /// <summary>Files the prop's blocks where it is now (its room has moved it): the nav grids read them.</summary>
        public void RefileBlocks()
        {
            FileBlocks(CurrentBlocks());
        }

        private void OnEnable()
        {
            PhysicalProps.Register(this);
        }

        private void OnDisable()
        {
            PhysicalProps.Unregister(this);
        }

        private void OnDestroy()
        {
            map?.ClearPropBlocks(this);
        }

        public PropState Capture()
        {
            return new PropState
            {
                Position = body.position,
                Rotation = body.rotation,
                Velocity = body.linearVelocity,
                AngularVelocity = body.angularVelocity,
                Asleep = body.IsSleeping(),
                Toppled = IsToppled
            };
        }

        public void Apply(PropState state)
        {
            body.position = state.Position;
            body.rotation = state.Rotation;
            transform.SetPositionAndRotation(state.Position, state.Rotation);
            body.linearVelocity = state.Velocity;
            body.angularVelocity = state.AngularVelocity;
            Physics.SyncTransforms();
            if (state.Asleep)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.Sleep();
            }
            else
            {
                body.WakeUp();
            }

            unsettled = false;
            restTime = 0f;
        }

        /// <summary>Back upright, asleep, at the spot it was built; its original blocks are registered again (once).</summary>
        public void ResetToSpawn()
        {
            Apply(spawn);
            LastTouchedBy = null;
            FileBlocks(spawnBlocks);
        }

        public Vector3 ClosestPoint(Vector3 point) => ClosestOn(colliders, point);

        public Vector3 PointVelocity(Vector3 point)
        {
            return body.IsSleeping() ? Vector3.zero : body.GetPointVelocity(point);
        }

        public void TakeImpulseAt(Vector3 newtonSeconds, Vector3 point, IPhysicalBody from)
        {
            if (from != null)
            {
                LastTouchedBy = from;
            }

            body.AddForceAtPosition(newtonSeconds, point, ForceMode.Impulse);
            // Only real motion restarts the settle clock (FixedUpdate): a body leaning on a still prop nudges it every frame.
            unsettled = true;
            EmitNoise(point, newtonSeconds.magnitude);
        }

        /// <summary>A bang the oni can hear: the room's noise log, loudness by momentum (as a door push); never counted from an oni's own doing.</summary>
        private void EmitNoise(Vector3 point, float impulse)
        {
            if (map == null || impulse < NoiseImpulse)
            {
                return;
            }

            Room nearest = map.Nearest(point);
            if (nearest == null)
            {
                return;
            }

            RoomId room = RoomMap.ToId(nearest);
            map.NoiseLog.Add(room, room, DoorImpact.Loudness(impulse), point, LastTouchedBy as IDoorBody);
        }

        private void OnCollisionEnter(Collision collision)
        {
            ContactPoint contact = collision.GetContact(0);
            float landed = collision.impulse.magnitude;
            // An oni's shin or foot (OniFeet): the oni did it, so its own kick is never news to it.
            OniController kicker = OniFeet.OwnerOf(collision.collider);
            if (kicker != null)
            {
                LastTouchedBy = kicker;
            }

            EmitNoise(contact.point, landed);
            HitCrackedWall(collision, contact);
            if (kicker != null)
            {
                return;
            }

            IPhysicalBody other = collision.collider.GetComponentInParent<IPhysicalBody>();
            if (other == null)
            {
                return;
            }

            CharacterContacts.ReportProp(other, this, landed, contact.point);

            IImpactReceiver receiver = collision.collider.GetComponentInParent<IImpactReceiver>();
            Object key = receiver as Object;
            bool fresh = key == null || !lastContact.TryGetValue(key, out float last) || Time.time - last > ReHitSeconds;
            if (key != null)
            {
                lastContact[key] = Time.time;
            }

            // The surface normal, turned to point from the prop toward the body: the line the two really meet along.
            Vector3 toBody = contact.normal;
            toBody.y = 0f;
            Vector3 between = other.Position - transform.position;
            between.y = 0f;
            if (toBody.sqrMagnitude < 1e-6f)
            {
                toBody = between;
            }
            else if (Vector3.Dot(toBody, between) < 0f)
            {
                toBody = -toBody;
            }

            toBody.Normalize();
            Vector3 before = new Vector3(velocityBeforeStep.x, 0f, velocityBeforeStep.z);
            float approach = Vector3.Dot(before, toBody);
            if (approach <= CharacterContacts.PropApproachSpeed || !other.TakesContacts)
            {
                return;
            }

            // The engine solved this contact with both masses (D-061). The damage tiers (ImpactRules) are defined on the prop's own
            // momentum, mass times the speed it closed on the body with, so that is what is graded; the impulse the engine
            // applied is smaller (it is shared with the body's mass) and would move every tier.
            if (receiver != null && fresh)
            {
                receiver.TakeImpact(Spec.Mass * approach, toBody, ImpactSource);
            }
        }

        /// <summary>
        /// A prop that hits a cracked wall adds its momentum, mass times the speed it closed on the wall with, to the wall's damage
        /// (<see cref="CrackedWall.TakeBlow"/>, which drops what is under <see cref="CrackRules.MomentumFloor"/>): a 70 kg cylinder rolling at 2 m/s
        /// does 100, a 15 kg crate thrown at 3 m/s nothing much. The hit has made its noise already, so the blow adds none.
        /// </summary>
        private void HitCrackedWall(Collision collision, ContactPoint contact)
        {
            CrackedWall crack = map != null && map.Cracks.Count > 0 ? map.CrackOf(collision.collider) : null;
            if (crack == null)
            {
                return;
            }

            // One impact is one blow: a prop that meets both panels of the plug at once (or bounces on it) is not struck twice.
            if (lastContact.TryGetValue(crack, out float last) && Time.time - last <= ReHitSeconds)
            {
                return;
            }

            lastContact[crack] = Time.time;
            float closing = Mathf.Abs(Vector3.Dot(collision.relativeVelocity, contact.normal));
            crack.TakeBlow(Spec.Mass * closing, 0f, contact.point, LastTouchedBy as IDoorBody, false);
        }

        private void OnCollisionStay(Collision collision)
        {
            Object key = collision.collider.GetComponentInParent<IImpactReceiver>() as Object;
            if (key != null)
            {
                lastContact[key] = Time.time;
            }
        }

        private void FixedUpdate()
        {
            // Over the edge of a room into the gap: gone for good (not brought back by a round reset either).
            if (body.position.y < AbyssRules.FallY && GrayboxGame.Instance != null && GrayboxGame.Instance.HasAbyss)
            {
                map?.ClearPropBlocks(this);
                Destroy(gameObject);
                return;
            }

            velocityBeforeStep = body.linearVelocity;
            ApplyRollingResistance();
            bool still = body.IsSleeping() ||
                         (body.linearVelocity.sqrMagnitude < RestSpeed * RestSpeed &&
                          body.angularVelocity.sqrMagnitude < RestSpeed * RestSpeed);
            if (!still)
            {
                unsettled = true;
                restTime = 0f;
                return;
            }

            if (!unsettled)
            {
                return;
            }

            restTime += Time.fixedDeltaTime;
            if (restTime >= SettleSeconds)
            {
                unsettled = false;
                FileBlocks(CurrentBlocks());
            }
        }

        /// <summary>
        /// A prop that rolls (a cylinder lying down) loses speed to rolling resistance: a deceleration of coefficient * g
        /// along its motion while it rests on the floor, with the spin scaled the same so it keeps rolling without slip.
        /// </summary>
        private void ApplyRollingResistance()
        {
            if (Spec.RollingResistance <= 0f || body.IsSleeping() || !IsToppled)
            {
                return;
            }

            float lowest = float.MaxValue;
            foreach (Collider each in colliders)
            {
                lowest = Mathf.Min(lowest, each.bounds.min.y);
            }

            if (lowest - floorY > FloorSlack)
            {
                return;
            }

            Vector3 velocity = body.linearVelocity;
            Vector3 flat = new Vector3(velocity.x, 0f, velocity.z);
            float speed = flat.magnitude;
            if (speed < 1e-4f)
            {
                return;
            }

            float kept = Mathf.Max(0f, speed - Spec.RollingResistance * TipRules.Gravity * Time.fixedDeltaTime) / speed;
            body.linearVelocity = new Vector3(velocity.x * kept, velocity.y, velocity.z * kept);
            body.angularVelocity *= kept;
        }

        /// <summary>Each collider's world bounds as a block, heights measured from the floor the prop was built on.</summary>
        private PropBox[] CurrentBlocks()
        {
            List<PropBox> boxes = new List<PropBox>(colliders.Length);
            foreach (Collider each in colliders)
            {
                if (each == null || each.isTrigger)
                {
                    continue;
                }

                Bounds bounds = each.bounds;
                float bottom = bounds.min.y - floorY;
                boxes.Add(new PropBox(bounds.center.x, bounds.center.z, bounds.extents.x, bounds.extents.z,
                    bottom < FloorSlack ? 0f : bottom, bounds.max.y - floorY) { Mass = Spec.Mass, Friction = Spec.Friction });
            }

            return boxes.ToArray();
        }

        internal static Vector3 ClosestOn(Collider[] colliders, Vector3 point)
        {
            Vector3 best = point;
            float bestSqr = float.MaxValue;
            foreach (Collider each in colliders)
            {
                if (each == null || each.isTrigger || !each.enabled)
                {
                    continue;
                }

                Vector3 candidate = each.ClosestPoint(point);
                float sqr = (candidate - point).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = candidate;
                }
            }

            return best;
        }
    }
}

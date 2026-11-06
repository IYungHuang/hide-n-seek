using System;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// The arms (D-061): a thin box at shoulder height in front of a character, part of its rigidbody, so a push lands on
    /// the prop where the hands are and the reaction reaches the body through them. People put their hands out to push, so
    /// it is only there while the character wants to go forward and a movable prop is within reach ahead; otherwise it is off and
    /// the capsule alone is the body. The box is as wide as the capsule, <see cref="Depth"/> deep and as thick as an arm,
    /// its front face one bent arm and a half torso out (<see cref="GrabGeometry.ReachBend"/>, the same reach a grab uses).
    /// Friction is the hand's on a prop (<see cref="StrengthSpec.HandFriction"/>).
    /// A body with an authored door push pose (<see cref="BodySpec.PushesDoorsWithHands"/>, the heavy onis, the user's pick of 2026-11-02:
    /// onis push doors with their hands) also puts its hands out toward a door leaf within their reach: the box then has the player's
    /// arms geometry (front face at <see cref="DoorFront"/>, at the measured shoulder, as wide as the capsule, <see cref="Thickness"/> thick),
    /// in front of any armour, so the leaf meets the hands before the chest.
    /// </summary>
    public sealed class PushHands : MonoBehaviour
    {
        /// <summary>Front to back thickness of the arms.</summary>
        public const float Depth = 0.1f;

        /// <summary>Top to bottom thickness of the arms: an upper arm is about a hand's width.</summary>
        public const float Thickness = 0.1f;

        /// <summary>Furthest (m) from the body's centre a prop may be and still make the hands go out (at least the grip's reach; a longer arm reaches further).</summary>
        public const float Reach = PropGrip.Reach;

        /// <summary>The prop must be inside this half-angle (degrees) of the way the body faces.</summary>
        public const float ViewHalfAngle = PropGrip.ViewHalfAngle;

        /// <summary>
        /// True: the arms reach out (a bent arm and a half torso). False: no arms, the chest and shoulders meet the prop at the
        /// measured torso front (<see cref="BodySpec.TorsoHalfDepth"/>); a torso inside the capsule leaves the capsule alone
        /// to meet it (a body with no push pose to show, B-025).
        /// </summary>
        public bool UsesArms = true;

        /// <summary>Whether the hands come out for a movable prop (false for an armoured oni: its armour box is the chest, the hands are for doors only).</summary>
        public bool ForProps = true;

        /// <summary>Whether the hands come out toward a door leaf (the body has a measured push pose).</summary>
        public bool ForDoors;

        /// <summary>The hands are out because a door leaf is within their reach (the look and the layer follow this, never a bone).</summary>
        public bool IsOutForDoor { get; private set; }

        /// <summary>Game time (s) the hands were last out toward a door leaf.</summary>
        public float LastOutForDoorTime { get; private set; } = -10f;

        /// <summary>The body's current height (posture) and the offset of its feet from its origin: the measured hand heights scale with the posture.</summary>
        private float bodyHeight;

        private BoxCollider box;
        private BodySpec spec;
        private IPhysicalBody body;
        private Func<Vector3> wanted;

        /// <summary>The box; it is enabled only while the hands are out.</summary>
        public Collider Collider => box;

        public bool IsOut => box != null && box.enabled;

        /// <summary>Gives the hands the body they belong to now (an oni changes archetype after the hands were attached).</summary>
        public void SetBody(BodySpec body)
        {
            spec = body;
        }

        /// <summary>Tells the hands how tall the body is now (a crouch lowers them with it, like the measured blocks).</summary>
        public void SetHeight(float height)
        {
            bodyHeight = height;
        }

        /// <summary>Adds the hands to <paramref name="owner"/>: <paramref name="wantedVelocity"/> is where its legs want to go.</summary>
        public static PushHands Attach(GameObject owner, BodySpec spec, Func<Vector3> wantedVelocity)
        {
            GameObject hands = new GameObject("PushHands");
            hands.transform.SetParent(owner.transform, false);
            hands.layer = owner.layer;
            PushHands result = hands.AddComponent<PushHands>();
            result.spec = spec;
            result.body = owner.GetComponent<IPhysicalBody>();
            result.wanted = wantedVelocity;
            result.box = hands.AddComponent<BoxCollider>();
            result.box.sharedMaterial = new PhysicsMaterial("Hands")
            {
                dynamicFriction = spec.Strength.HandFriction,
                staticFriction = spec.Strength.HandFriction,
                bounciness = spec.Restitution,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounceCombine = PhysicsMaterialCombine.Minimum
            };
            result.box.enabled = false;
            return result;
        }

        private void FixedUpdate()
        {
            Refresh();
        }

        /// <summary>
        /// Puts the hands out or away for this step. Out, they are at the shoulder (or at the top edge of a prop lower than the
        /// shoulder: the arms reach down to it) and reach as far as the bent arm does. They are solid: a body closer to the prop
        /// than that is held at arm's length by them, which is what pushing with the hands is.
        /// </summary>
        public void Refresh()
        {
            if (box == null || body == null)
            {
                return;
            }

            Vector3 forward = transform.parent.forward;
            forward.y = 0f;
            forward.Normalize();
            Vector3 want = wanted();
            want.y = 0f;
            bool going = Vector3.Dot(want, forward) > 0.1f;
            bool handsOut = false;
            IsOutForDoor = false;
            if (ForDoors && going && DoorWithinReach(forward))
            {
                handsOut = true;
                IsOutForDoor = true;
                LastOutForDoorTime = Time.time;
                SizeForDoor();
            }
            else if (ForProps && going && NearestAhead(forward, out IPhysicalProp prop, out _))
            {
                float front = UsesArms ? spec.ArmsFront : spec.TorsoHalfDepth;
                // A door in the way is pushed by the door's own logic (the body leans on the leaf), not by the arms.
                bool doorAhead = LeafBetween(body.ShoulderPoint, body.ShoulderPoint + forward * (front + Depth));
                if (front > spec.Radius && !doorAhead)
                {
                    handsOut = true;
                    Vector3 shoulder = body.ShoulderPoint;
                    float top = prop.ClosestPoint(shoulder + Vector3.up * 10f).y;
                    shoulder.y = Mathf.Min(shoulder.y, top - Thickness * 0.5f);
                    box.size = new Vector3(2f * spec.Radius, Thickness, Depth);
                    box.center = new Vector3(0f, transform.parent.InverseTransformPoint(shoulder).y, front - Depth * 0.5f);
                }
            }

            if (box.enabled != handsOut)
            {
                box.enabled = handsOut;
            }
        }

        private static readonly Collider[] leafOverlaps = new Collider[16];

        /// <summary>How far ahead of the axis the nearest leaf in reach is (m), from <see cref="DoorWithinReach"/>.</summary>
        private float nearestLeaf = float.MaxValue;

        /// <summary>How far ahead of the body's axis the hands' front face is toward a door: the player's arms rule (a torso half depth and a bent arm, <see cref="GrabGeometry.ReachBend"/>), from the measured body.</summary>
        public static float DoorFront(BodySpec spec) => spec.ArmsFront;

        /// <summary>
        /// The hands' size toward a door: the arms box of a prop push (the capsule's width, <see cref="Thickness"/> thick, its front face
        /// <see cref="DoorFront"/>), at the measured shoulder height scaled with the posture (<see cref="BodySpec.Scale"/>; the capsule is
        /// centred on the body origin, so the feet are half the height down).
        /// </summary>
        private void SizeForDoor()
        {
            float height = bodyHeight > 0f ? bodyHeight : spec.Height;
            // The hands stop at the leaf: put out at their full reach past a leaf already nearer (a body turning to the door close by), they
            // came out on the far side of it and shoved it back at the body, which bounced off.
            float front = Mathf.Max(Depth, Mathf.Min(DoorFront(spec), nearestLeaf));
            box.size = new Vector3(2f * spec.Radius, Thickness, Depth);
            box.center = new Vector3(0f, -height * 0.5f + spec.ShoulderHeight * spec.Scale(height), front - Depth * 0.5f);
        }

        /// <summary>
        /// A door leaf (on whichever layer it is: a jammed leaf moves to layer 0) inside the volume the hands sweep: from the body's
        /// axis to the front of the hands, as wide as the capsule, at the shoulder's height.
        /// </summary>
        private bool DoorWithinReach(Vector3 forward)
        {
            float height = bodyHeight > 0f ? bodyHeight : spec.Height;
            float front = DoorFront(spec);
            Vector3 centre = transform.parent.position + Vector3.down * (height * 0.5f) + Vector3.up * (spec.ShoulderHeight * spec.Scale(height));
            Vector3 half = new Vector3(spec.Radius, Thickness * 0.5f, front * 0.5f);
            int count = Physics.OverlapBoxNonAlloc(centre + forward * (front * 0.5f), half, leafOverlaps, Quaternion.LookRotation(forward), GrayboxLayers.Queries, QueryTriggerInteraction.Ignore);
            bool leaf = false;
            nearestLeaf = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                // Arms do not reach through a wall or a door post: solid hands out there held a Breaker walking along a wall (its reach is
                // 1.77 m) off the post beside an open leaf for as long as it wanted to go on, about 16 s until its plan changed.
                Rigidbody attached = leafOverlaps[i].attachedRigidbody;
                if ((attached == null || attached.isKinematic) && !leafOverlaps[i].name.StartsWith("Leaf"))
                {
                    return false;
                }

                if (leafOverlaps[i].name.StartsWith("Leaf") && leafOverlaps[i].GetComponentInParent<Door>() != null)
                {
                    leaf = true;
                    nearestLeaf = Mathf.Min(nearestLeaf, Vector3.Dot(leafOverlaps[i].ClosestPoint(centre) - centre, forward));
                }
            }

            return leaf;
        }

        private static readonly RaycastHit[] leafHits = new RaycastHit[8];

        /// <summary>A door leaf on the line, on whichever layer it is (a jammed leaf moves to layer 0).</summary>
        private static bool LeafBetween(Vector3 from, Vector3 to)
        {
            Vector3 line = to - from;
            float length = line.magnitude;
            if (length <= 0f)
            {
                return false;
            }

            int count = Physics.RaycastNonAlloc(from, line / length, leafHits, length, GrayboxLayers.Queries, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (leafHits[i].collider.name.StartsWith("Leaf") && leafHits[i].collider.GetComponentInParent<Door>() != null)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The nearest prop in front within reach, and how far its near face is from the body's centre.</summary>
        private bool NearestAhead(Vector3 forward, out IPhysicalProp nearest, out float nearestDistance)
        {
            nearest = null;
            nearestDistance = float.MaxValue;
            var props = PhysicalProps.All;
            Vector3 position = body.Position;
            Vector3 shoulder = body.ShoulderPoint;
            float reach = Mathf.Max(Reach, spec.ArmsFront + Depth);
            for (int i = 0; i < props.Count; i++)
            {
                IPhysicalProp prop = props[i];
                // A prop bolted down (a robotic arm, the walls of a crawl) cannot be pushed over: the body alone meets it.
                if (prop == null || !prop.Spec.Movable)
                {
                    continue;
                }

                Vector3 reachPoint = prop.ClosestPoint(shoulder);
                // Arms do not reach through a closed door: a leaf between the shoulder and the prop keeps the hands in.
                if (LeafBetween(shoulder, reachPoint))
                {
                    continue;
                }

                Vector3 flat = reachPoint - position;
                flat.y = 0f;
                float distance = flat.magnitude;
                if (distance <= reach && distance < nearestDistance && (distance < 0.05f || Vector3.Angle(forward, flat) <= ViewHalfAngle))
                {
                    nearest = prop;
                    nearestDistance = distance;
                }
            }

            return nearest != null;
        }
    }
}

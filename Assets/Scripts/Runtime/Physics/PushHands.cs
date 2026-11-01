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

        private BoxCollider box;
        private BodySpec spec;
        private IPhysicalBody body;
        private Func<Vector3> wanted;

        /// <summary>The box; it is enabled only while the hands are out.</summary>
        public Collider Collider => box;

        public bool IsOut => box != null && box.enabled;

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
            if (going && NearestAhead(forward, out IPhysicalProp prop, out _))
            {
                float front = UsesArms ? spec.TorsoHalfDepth + spec.ArmReach * GrabGeometry.ReachBend : spec.TorsoHalfDepth;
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

            int count = Physics.RaycastNonAlloc(from, line / length, leafHits, length, ~0, QueryTriggerInteraction.Ignore);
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
            float reach = Mathf.Max(Reach, spec.TorsoHalfDepth + spec.ArmReach * GrabGeometry.ReachBend + Depth);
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

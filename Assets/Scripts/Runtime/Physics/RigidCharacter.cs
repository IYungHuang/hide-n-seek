using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// The one way a character gets its physics body (D-061): an upright rigidbody with the body's mass and a capsule the
    /// size of the body. The legs push it with a horizontal force (<see cref="BodyMotion.LegForce"/>); gravity, collisions
    /// with walls, props and other characters are PhysX's. The capsule's own friction is zero (the legs are a force, not a
    /// foot on the ground) and its restitution is the body's, softer of the pair wins.
    /// </summary>
    public static class RigidCharacter
    {
        public static PhysicsMaterial MaterialFor(BodySpec body)
        {
            return new PhysicsMaterial("Character")
            {
                dynamicFriction = 0f,
                staticFriction = 0f,
                bounciness = body.Restitution,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounceCombine = PhysicsMaterialCombine.Minimum
            };
        }

        /// <summary>Adds the rigidbody (mass from the body, rotation frozen so it stays upright, interpolated) to <paramref name="owner"/>.</summary>
        public static Rigidbody AddBody(GameObject owner, BodySpec body)
        {
            Rigidbody rigid = owner.GetComponent<Rigidbody>();
            if (rigid == null)
            {
                rigid = owner.AddComponent<Rigidbody>();
            }

            rigid.mass = body.Mass;
            rigid.useGravity = true;
            rigid.isKinematic = false;
            rigid.constraints = RigidbodyConstraints.FreezeRotation;
            rigid.interpolation = RigidbodyInterpolation.Interpolate;
            rigid.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            return rigid;
        }

        public static CapsuleCollider AddCapsule(GameObject owner, BodySpec body)
        {
            CapsuleCollider capsule = owner.GetComponent<CapsuleCollider>();
            if (capsule == null)
            {
                capsule = owner.AddComponent<CapsuleCollider>();
            }

            capsule.direction = 1;
            capsule.radius = body.Radius;
            capsule.sharedMaterial = MaterialFor(body);
            return capsule;
        }

        /// <summary>A capsule of <paramref name="height"/> (at least its diameter) whose bottom sits <paramref name="bottomOffset"/> above the pivot (0 for a pivot at the feet).</summary>
        public static void SizeCapsule(CapsuleCollider capsule, float height, float bottomOffset)
        {
            // A capsule is never lower than its own width: a slide (0.6 m) is a 0.7 m capsule, bottom still on the floor.
            height = Mathf.Max(height, 2f * capsule.radius);
            capsule.height = height;
            capsule.center = new Vector3(0f, bottomOffset + height * 0.5f, 0f);
        }

        /// <summary>Gives the rigidbody the facing the transform now has (a no-op while they agree).</summary>
        public static void TakeFacing(Rigidbody rigid, Transform transform)
        {
            if (rigid != null && !rigid.isKinematic && Quaternion.Angle(rigid.rotation, transform.rotation) > 0.0001f)
            {
                rigid.rotation = transform.rotation;
            }
        }

        /// <summary>
        /// The highest edge a stride steps up onto (D-061, the user's pick): a capsule has no legs to lift, so this is the
        /// stated model of a foot going up a kerb. Above it a body must climb, jump or go round.
        /// </summary>
        public const float MaxStep = 0.35f;

        /// <summary>Edges lower than this are the floor's own unevenness, not a step.</summary>
        private const float MinStep = 0.01f;

        private static readonly RaycastHit[] stepHits = new RaycastHit[8];

        /// <summary>
        /// A stride onto an edge no higher than <see cref="MaxStep"/> ahead of the feet, along <paramref name="wanted"/>
        /// (what the legs are walking toward, so a body pressed still against the edge steps too). The body rises the edge's
        /// height while it walks one radius on, the distance from the edge to standing over it: vertical speed = height *
        /// speed / radius, never less than the body already rises. Only edges of things that do not move (no rigidbody, or a
        /// kinematic one) are stepped on; a crate or another character is pushed, not climbed. Needs room for the whole
        /// body over the edge. Returns the rise it asked for (0 when no step).
        /// </summary>
        public static float StepUp(Rigidbody rigid, CapsuleCollider capsule, Transform owner, Planar wanted, float dt)
        {
            float speed = (float)System.Math.Sqrt(wanted.X * wanted.X + wanted.Z * wanted.Z);
            if (rigid == null || rigid.isKinematic || speed < 0.05f)
            {
                return 0f;
            }

            Vector3 feet = Feet(rigid, capsule);
            if (!IsGrounded(owner, feet, capsule.radius))
            {
                return 0f;
            }

            Vector3 dir = new Vector3(wanted.X / speed, 0f, wanted.Z / speed);
            float radius = capsule.radius;
            float reach = radius + speed * dt + 0.05f;
            Vector3 origin = feet + Vector3.up * (MinStep + 0.01f);
            int count = Physics.RaycastNonAlloc(origin, dir, stepHits, reach, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            RaycastHit front = default;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = stepHits[i];
                if (hit.collider.transform.IsChildOf(owner) || hit.distance >= best || hit.normal.y > 0.7f)
                {
                    continue;
                }

                Rigidbody body = hit.rigidbody;
                if (body != null && !body.isKinematic)
                {
                    continue;
                }

                best = hit.distance;
                front = hit;
            }

            if (best == float.MaxValue)
            {
                return 0f;
            }

            Vector3 above = front.point + dir * 0.05f + Vector3.up * (MaxStep + 0.02f - (front.point.y - feet.y));
            if (!front.collider.Raycast(new Ray(above, Vector3.down), out RaycastHit top, MaxStep + 0.02f) || top.normal.y < 0.7f)
            {
                return 0f;
            }

            float rise = top.point.y - feet.y;
            if (rise <= MinStep || rise > MaxStep)
            {
                return 0f;
            }

            // Room for the body standing on the edge, one radius past it.
            Vector3 standAt = new Vector3(front.point.x, top.point.y, front.point.z) + dir * radius;
            float height = Mathf.Max(capsule.height, 2f * radius);
            Vector3 bottom = standAt + Vector3.up * (radius + 0.02f);
            Vector3 topSphere = standAt + Vector3.up * (height - radius);
            int blockers = Physics.OverlapCapsuleNonAlloc(bottom, topSphere, radius * 0.95f, overlaps, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < blockers; i++)
            {
                if (!overlaps[i].transform.IsChildOf(owner))
                {
                    return 0f;
                }
            }

            float lift = rise * speed / radius;
            float vy = rigid.linearVelocity.y;
            if (lift > vy)
            {
                rigid.AddForce(Vector3.up * (lift - vy), ForceMode.VelocityChange);
            }

            return rise;
        }

        private static readonly Collider[] overlaps = new Collider[8];

        /// <summary>The lowest point of the capsule in the world (the body is upright).</summary>
        public static Vector3 Feet(Rigidbody rigid, CapsuleCollider capsule)
        {
            float height = Mathf.Max(capsule.height, 2f * capsule.radius);
            return rigid.position + rigid.rotation * capsule.center - Vector3.up * (height * 0.5f);
        }

        /// <summary>A body this close under its feet counts as standing: the cast starts at the feet and is one skin and a step long.</summary>
        public const float GroundProbe = 0.05f;

        private static readonly RaycastHit[] groundHits = new RaycastHit[8];

        /// <summary>
        /// Feet on something? A sphere (0.9 of the capsule radius) cast straight down from the feet, <see cref="GroundProbe"/> long;
        /// the character's own colliders do not count. <paramref name="feet"/> is the lowest point of the capsule.
        /// </summary>
        public static bool IsGrounded(Transform owner, Vector3 feet, float radius)
        {
            float probeRadius = radius * 0.9f;
            Vector3 origin = feet + Vector3.up * (probeRadius + 0.01f);
            int count = Physics.SphereCastNonAlloc(
                origin, probeRadius, Vector3.down, groundHits, GroundProbe + 0.01f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (!groundHits[i].collider.transform.IsChildOf(owner))
                {
                    return true;
                }
            }

            return false;
        }
    }
}

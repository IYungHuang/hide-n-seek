using System;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Bodies that run into each other trade momentum before anyone grades the touch: the heavy one barely slows, the light
    /// one is thrown back (<see cref="ContactImpulse"/>). Runs ahead of <see cref="OniController"/>, so the oni's graze or
    /// grab is judged with the speeds after the impact. Knows nothing about what a body is: any <see cref="IPhysicalBody"/>
    /// registered in <see cref="PhysicalBodies"/> takes part.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class CharacterContacts : MonoBehaviour
    {
        /// <summary>Bodies this much apart (beyond touching) already count as in contact, so a fast pair is caught before they overlap.</summary>
        public const float ContactSlack = 0.05f;

        /// <summary>Raised for each exchange: the two bodies and the impulse in newton-seconds.</summary>
        public event Action<IPhysicalBody, IPhysicalBody, float> Contacted;

        /// <summary>
        /// Beyond touching, a body counts as in contact with a prop this far off: the character controller rests its skin
        /// (0.08 m) away from a collider and the oni is pushed out to 0.46 m, so a body leaning on a prop is never closer than that.
        /// </summary>
        public const float PropContactSlack = 0.15f;

        /// <summary>Raised when a body runs into a prop: the body, the prop, the impulse in newton-seconds and the point on the prop.</summary>
        public event Action<IPhysicalBody, IPhysicalProp, float, Vector3> PropContacted;

        /// <summary>A prop already sliding toward a body at this speed (m/s) is the prop's collision to resolve, not the body's.</summary>
        public const float PropApproachSpeed = 0.05f;

        /// <summary>Slower than this (m/s) a body leaning on a prop is a resting contact, not an impact: no impulse.</summary>
        public const float PropMinClosing = 0.3f;

        private void Update()
        {
            if (GrayboxGame.Instance != null && !GrayboxGame.Instance.IsSimulationRunning)
            {
                return;
            }

            var bodies = PhysicalBodies.All;
            for (int i = 0; i < bodies.Count; i++)
            {
                IPhysicalBody a = bodies[i];
                if (a == null || !a.TakesContacts)
                {
                    continue;
                }

                for (int j = i + 1; j < bodies.Count; j++)
                {
                    IPhysicalBody b = bodies[j];
                    if (b == null || !b.TakesContacts)
                    {
                        continue;
                    }

                    Resolve(a, b);
                }

                ResolveProps(a);
            }
        }

        /// <summary>
        /// A body closing on a prop trades momentum with it before the controller moves: the body slows, the prop is pushed
        /// at the contact point (and tips or slides as PhysX decides). A prop that is itself coming at the body is resolved
        /// by the prop's own collision (<see cref="PhysicalProp"/>), never here, so one approach is one impulse.
        /// </summary>
        private void ResolveProps(IPhysicalBody body)
        {
            var props = PhysicalProps.All;
            Vector3 shoulder = body.ShoulderPoint;
            Vector3 position = body.Position;
            Vector3 vb = body.PlanarVelocity;
            for (int i = 0; i < props.Count; i++)
            {
                IPhysicalProp prop = props[i];
                if (prop == null)
                {
                    continue;
                }

                Vector3 point = prop.ClosestPoint(shoulder);
                Vector3 toProp = point - position;
                toProp.y = 0f;
                float distance = toProp.magnitude;
                if (distance < 1e-4f)
                {
                    continue;
                }

                Vector3 normal = toProp / distance;
                Vector3 vp = prop.PointVelocity(point);
                Vector3 vpFlat = new Vector3(vp.x, 0f, vp.z);
                float closing = Vector3.Dot(vb - vpFlat, normal);
                bool near = distance <= body.Radius + PropContactSlack + Mathf.Max(0f, closing) * Time.deltaTime;
                if (!near)
                {
                    continue;
                }

                // A prop coming at a body the physics engine collides with (the player's controller) is that collision's to
                // resolve (PhysicalProp.OnCollisionEnter); one coming at an oni, which has no solid collider, is resolved here.
                bool propApproaches = Vector3.Dot(vp, normal) < -PropApproachSpeed;
                if (closing > PropMinClosing && (!propApproaches || !CollidesInPhysics(body)))
                {
                    ImpulseResult result = ContactImpulse.Resolve(
                        new Planar(vb.x, vb.z), body.Physical, new Planar(vp.x, vp.z), prop.Spec, new Planar(normal.x, normal.z));
                    if (result.Impulse > 0f)
                    {
                        body.TakeImpulse(-normal * result.Impulse, null);
                        prop.TakeImpulseAt(normal * result.Impulse, point, body);
                        PropContacted?.Invoke(body, prop, result.Impulse, point);
                    }
                }
            }
        }

        /// <summary>
        /// Called by a controller between working out its carried velocity and moving by it: a body may not run on into a
        /// prop faster than the prop is moving away. Otherwise the character controller, which has no mass, would carry a
        /// 200 kg prop along for free with every frame's drive. A prop coming at the body is left to its own collision.
        /// </summary>
        public static Vector3 LimitIntoProps(IPhysicalBody body, Vector3 planarVelocity)
        {
            var props = PhysicalProps.All;
            Vector3 shoulder = body.ShoulderPoint;
            for (int i = 0; i < props.Count; i++)
            {
                IPhysicalProp prop = props[i];
                if (prop == null)
                {
                    continue;
                }

                Vector3 point = prop.ClosestPoint(shoulder);
                Vector3 toProp = point - body.Position;
                toProp.y = 0f;
                float distance = toProp.magnitude;
                if (distance < 1e-4f || distance > body.Radius + PropContactSlack)
                {
                    continue;
                }

                Vector3 normal = toProp / distance;
                Vector3 vp = prop.PointVelocity(point);
                if (Vector3.Dot(vp, normal) < -PropApproachSpeed)
                {
                    continue;
                }

                // A rocking prop's top can swing away while its foot stays: the body's legs meet the slowest part.
                Vector3 foot = prop.ClosestPoint(new Vector3(shoulder.x, Mathf.Max(0.2f, shoulder.y - 1.1f), shoulder.z));
                Vector3 vFoot = prop.PointVelocity(foot);
                if (Vector3.Dot(vFoot, normal) < Vector3.Dot(vp, normal))
                {
                    vp = vFoot;
                }

                float excess = Vector3.Dot(planarVelocity - new Vector3(vp.x, 0f, vp.z), normal);
                if (excess > 0f)
                {
                    planarVelocity -= normal * excess;
                }
            }

            return planarVelocity;
        }

        private static bool CollidesInPhysics(IPhysicalBody body)
        {
            return body is Component component && component.GetComponent<CharacterController>() != null;
        }

        private void Resolve(IPhysicalBody a, IPhysicalBody b)
        {
            Vector3 toB = b.Position - a.Position;
            toB.y = 0f;
            float reach = a.Radius + b.Radius + ContactSlack;
            if (toB.sqrMagnitude > reach * reach)
            {
                return;
            }

            Vector3 va = a.PlanarVelocity;
            Vector3 vb = b.PlanarVelocity;
            ImpulseResult result = ContactImpulse.Resolve(
                new Planar(va.x, va.z), a.Physical, new Planar(vb.x, vb.z), b.Physical, new Planar(toB.x, toB.z));
            if (result.Impulse <= 0f)
            {
                return;
            }

            Vector3 normal = toB.normalized;
            a.TakeImpulse(-normal * result.Impulse, b);
            b.TakeImpulse(normal * result.Impulse, a);
            Contacted?.Invoke(a, b, result.Impulse);
        }
    }
}

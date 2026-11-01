using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// A player holding on to a movable prop (spec 5.7). Holding the grip button takes the nearest movable prop in front
    /// (within <see cref="Reach"/>); letting go drops it. A prop light enough (<see cref="PushRules.CanLift"/>) is carried
    /// before the chest; a heavier one is pushed when the player walks into it and dragged, on a rope, when the player
    /// walks away from it. The force a push or a drag hands the prop is <see cref="PushRules.ContactForce"/>; PhysX
    /// decides whether it moves. Anything that takes the player out of play lets go.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PropGrip : MonoBehaviour
    {
        /// <summary>Furthest (m) the nearest point of a prop may be from the player and still be grabbed.</summary>
        public const float Reach = 0.9f;

        /// <summary>The prop must be inside this half-angle (degrees) of where the player looks.</summary>
        public const float ViewHalfAngle = 60f;

        /// <summary>A carried prop hangs this far (m) ahead of the player and at <see cref="CarryHeight"/>.</summary>
        public const float CarryAhead = 0.55f;

        public const float CarryHeight = 1.0f;

        /// <summary>The carried prop is pulled to its place in this many seconds.</summary>
        public const float CarrySeconds = 0.1f;

        public const float CarryMaxSpeed = 6f;

        /// <summary>A carried prop this far (m) from its place for <see cref="LostSeconds"/> is stuck or knocked away: let go.</summary>
        public const float LostDistance = 0.6f;

        public const float LostSeconds = 0.3f;

        /// <summary>A dragged prop may be this much (m) further than when it was grabbed before the rope holds the player.</summary>
        public const float RopeSlack = 0.1f;

        private PlayerRig rig;
        private PlayerController controller;
        private bool wasHeld;
        private Vector3 gripLocal;
        private float ropeLength;
        private float lostFor;
        private bool hadGravity;
        private readonly List<Collider> ignored = new List<Collider>();

        public GripMode Mode { get; private set; }

        public PhysicalProp Held { get; private set; }

        private void Awake()
        {
            rig = GetComponent<PlayerRig>();
            controller = GetComponent<PlayerController>();
        }

        private void OnDisable()
        {
            Release();
        }

        /// <summary>The prop the player carries, or null (the contact system lets a carried prop through).</summary>
        public static bool IsCarrying(IPhysicalBody body, IPhysicalProp prop)
        {
            return body is Component component && component.TryGetComponent(out PropGrip grip)
                                                 && grip.Mode == GripMode.Carry && ReferenceEquals(grip.Held, prop);
        }

        /// <summary>Where the prop is held, world space.</summary>
        public Vector3 GripPoint => Held != null ? Held.transform.TransformPoint(gripLocal) : transform.position;

        /// <summary>One frame of the grip button, read before the player moves.</summary>
        public void Tick(PlayerInputFrame frame)
        {
            if (!frame.GripHeld)
            {
                wasHeld = false;
                Release();
                return;
            }

            bool pressed = !wasHeld;
            wasHeld = true;
            if (Held == null)
            {
                if (pressed)
                {
                    Acquire();
                }

                return;
            }

            if (Mode != GripMode.Carry)
            {
                Vector3 away = GripPoint - transform.position;
                away.y = 0f;
                Vector3 wanted = (transform.right * frame.MoveX + transform.forward * frame.MoveY);
                wanted.y = 0f;
                Mode = Vector3.Dot(wanted, away) < -0.01f ? GripMode.Drag : GripMode.Push;
            }
        }

        private bool CanHold =>
            rig != null && rig.IsActive && controller != null && !controller.Frozen && (rig.Grab == null || !rig.Grab.IsBusy)
            && (GrayboxGame.Instance == null || GrayboxGame.Instance.IsSimulationRunning);

        private float HorizontalDistance(Vector3 point)
        {
            Vector3 flat = point - transform.position;
            flat.y = 0f;
            return flat.magnitude;
        }

        /// <summary>The movable prop a press of the grip button would take now (nearest, in reach, in view); null if none.</summary>
        public PhysicalProp Candidate(out Vector3 point)
        {
            point = Vector3.zero;
            if (controller == null)
            {
                return null;
            }

            Vector3 forward = transform.forward;
            forward.y = 0f;
            forward.Normalize();
            Vector3 shoulder = ((IPhysicalBody)controller).ShoulderPoint;
            PhysicalProp best = null;
            float bestDistance = float.MaxValue;
            var props = PhysicalProps.All;
            for (int i = 0; i < props.Count; i++)
            {
                if (!(props[i] is PhysicalProp prop) || prop == null || !prop.Spec.Movable)
                {
                    continue;
                }

                Vector3 closest = prop.ClosestPoint(shoulder);
                Vector3 flat = closest - transform.position;
                flat.y = 0f;
                float distance = flat.magnitude;
                if (distance > Reach || distance >= bestDistance)
                {
                    continue;
                }

                if (distance > 0.05f && Vector3.Angle(forward, flat) > ViewHalfAngle)
                {
                    continue;
                }

                best = prop;
                bestDistance = distance;
                point = closest;
            }

            return best;
        }

        private void Acquire()
        {
            if (!CanHold)
            {
                return;
            }

            PhysicalProp best = Candidate(out Vector3 bestPoint);
            if (best == null)
            {
                return;
            }

            float bestDistance = HorizontalDistance(bestPoint);
            Held = best;
            gripLocal = best.transform.InverseTransformPoint(bestPoint);
            ropeLength = bestDistance + RopeSlack;
            lostFor = 0f;
            if (PushRules.CanLift(controller.Body, best.Spec))
            {
                Mode = GripMode.Carry;
                hadGravity = best.Body.useGravity;
                best.Body.useGravity = false;
                best.Body.collisionDetectionMode = CollisionDetectionMode.Continuous;
                ignored.Clear();
                foreach (Collider each in best.GetComponentsInChildren<Collider>())
                {
                    if (each != null && !each.isTrigger && controller != null)
                    {
                        foreach (Collider mine in controller.BodyColliders)
                        {
                            Physics.IgnoreCollision(each, mine, true);
                        }

                        ignored.Add(each);
                    }
                }
            }
            else
            {
                Mode = GripMode.Push;
            }
        }

        /// <summary>Lets go. The prop keeps the speed it has.</summary>
        public void Release()
        {
            if (Held != null)
            {
                if (Mode == GripMode.Carry)
                {
                    foreach (Collider each in ignored)
                    {
                        if (each != null && controller != null)
                        {
                            foreach (Collider mine in controller.BodyColliders)
                            {
                                Physics.IgnoreCollision(each, mine, false);
                            }
                        }
                    }

                    Held.Body.useGravity = hadGravity;
                    Held.Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                    Held.Body.WakeUp();
                }
            }

            ignored.Clear();
            Held = null;
            Mode = GripMode.None;
        }

        private void Update()
        {
            if (Mode == GripMode.None)
            {
                return;
            }

            // The prop was destroyed (a new floor), or the player cannot hold on any longer (out, paused, held, knocked down).
            if (Held == null || !CanHold)
            {
                Release();
            }
        }

        private void FixedUpdate()
        {
            if (Mode != GripMode.Carry || Held == null)
            {
                return;
            }

            Rigidbody body = Held.Body;
            Vector3 forward = transform.forward;
            forward.y = 0f;
            forward.Normalize();
            Vector3 target = transform.position + forward * CarryAhead;
            target.y = transform.position.y + CarryHeight;
            Vector3 delta = target - body.position;
            body.linearVelocity = Vector3.ClampMagnitude(delta / CarrySeconds, CarryMaxSpeed);
            body.WakeUp();

            // Upright, facing the way the player looks.
            Quaternion upright = Quaternion.LookRotation(forward, Vector3.up);
            body.angularVelocity = Vector3.zero;
            body.MoveRotation(Quaternion.RotateTowards(body.rotation, upright, 360f * Time.fixedDeltaTime));

            lostFor = delta.magnitude > LostDistance ? lostFor + Time.fixedDeltaTime : 0f;
            if (lostFor > LostSeconds)
            {
                Release();
            }
        }

        /// <summary>
        /// While dragging, pulls the prop toward the player with the share of <paramref name="drive"/> the player puts
        /// into walking away from it. Returns the prop, or null when not dragging.
        /// </summary>
        public IPhysicalProp Drag(Vector3 wantedPlanar, float drive, float dt)
        {
            if (Mode != GripMode.Drag || Held == null || !(drive > 0f) || !(dt > 0f))
            {
                return null;
            }

            Vector3 point = GripPoint;
            Vector3 toPlayer = transform.position - point;
            toPlayer.y = 0f;
            float distance = toPlayer.magnitude;
            wantedPlanar.y = 0f;
            if (distance < 1e-3f || wantedPlanar.sqrMagnitude < 1e-4f)
            {
                return Held;
            }

            Vector3 direction = toPlayer / distance;
            float away = Mathf.Max(0f, Vector3.Dot(wantedPlanar.normalized, direction));
            float pressing = drive * away;
            float force = PushRules.ContactForce(pressing, controller.Body.Mass, Held.Spec);
            point.y = Mathf.Min(point.y, Held.Spec.CenterOfMassHeight * 0.5f);
            Held.TakeImpulseAt(direction * (force * dt), point, controller);
            return Held;
        }

        /// <summary>
        /// The rope: a dragging player cannot get further from the grip point than when it grabbed (plus a little slack)
        /// unless the prop comes along; the outward speed beyond the prop's own is removed.
        /// </summary>
        public Vector3 LimitRope(Vector3 planarVelocity)
        {
            if (Mode != GripMode.Drag || Held == null)
            {
                return planarVelocity;
            }

            Vector3 point = GripPoint;
            Vector3 outward = transform.position - point;
            outward.y = 0f;
            float distance = outward.magnitude;
            if (distance < 1e-3f || distance < ropeLength)
            {
                return planarVelocity;
            }

            outward /= distance;
            Vector3 pv = Held.PointVelocity(point);
            float excess = Vector3.Dot(planarVelocity - new Vector3(pv.x, 0f, pv.z), outward);
            return excess > 0f ? planarVelocity - outward * excess : planarVelocity;
        }
    }
}

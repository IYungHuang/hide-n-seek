using System.Collections.Generic;
using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// A player holding on to a movable prop (spec 5.7). Holding the grip button takes the nearest movable prop in front
    /// (within <see cref="Reach"/>); letting go drops it. A prop light enough (<see cref="PushRules.CanLift"/>) is carried
    /// before the chest; a heavier one is pushed when the player walks into it (the arm collider, <see cref="PushHands"/>)
    /// and dragged when the player walks away from it. Carrying and dragging are a <see cref="GripSpring"/> between the
    /// hand and the held point, its force limited by what the arms can give (<see cref="StrengthSpec.HoldForce"/> to hold
    /// up, <see cref="PushRules.GripLimit"/> to pull), equal and opposite on the prop and the player; PhysX decides how
    /// either moves. The hand lets go when the held point is further from it than an arm reaches
    /// (<see cref="BodySpec.ArmReach"/>). Anything that takes the player out of play lets go.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PropGrip : MonoBehaviour
    {
        /// <summary>Furthest (m) the nearest point of a prop may be from the player and still be grabbed.</summary>
        public const float Reach = 0.9f;

        /// <summary>The prop must be inside this half-angle (degrees) of where the player looks.</summary>
        public const float ViewHalfAngle = 60f;

        /// <summary>
        /// A carried prop's centre of mass is held this far (m) ahead of the player's centre and <see cref="CarryHeight"/> above its
        /// feet: where the authored carry pose (<c>ArmPose_carry</c>, FP_Body.blend; the user's pick, 2026-11-03) holds a 0.5 x 0.4 x 0.4 m
        /// crate, elbows at the sides and forearms forward, palms on its sides (crate centre 0.36 m ahead of the rig's root at 1.05 m;
        /// the root is 0.137 m behind the eye, which is <see cref="BodySpec.CameraAhead"/> 0.16 m ahead of the axis: 0.38 m). It used to be 0.55 m ahead and 1.0 m up by the prop's nearest point,
        /// 0.87 m from the shoulder, which the survivor's 0.49 m from shoulder to wrist could not reach.
        /// </summary>
        public const float CarryAhead = 0.38f;

        public const float CarryHeight = 1.05f;

        /// <summary>
        /// The carried prop is turned to face the way the player looks at this rate (degrees per second): the hands twist it,
        /// no torque limit is modelled.
        /// </summary>
        public const float TwistDegreesPerSecond = 360f;

        private PlayerRig rig;
        private PlayerController controller;
        private bool wasHeld;
        private Vector3 gripLocal;
        private bool seated;
        private readonly List<Collider> ignored = new List<Collider>();

        public GripMode Mode { get; private set; }

        public PhysicalProp Held { get; private set; }

        /// <summary>The force (N) the hands put on the prop in the last physics step; tests read it.</summary>
        public float LastForce { get; private set; }

        /// <summary>How far (m) the held point is from the hand in the last physics step.</summary>
        public float LastHandDistance { get; private set; }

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

            Held = best;
            gripLocal = best.transform.InverseTransformPoint(bestPoint);
            seated = false;
            LastForce = 0f;
            if (PushRules.CanLift(controller.Body, best.Spec))
            {
                Mode = GripMode.Carry;
                // Lifted, it is held between the palms by its centre of mass, not by the point the hand first touched.
                gripLocal = best.transform.InverseTransformPoint(best.Body.worldCenterOfMass);
                // Lower than a standing body's hands reach: picked up (LiftRules), the body squats to it and stands up with it.
                lifting = LiftRules.NeedsPickUp(controller.Body, bestPoint.y - controller.PhysicalPosition.y);
                liftSeconds = 0f;
                hadLiftHand = false;
                liftFrom = best.Body.worldCenterOfMass;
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

        private bool lifting;
        private float liftSeconds;
        private bool hadLiftHand;
        private Vector3 lastLiftHand;
        private Vector3 liftFrom;

        /// <summary>Picking the held prop up off the floor (<see cref="LiftRules"/>): the body squats and stands with it and does not walk meanwhile.</summary>
        public bool IsLifting => Mode == GripMode.Carry && Held != null && lifting;

        /// <summary>Seconds into the pick-up.</summary>
        public float LiftSeconds => liftSeconds;

        /// <summary>
        /// Before the hands have it the body steps in over the prop, to stand with its centre of mass <see cref="CarryAhead"/> ahead
        /// (where the squat's hands are and where it will be carried; the clip's own first step, which the body takes with its legs):
        /// the place to go and the seconds left to get there. False once the hands have it.
        /// </summary>
        public bool StepIn(out Vector3 place, out float secondsLeft)
        {
            place = Vector3.zero;
            secondsLeft = 0f;
            if (!IsLifting || liftSeconds >= LiftRules.GraspSeconds || controller == null)
            {
                return false;
            }

            Vector3 forward = transform.forward;
            forward.y = 0f;
            forward.Normalize();
            place = liftFrom - forward * CarryAhead;
            place.y = controller.PhysicalPosition.y;
            secondsLeft = LiftRules.GraspSeconds - liftSeconds;
            return true;
        }

        /// <summary>Lets go. The prop keeps the speed it has.</summary>
        public void Release()
        {
            lifting = false;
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

                    Held.Body.WakeUp();
                }
            }

            ignored.Clear();
            Held = null;
            Mode = GripMode.None;
            seated = false;
            LastForce = 0f;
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

        private Vector3 GripWorld(Rigidbody body) => body.position + body.rotation * gripLocal;

        private void FixedUpdate()
        {
            LastForce = 0f;
            if (Mode == GripMode.None || Held == null || controller == null || controller.Rigid == null || controller.Rigid.isKinematic)
            {
                return;
            }

            if (Mode == GripMode.Carry)
            {
                CarryStep();
            }
            else if (Mode == GripMode.Drag)
            {
                DragStep();
            }
        }

        /// <summary>
        /// Carrying: the hands hold the grip point at a place before the chest (0.55 m ahead, 1.0 m up) with a spring and
        /// damper. Gravity stays on, so the force that holds the prop up is in the spring; it can give at most
        /// <see cref="StrengthSpec.HoldForce"/>, and a heavier prop sinks out of the hands. Up and down the player's feet carry
        /// the reaction; along the floor it pushes back on the player. The prop is turned to face the way the player looks.
        /// </summary>
        private void CarryStep()
        {
            Rigidbody body = Held.Body;
            Rigidbody me = controller.Rigid;
            Vector3 forward = transform.forward;
            forward.y = 0f;
            forward.Normalize();
            Quaternion upright = Quaternion.LookRotation(forward, Vector3.up);
            Vector3 handPivot = me.position + forward * CarryAhead;
            handPivot.y = me.position.y + CarryHeight;
            // The grip point is the prop's centre of mass (Acquire), and that is what goes to the place before the belly.
            Vector3 hand = handPivot;
            if (lifting)
            {
                // Until the hands have it the prop stays where it lies; then it rises with them to the carry place as the body stands.
                liftSeconds += Time.fixedDeltaTime;
                if (liftSeconds < LiftRules.GraspSeconds)
                {
                    return;
                }

                // Held where the carry holds it against the shoulders as they rise (the clip's shoulders, LiftRules.ShoulderOffset),
                // eased in from where it lay.
                float raised = LiftRules.Raised(liftSeconds);
                LiftRules.ShoulderOffset(liftSeconds, out float up, out float ahead);
                Vector3 withShoulders = handPivot + Vector3.up * up + forward * ahead;
                hand = Vector3.Lerp(liftFrom, withShoulders, raised);
                if (raised >= 1f)
                {
                    lifting = false;
                }
            }

            Vector3 grip = GripWorld(body);
            Vector3 error = hand - grip;
            // The hands' own rise while picking up is part of where they are going: without it a spring tracking a point rising at about
            // 1 m/s lagged it by 2 v / w = 0.2 m and the crate stayed on the floor while the body stood up.
            Vector3 handVelocity = me.linearVelocity;
            if (lifting && liftSeconds >= LiftRules.GraspSeconds && hadLiftHand)
            {
                handVelocity += (hand - lastLiftHand) / Time.fixedDeltaTime - me.linearVelocity;
            }

            hadLiftHand = lifting && liftSeconds >= LiftRules.GraspSeconds;
            lastLiftHand = hand;
            Vector3 relative = body.GetPointVelocity(grip) - handVelocity;
            float limit = controller.Body.Strength.HoldForce;

            // Across the floor both bodies move (reduced mass); up and down the player stands on the floor (the prop's mass).
            Vector3 across = GripSpring.Force(new Vector3(error.x, 0f, error.z), new Vector3(relative.x, 0f, relative.z),
                GripSpring.ReducedMass(body.mass, me.mass), GripSpring.Seconds, float.PositiveInfinity);
            Vector3 vertical = GripSpring.Force(new Vector3(0f, error.y, 0f), new Vector3(0f, relative.y, 0f),
                body.mass, GripSpring.Seconds, float.PositiveInfinity);
            Vector3 force = Vector3.ClampMagnitude(across + vertical, limit);
            LastForce = force.magnitude;
            LastHandDistance = error.magnitude;

            // Grabbed from the floor the grip point starts about 1 m from the hand (a hand 1.0 m up, the crate on the floor): the
            // hands first bring the prop up to arm's length (the player bends to it); only after that is further than an arm reaches let go.
            if (!seated)
            {
                seated = error.magnitude <= controller.Body.ArmReach;
            }
            else if (error.magnitude > controller.Body.ArmReach)
            {
                Release();
                return;
            }

            // The force acts at the centre of mass: the hands set the prop's turn directly (below), so a force at the grip point
            // would only make a torque that the reset throws away by turning the body about its pivot, which moves the centre
            // of mass (measured: the crate then sagged 0.194 m instead of g / w^2 = 0.098 m).
            Held.TakeImpulseAt(force * Time.fixedDeltaTime, body.worldCenterOfMass, controller);
            me.AddForce(new Vector3(-force.x, 0f, -force.z), ForceMode.Force);
            body.WakeUp();

            body.angularVelocity = Vector3.zero;
            body.MoveRotation(Quaternion.RotateTowards(body.rotation, upright, TwistDegreesPerSecond * Time.fixedDeltaTime));
        }

        /// <summary>
        /// Dragging: the hands hold the grip point, which is as high as it is (the floor carries the prop's weight), and pull
        /// it toward the place an arm's length before the chest (<see cref="BodySpec.TorsoHalfDepth"/> + <see cref="BodySpec.ArmReach"/>
        /// bent by <see cref="GrabGeometry.ReachBend"/>) along the line to the player, with the same spring. The arms only pull,
        /// at most <see cref="PushRules.GripLimit"/>; pushing is the arm collider's. The reaction is on the player. Further
        /// from the hand than an arm reaches, the hand lets go.
        /// </summary>
        private void DragStep()
        {
            Rigidbody body = Held.Body;
            Rigidbody me = controller.Rigid;
            Vector3 grip = GripWorld(body);
            Vector3 toPlayer = me.position - grip;
            toPlayer.y = 0f;
            float distance = toPlayer.magnitude;
            if (distance < 1e-3f)
            {
                return;
            }

            Vector3 direction = toPlayer / distance;
            BodySpec spec = controller.Body;
            float handDistance = spec.ArmsFront;
            float stretch = distance - handDistance;
            LastHandDistance = Mathf.Abs(stretch);
            if (stretch > spec.ArmReach)
            {
                Release();
                return;
            }

            if (stretch <= 0f)
            {
                return;
            }

            Vector3 velocity = body.GetPointVelocity(grip) - me.linearVelocity;
            velocity.y = 0f;
            Vector3 force = GripSpring.Force(direction * stretch, velocity, GripSpring.ReducedMass(body.mass, me.mass),
                GripSpring.Seconds, PushRules.GripLimit(spec.Strength));
            if (Vector3.Dot(force, direction) <= 0f)
            {
                return;
            }

            LastForce = force.magnitude;
            Held.TakeImpulseAt(force * Time.fixedDeltaTime, grip, controller);
            me.AddForce(-force, ForceMode.Force);
            body.WakeUp();
        }
    }
}

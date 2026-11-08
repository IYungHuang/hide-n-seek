using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Sticking a breach gel on a cracked wall (the user's pick, 2026-11-08, "蹲下來貼": a visible action, not an instant). Using the item facing a crack
    /// (<see cref="WallKick.TryStickGel"/>: within an arm's reach and the face within <see cref="CrackRules.GelAngleDegrees"/> of straight ahead) starts it:
    /// <list type="number">
    /// <item><description>Aligning: the body is turned square to the wall and walked to <see cref="CrackRules.GelStandAt"/> from its face (backing off or stepping in, slowly, as
    /// a kick does), the legs otherwise still and the mouse's turn ignored: the hands are authored for a wall straight ahead.</description></item>
    /// <item><description>Squatting: the clip <see cref="CrackRules.GelClip"/> (down, hold, rise) plays; the timeline is <see cref="GelPlaceRules"/>. At
    /// <see cref="CrackRules.GelPressSeconds"/> the right hand presses the tube home: the item leaves the belt and the charge is on the wall, unarmed
    /// (<see cref="BreachGel.Create"/>). At <see cref="CrackRules.GelArmSeconds"/> the left hand has drawn the ring: the fuse starts (<see cref="BreachGel.Arm"/>).
    /// The body then rises and the placing ends at <see cref="CrackRules.GelClipSeconds"/>.</description></item>
    /// </list>
    /// Cancelling (grabbed, knocked down, out, observing, a reset, the game paused, the wall gone, the item changed) before the press leaves the item in the belt and
    /// nothing on the wall. Cancelling after the press leaves the charge on the wall and arms it at once: the ring went with the hand. That second rule is a call of
    /// mine for the user to confirm (the alternative: a charge never armed, to be armed by someone else; or taken back to the belt).
    /// </summary>
    public sealed class GelPlacer : MonoBehaviour
    {
        private const float MinStepPress = 0.1f;
        private const float MaxStepPress = 0.3f;
        private const float SettleBelowSpeed = 0.2f;
        private const float TurnDegreesPerSecond = 360f;
        private const float SquareWithinDegrees = 3f;
        private const float StepGiveUpMetres = 0.04f;
        private const float StepCheckSeconds = 0.4f;

        /// <summary>The body takes no longer than this to get square and to the spot; after it the placing is given up (the item stays).</summary>
        private const float AlignGiveUpSeconds = 3f;

        private PlayerRig rig;
        private PlayerController controller;
        private bool aligning;
        private bool squatting;
        private float seconds;
        private float alignedFor;
        private float stepSeconds;
        private float stepCheckAt;
        private Vector3 stepFrom;
        private bool gaveUp;
        private int lastTickFrame = -1;
        private CrackedWall wall;
        private Vector3 normal;

        /// <summary>The charge once the right hand has pressed it home (null before, and after the placing ends it is still the charge on the wall).</summary>
        public BreachGel Gel { get; private set; }

        /// <summary>How many placings have begun (a look cue).</summary>
        public int Count { get; private set; }

        /// <summary>The placing is going on at all (aligning or squatting): the body is held still.</summary>
        public bool IsPlacing => aligning || squatting;

        /// <summary>The squat clip is playing.</summary>
        public bool IsSquatting => squatting;

        /// <summary>Seconds into the squat clip (0 before it starts).</summary>
        public float Seconds => squatting ? seconds : 0f;

        /// <summary>The charge is on the wall (the item has left the belt).</summary>
        public bool Pressed => squatting && GelPlaceRules.Pressed(seconds);

        /// <summary>The stick the placing wants pressed this frame (negative: backing off).</summary>
        public float StepPress { get; private set; }

        /// <summary>The wall's normal toward the body, while placing (the take's wall stands square to the body: the body faces -Normal).</summary>
        public Vector3 Normal => normal;

        private PlayerRig Rig => rig != null ? rig : (rig = GetComponent<PlayerRig>());

        private PlayerController Controller => controller != null ? controller : (controller = GetComponent<PlayerController>());

        /// <summary>
        /// Starts placing the gel in the hand on the crack in front. False (and nothing happens) when the hand has no gel, a placing or a kick is already going,
        /// or no crack is within reach and square enough.
        /// </summary>
        public bool TryBegin()
        {
            if (IsPlacing || Rig == null || !Rig.IsInPlay || Rig.Inventory == null || Rig.Inventory.Slot != PickupType.BreachGel || Rig.Kick.IsWorking)
            {
                return false;
            }

            if (!Rig.Kick.TryStickGel(out CrackedWall crack, out _, out Vector3 faceNormal, out _))
            {
                return false;
            }

            wall = crack;
            normal = faceNormal;
            aligning = true;
            squatting = false;
            seconds = 0f;
            alignedFor = 0f;
            stepSeconds = 0f;
            stepCheckAt = 0f;
            gaveUp = false;
            Gel = null;
            Count++;
            // Called from the use button, after this frame's movement: it is ticked from the next frame on.
            lastTickFrame = Time.frameCount;
            return true;
        }

        /// <summary>
        /// One frame of the placing (called from the controller's movement). Returns whether the body is held still for it.
        /// </summary>
        public bool Tick()
        {
            lastTickFrame = Time.frameCount;
            StepPress = 0f;
            if (!IsPlacing)
            {
                return false;
            }

            bool pressed = Pressed;
            if (!Rig.IsInPlay || !Rig.Controller.IsGrounded || Rig.Controller.IsSliding)
            {
                Cancel();
                return false;
            }

            if (!pressed && (Rig.Inventory == null || Rig.Inventory.Slot != PickupType.BreachGel || wall == null || !wall.IsHittable))
            {
                Cancel();
                return false;
            }

            float dt = Time.deltaTime;
            if (aligning)
            {
                TickAlign(dt);
                return IsPlacing;
            }

            seconds += dt;
            if (!pressed && GelPlaceRules.Pressed(seconds))
            {
                Press();
                if (!IsPlacing)
                {
                    return false;
                }
            }

            if (Gel != null && !Gel.Armed && GelPlaceRules.Armed(seconds))
            {
                Gel.Arm();
            }

            if (seconds >= CrackRules.GelClipSeconds)
            {
                Finish();
                return false;
            }

            return true;
        }

        /// <summary>The body's facing for placing: the wall on its right, <see cref="CrackRules.GelSideDegrees"/> off straight ahead (the side-on kneel the takes are authored for).</summary>
        public Quaternion FacingFor(Vector3 faceNormal)
        {
            Vector3 toward = -faceNormal;
            toward.y = 0f;
            return Quaternion.Euler(0f, -CrackRules.GelSideDegrees, 0f) * Quaternion.LookRotation(toward.normalized, Vector3.up);
        }

        /// <summary>Where the hips of the clip are against where they are at the hold, in the body's frame (m), <paramref name="seconds"/> into the clip.</summary>
        private Vector3 HipsOffset(float seconds, Quaternion facing)
        {
            GelHipsPath.At(seconds, out float forward, out float left);
            return facing * new Vector3(-left, 0f, forward);
        }

        private void TickAlign(float dt)
        {
            alignedFor += dt;
            if (alignedFor > AlignGiveUpSeconds)
            {
                Cancel();
                return;
            }

            // Turned so the wall is on the right, then to the spot the kneeling arms reach it from. The capsule is at the clip's first hips, GelStandAt from the wall
            // (along its normal) at the hold: the clip then carries it along the hips' own path.
            Quaternion square = FacingFor(normal);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, square, TurnDegreesPerSecond * dt);
            float off = Quaternion.Angle(transform.rotation, square);
            Vector3 at = Controller.PhysicalPosition;
            bool atTheSpot = true;
            Vector3 start = HipsOffset(0f, square);
            if (wall.TryAlong(at, -normal, out float along))
            {
                float wanted = CrackRules.GelStandAt + Vector3.Dot(start, normal);
                float error = along - wanted;
                atTheSpot = Mathf.Abs(error) <= CrackRules.GelStandBand * 0.5f + 0.005f;
                if (!atTheSpot && !gaveUp && off < 30f)
                {
                    // Forward is 45 degrees off the wall's normal: it shortens the distance by cos 45 of the step.
                    float closing = Mathf.Max(0.3f, -Vector3.Dot(transform.forward, normal));
                    WalkToTheSpot(at, error / closing);
                }
            }

            bool still = Controller.PlanarVelocity.magnitude < SettleBelowSpeed;
            if (off <= SquareWithinDegrees && (atTheSpot || gaveUp) && (still || gaveUp))
            {
                aligning = false;
                squatting = true;
                seconds = 0f;
                facing = transform.rotation;
            }
        }

        private Quaternion facing = Quaternion.identity;

        /// <summary>
        /// The velocity the clip's hips move the body at this moment (planar, world): the capsule follows the hips so the planted foot stays where it is (no glide back when the
        /// clip ends, no leg or knee into the wall). Zero when not kneeling.
        /// </summary>
        public Vector3 PathVelocity
        {
            get
            {
                if (!squatting)
                {
                    return Vector3.zero;
                }

                const float step = 1f / 30f;
                return (HipsOffset(seconds + step, facing) - HipsOffset(seconds, facing)) / step;
            }
        }

        private void WalkToTheSpot(Vector3 at, float error)
        {
            if (stepSeconds <= 0f)
            {
                stepFrom = at;
                stepCheckAt = 0f;
            }

            stepSeconds += Time.deltaTime;
            if (stepSeconds - stepCheckAt >= StepCheckSeconds)
            {
                if (Vector3.ProjectOnPlane(at - stepFrom, Vector3.up).magnitude < StepGiveUpMetres && Mathf.Abs(error) > CrackRules.GelStandBand)
                {
                    gaveUp = true;
                    return;
                }

                stepFrom = at;
                stepCheckAt = stepSeconds;
            }

            float press = Mathf.Clamp(Mathf.Abs(error) * 2f, MinStepPress, MaxStepPress);
            StepPress = Mathf.Sign(error) * press;
        }

        /// <summary>The right hand has pressed the tube home: the item goes, the charge is on the wall, unarmed.</summary>
        private void Press()
        {
            // Where the tube is in the hand (the charge on the wall lies exactly so, nozzle on the face) and the point of the face nearest its nozzle.
            PlayerBodyView view = Rig.BodyView;
            Vector3 nozzle = default, axis = default;
            Quaternion held = Quaternion.identity;
            bool hasHeld = view != null && view.TryGetHeldGel(out nozzle, out axis, out held);
            CrackedWall crack = null;
            Vector3 point = default, faceNormal = default;
            Transform owner = null;
            bool found = false;
            foreach (CrackedWall candidate in GrayboxGame.Instance.Map.Cracks)
            {
                if (candidate == null)
                {
                    continue;
                }

                Vector3 from = hasHeld ? nozzle : Controller.PhysicalPosition;
                float height = hasHeld ? nozzle.y : Controller.PhysicalPosition.y + CrackRules.GelStickHeight;
                if (candidate.TryStickPoint(from, -normal, hasHeld ? 0.35f : CrackRules.GelStandAt + 0.2f, height, out point, out faceNormal, out owner))
                {
                    crack = candidate;
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                Cancel();
                return;
            }

            Rig.Inventory.Use();
            if (GrayboxGame.Instance != null)
            {
                GrayboxGame.Instance.Stats.AddItemUsed();
            }

            Gel = BreachGel.Create(crack, point, faceNormal, owner, Rig, armed: false, modelTurn: hasHeld ? held : (Quaternion?)null);
            Controller.Jolt(0.15f, 0.15f);
        }

        private void Finish()
        {
            if (Gel != null && !Gel.Armed)
            {
                Gel.Arm();
            }

            Clear();
        }

        /// <summary>
        /// The placing is broken off (grabbed, knocked down, out, observing, a reset, the game paused, the wall gone, the item changed). Before the press nothing has happened
        /// and the item stays in the belt. After it the charge stays on the wall and is armed at once (the ring went with the hand).
        /// </summary>
        public void Cancel()
        {
            if (!IsPlacing)
            {
                return;
            }

            if (Gel != null && !Gel.Armed)
            {
                Gel.Arm();
            }

            Clear();
        }

        private void Clear()
        {
            aligning = false;
            squatting = false;
            seconds = 0f;
            StepPress = 0f;
            wall = null;
            gaveUp = false;
        }

        /// <summary>A frame in which nothing ticked it (the game is paused, the body is held or frozen) is a frame without a placing.</summary>
        private void LateUpdate()
        {
            if (IsPlacing && lastTickFrame != Time.frameCount)
            {
                Cancel();
            }
        }
    }
}

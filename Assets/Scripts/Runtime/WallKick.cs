using HideNSeek.Core;
using UnityEngine;

namespace HideNSeek
{
    /// <summary>
    /// Kicks a cracked wall down while the peek key is held (D-082; the key is the door peek's: facing a door the peek wins, facing a
    /// cracked wall within <see cref="CrackRules.KickReach"/> and <see cref="CrackRules.KickAngleDegrees"/> the kick does). A kick is one cycle of
    /// <see cref="CrackRules.KickSeconds"/> (the clip <c>KickWall</c>, one leg swing and its return); its blow of <see cref="CrackRules.KickMomentum"/>
    /// lands <see cref="CrackRules.KickHitSeconds"/> into the cycle, when the boot is at the wall, through <see cref="CrackedWall.TakeBlow"/>, and
    /// every oni nearby can hear it. The cycle repeats while the key is held. The sole just reaches the wall from <see cref="CrackRules.KickReach"/>
    /// along the facing: nearer than <see cref="CrackRules.KickBand"/> inside that the body first steps back (slowly, like the door peek steps in),
    /// a little farther it steps in to it, and beyond that nothing kicks. Letting go, turning away, being grabbed or the rooms starting to move stops the kick and loses
    /// the leg that was swinging; what the wall has taken stays. The body stands still while it kicks.
    /// <para>
    /// With a crowbar in the hand (D-082) the same key pries instead: the same walk to the spot and the same hold, but the cycle is
    /// <see cref="CrackRules.PrySeconds"/>, the blow <see cref="CrackRules.PryMomentum"/> lands <see cref="CrackRules.PryHitSeconds"/> in, it is
    /// quieter (<see cref="CrackRules.PryLoudness"/>), the spot is where the bar's working end reaches the wall (<see cref="CrackRules.PryReach"/>
    /// from the body's own arms) and it costs no stamina; the bar is not used up.
    /// </para>
    /// </summary>
    public sealed class WallKick : MonoBehaviour
    {
        /// <summary>What a kick costs the stamina pool. Nothing stops a spent body: bare feet always break the wall.</summary>
        public const float StaminaCost = 5f;

        /// <summary>The stick the body is walked to its kicking spot with: in proportion to how far it has to go, between these two (of a full press), so it stops where it should.</summary>
        private const float MinStepPress = 0.1f;

        private const float MaxStepPress = 0.3f;

        /// <summary>The leg swings only once the body has all but stopped (m/s).</summary>
        private const float SwingBelowSpeed = 0.2f;

        /// <summary>Walking to the spot that has moved the body less than this in <see cref="StepCheckSeconds"/> is against something: it kicks from where it stands.</summary>
        private const float StepGiveUpMetres = 0.04f;

        private const float StepCheckSeconds = 0.4f;

        private PlayerController controller;
        private PlayerRig rig;
        private float timer;
        private bool landedThisCycle;
        private bool working;
        private bool prying;
        private float stepSeconds;
        private float stepCheckAt;
        private Vector3 stepFrom;
        private bool gaveUp;
        private int lastTickFrame = -1;

        /// <summary>The stick the kick wants pressed this frame (negative: backing off to the kicking spot); the body stands still otherwise.</summary>
        public float StepPress { get; private set; }

        /// <summary>How many kick cycles have started since the key went down (the look starts the clip anew at each).</summary>
        public int Cycle { get; private set; }

        /// <summary>The key is held with a cracked wall in reach and no crowbar in the hand: the leg is swinging.</summary>
        public bool IsKicking => working && !prying;

        /// <summary>The key is held with a cracked wall in reach and a crowbar in the hand: the bar is working in the crack.</summary>
        public bool IsPrying => working && prying;

        /// <summary>Either: the body is held still at the wall.</summary>
        public bool IsWorking => working;

        /// <summary>How long one cycle takes with what is in the hand.</summary>
        public float CycleSeconds => prying ? CrackRules.PrySeconds : CrackRules.KickSeconds;

        /// <summary>How far through the cycle the leg is (0 to 1; the blow lands at <see cref="CrackRules.KickHitSeconds"/> / <see cref="CrackRules.KickSeconds"/>). 0 when not kicking.</summary>
        public float KickPhase => IsKicking ? Mathf.Clamp01(timer / CrackRules.KickSeconds) : 0f;

        /// <summary>How far through a pry the bar is (0 to 1; it comes down at <see cref="CrackRules.PryHitSeconds"/> / <see cref="CrackRules.PrySeconds"/>). 0 when not prying.</summary>
        public float PryPhase => IsPrying ? Mathf.Clamp01(timer / CrackRules.PrySeconds) : 0f;

        /// <summary>The crowbar is in the hand (whether or not a wall is near).</summary>
        public bool HasCrowbar => Rig != null && Rig.Inventory != null && Rig.Inventory.Slot == PickupType.Crowbar;

        /// <summary>
        /// How far from the axis, along the facing, the working end just reaches a wall from: the sole of a kick, or the bar's end with the bent arms
        /// holding it.
        /// </summary>
        public float ReachFor(bool crowbar) => crowbar ? CrackRules.PryReach(Controller.Body.ArmsFront) : CrackRules.KickReach;

        /// <summary>Kicks that have landed (a test and animation hook).</summary>
        public int Landed { get; private set; }

        /// <summary>The cracked wall that is in reach and in front just now, whether or not the key is held (what the hint shows).</summary>
        public CrackedWall Target { get; private set; }

        private PlayerController Controller => controller != null ? controller : (controller = GetComponent<PlayerController>());

        private PlayerRig Rig => rig != null ? rig : (rig = GetComponent<PlayerRig>());

        /// <summary>
        /// Where a charge would stick for this body now: the cracked wall in front within an arm's reach (the bent arms' front and the arm
        /// straightened by what the bend gives up, <see cref="BodySpec.ArmReach"/> x (1 - <see cref="GrabGeometry.ReachBend"/>)), at hand height, and the body
        /// facing the face within <see cref="CrackRules.GelAngleDegrees"/> of straight at it (a kick takes 60): placing turns the body square to the wall before it
        /// squats, and the hands are authored for that.
        /// </summary>
        public bool TryStickGel(out CrackedWall wall, out Vector3 point, out Vector3 normal, out Transform owner)
        {
            BodySpec body = Controller.Body;
            return TryStickGelWithin(body.ArmsFront + body.ArmReach * (1f - GrabGeometry.ReachBend), out wall, out point, out normal, out owner);
        }

        /// <summary>
        /// <see cref="TryStickGel"/> with the reach given: placing walks the body to <see cref="CrackRules.GelStandAt"/> from the face, a little past the standing arms'
        /// reach, where the squatted arms (authored for it) have the point; the press asks again from there.
        /// </summary>
        public bool TryStickGelWithin(float reach, out CrackedWall wall, out Vector3 point, out Vector3 normal, out Transform owner)
        {
            wall = null;
            point = default;
            normal = default;
            owner = null;
            RoomMap map = GrayboxGame.Instance != null ? GrayboxGame.Instance.Map : null;
            if (map == null || !MayKick())
            {
                return false;
            }

            Vector3 at = Controller.PhysicalPosition;
            float height = at.y + CrackRules.GelStickHeight * Controller.Body.Scale(Controller.CurrentHeight);
            foreach (CrackedWall crack in map.Cracks)
            {
                if (crack != null && crack.TryStickPoint(at, transform.forward, reach, height, out point, out normal, out owner))
                {
                    Vector3 flat = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
                    if (flat.sqrMagnitude > 1e-6f && Vector3.Angle(flat, -normal) > CrackRules.GelAngleDegrees)
                    {
                        point = default;
                        normal = default;
                        owner = null;
                        continue;
                    }

                    wall = crack;
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// How far under the lens the chisel stands in the wall while prying (m): the look's own choice, authored in tools/blender/pry_arm_poses.py (SEAM_BELOW_LENS). At the
        /// chest's 1.0 m the left fist would be 0.6 m from its shoulder, out of an arm's reach, and the hands would leave the 60 degree view; 0.35 m under the lens of a standing
        /// body (1.65 m) is 1.30 m over the floor. A look only: no rule reads it.
        /// </summary>
        public const float PryTipBelowLens = 0.35f;

        /// <summary>
        /// Where the bar's chisel stands while prying: on the face of the wall the body faces, straight ahead along the facing, <see cref="PryTipBelowLens"/> under the lens.
        /// It is a point on the wall's face itself (read from its colliders in the world, so it follows a room that moves). The takes put the chisel exactly there from
        /// <see cref="CrackRules.PryReach"/>; a body facing the middle of the wall has it in the joint between the wall's two panels (the seam); one standing off the middle
        /// has the chisel on the panel in front of it, not in the seam. False when no cracked wall is in front.
        /// </summary>
        public bool TryPryTip(out Vector3 tip)
        {
            tip = default;
            if (Target == null)
            {
                return false;
            }

            Vector3 at = Controller.PhysicalPosition;
            Vector3 flat = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            if (!Target.TryAlong(at, flat, out float along))
            {
                return false;
            }

            float lens = Controller.Body.EyeHeight * Controller.Body.Scale(Controller.CurrentHeight);
            tip = new Vector3(at.x, at.y + lens - PryTipBelowLens, at.z) + flat * along;
            return true;
        }

        /// <summary>Chest height above the feet, standing (the body's position is at its feet): where a charge goes on the wall and where the bar's grip is held, scaled with the posture.</summary>
        internal float ChestHeight => 1.0f * Controller.Body.Scale(Controller.CurrentHeight);

        /// <summary>Whether this body may kick at all just now: playing, on its feet, not held or knocked down, not sliding or climbing.</summary>
        private bool MayKick()
        {
            PlayerController body = Controller;
            PlayerRig owner = Rig;
            if (body == null || owner == null || !owner.IsInPlay || body.Frozen || !body.IsGrounded || body.IsSliding || body.Climb.IsClimbing)
            {
                return false;
            }

            return owner.Grab == null || (!owner.Grab.IsBusy && !owner.Grab.IsKnockedDown);
        }

        /// <summary>
        /// Called once per frame with whether the key is held and no door took it; returns whether the body is held still for a kick (swinging, or
        /// backing off to the spot it kicks from).
        /// </summary>
        public bool Tick(bool held)
        {
            lastTickFrame = Time.frameCount;
            StepPress = 0f;
            bool crowbar = HasCrowbar;
            if (working && crowbar != prying)
            {
                // The hand's item changed under the swing: the cycle in progress is lost.
                Stop();
            }

            float reach = ReachFor(crowbar);
            RoomMap map = GrayboxGame.Instance != null ? GrayboxGame.Instance.Map : null;
            Target = map != null && MayKick() ? map.CrackNear(Controller.PhysicalPosition, transform.forward, reach + CrackRules.KickStepIn) : null;
            if (!held || Target == null)
            {
                Stop();
                return false;
            }

            // The sole has to cover the distance along the facing, not the nearest one: at an angle the wall is farther than it looks.
            Vector3 at = Controller.PhysicalPosition;
            if (Target.TryAlong(at, transform.forward, out float along))
            {
                float spot = reach - CrackRules.KickBand * 0.5f;
                float error = along - spot;
                float farthest = reach + CrackRules.KickStepIn;
                if (along > farthest)
                {
                    Target = null;
                    Stop();
                    return false;
                }

                if (!working)
                {
                    bool atTheSpot = Mathf.Abs(error) <= CrackRules.KickBand * 0.5f + 0.005f && Controller.PlanarVelocity.magnitude < SwingBelowSpeed;
                    if (!atTheSpot && !gaveUp)
                    {
                        WalkToTheSpot(at, error);
                        return true;
                    }
                }
            }

            if (!working)
            {
                working = true;
                prying = crowbar;
                Cycle++;
            }

            float hit = prying ? CrackRules.PryHitSeconds : CrackRules.KickHitSeconds;
            timer += Time.deltaTime;
            if (!landedThisCycle && timer >= hit)
            {
                landedThisCycle = true;
                Land(Target);
            }

            if (timer >= CycleSeconds)
            {
                timer -= CycleSeconds;
                landedThisCycle = false;
                Cycle++;
            }

            return working;
        }

        /// <summary>
        /// Not at the spot the sole just reaches the wall from: walk to it slowly, backing off when too near, stepping in when a little too far
        /// (as the door peek steps up), and kick from where the body stands when something stops it.
        /// </summary>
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
                if (Vector3.ProjectOnPlane(at - stepFrom, Vector3.up).magnitude < StepGiveUpMetres && Mathf.Abs(error) > CrackRules.KickBand)
                {
                    gaveUp = true;
                    return;
                }

                stepFrom = at;
                stepCheckAt = stepSeconds;
            }

            // A press that leaves out the last stretch to the braking: the body is carried on a little after the stick is let go.
            float press = Mathf.Clamp(Mathf.Abs(error) * 2f, MinStepPress, MaxStepPress);
            StepPress = Mathf.Abs(error) <= CrackRules.KickBand * 0.5f ? 0f : Mathf.Sign(error) * press;
        }

        private void Land(CrackedWall wall)
        {
            Landed++;
            if (prying)
            {
                // The bar does the work: a shorter jolt, no cost to the body.
                Controller.Jolt(0.2f, 0.2f);
                (Controller.InputSource as PadSlotInput)?.Rumble(0.4f, 0.2f, 0.15f);
                // The blow lands where the chisel is wedged (a crater there, and a sign hanging over it comes off), not at the feet like a kick.
                Vector3 struck = TryPryTip(out Vector3 tip) ? tip : Controller.PhysicalPosition + transform.forward * 0.5f;
                wall.TakeBlow(CrackRules.PryMomentum, CrackRules.PryLoudness, struck, Controller);
                return;
            }

            Controller.Jolt(0.35f, 0.25f);
            (Controller.InputSource as PadSlotInput)?.Rumble(0.6f, 0.3f, 0.2f);
            PlayerStamina stamina = GetComponent<PlayerStamina>();
            if (stamina != null)
            {
                stamina.EnsurePool().Drain(StaminaCost);
            }

            wall.TakeBlow(CrackRules.KickMomentum, CrackRules.KickLoudness, Controller.PhysicalPosition + transform.forward * 0.5f, Controller);
        }

        /// <summary>The leg comes down: the kick in progress is lost, the wall keeps what it took.</summary>
        public void Stop()
        {
            working = false;
            prying = false;
            timer = 0f;
            landedThisCycle = false;
            stepSeconds = 0f;
            stepCheckAt = 0f;
            gaveUp = false;
        }

        /// <summary>A frame in which nothing ticked it (the game is paused, the body is held or frozen) is a frame without a kick.</summary>
        private void LateUpdate()
        {
            if (lastTickFrame != Time.frameCount)
            {
                Target = null;
                Stop();
            }
        }
    }
}

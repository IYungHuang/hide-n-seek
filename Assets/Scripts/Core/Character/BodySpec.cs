using System;

namespace HideNSeek.Core
{
    /// <summary>
    /// How big a character is as far as the rules care: where it is seen and seen from, how far it reaches, what it
    /// pushes against. The look (model, skeleton, animation) is separate and never read by the rules.
    /// </summary>
    [Serializable]
    public sealed class BodySpec : IPhysicalProperties
    {
        public float Radius = 0.35f;
        public float Height = 1.8f;

        /// <summary>Height of the eyes above the character's pivot (the oni's pivot is its centre, the player's is at its feet).</summary>
        public float EyeHeight = 1.65f;

        /// <summary>How far in front of the centre the eyes are (long creatures look from their head).</summary>
        public float EyeForward;

        /// <summary>Height above the pivot that other characters aim at when they check whether they can see this one.</summary>
        public float SightTargetHeight = 1.5f;

        /// <summary>Height used to check whether a wall is between someone and this character's body.</summary>
        public float ChestHeight = 1.0f;

        /// <summary>Height of the shoulder joints above the feet: where a charging body meets a prop. Measured from the model; scales with posture.</summary>
        public float ShoulderHeight = 1.4f;

        /// <summary>How far from the centre this character can catch someone.</summary>
        public float CatchReach = 1.4f;

        /// <summary>Where a first-person camera sits, above the pivot.</summary>
        public float CameraHeight = 1.65f;

        /// <summary>
        /// How far ahead of the body's axis a first-person camera sits (m): the eyes are ahead of the torso. The capsule is the
        /// torso (the user's pick, 2026-11-03, "身體對齊膠囊"); with the camera on the axis the drawn body hung 0.2 m behind it, so a
        /// chest stopped 0.31 m short of a wall and the hands 0.38 m short of what they pushed.
        /// </summary>
        public float CameraAhead = 0f;

        /// <summary>
        /// Where the arms start, ahead of the body's axis (m; NaN = at the torso's front, <see cref="TorsoHalfDepth"/>, the rule the
        /// onis' measured reach was set with). With <see cref="ArmReach"/> bent by <see cref="GrabGeometry.ReachBend"/> it is how far
        /// the hands reach (<see cref="ArmsFront"/>): a push lands there and a drag holds there.
        /// </summary>
        public float ArmsRootAhead = float.NaN;

        /// <summary>How far ahead of the body's axis the bent arms put the hands (m).</summary>
        public float ArmsFront => (float.IsNaN(ArmsRootAhead) ? TorsoHalfDepth : ArmsRootAhead) + ArmReach * GrabGeometry.ReachBend;

        /// <summary>Kilograms. Heavier bodies start, stop and turn more slowly for the same force.</summary>
        public float Mass = 70f;

        /// <summary>Friction of this body lying on the floor (clothing on concrete, quoted 0.4-0.6; a stated value): how a thrown or knocked-down body slides (<see cref="FlingRules"/>).</summary>
        public float LyingFriction = 0.5f;

        /// <summary>How bouncy a hit on this body is. People are soft.</summary>
        public float Restitution = 0.2f;

        /// <summary>What the arms and soles can hold, pull, grip and grip the floor with. The player is an average adult; onis scale with mass.</summary>
        public StrengthSpec Strength = StrengthSpec.Human;

        float IPhysicalProperties.Mass => Mass;
        float IPhysicalProperties.Restitution => Restitution;
        bool IPhysicalProperties.Anchored => false;

        /// <summary>Newtons the legs push with to speed up. 420 N on 70 kg is 6 m/s2: about 0.8 s from standing to a run, like a person.</summary>
        public float DriveForce = 420f;

        /// <summary>Newtons the feet dig in with to slow down or turn. 630 N on 70 kg is 9 m/s2: a run stops in about 1.2 m.</summary>
        public float BrakeForce = 630f;

        /// <summary>Height while crouched. Eyes, sight target, chest, camera and grab band scale with the height (<see cref="Scale"/>).</summary>
        public float CrouchHeight = 1.1f;

        /// <summary>Height while sliding.</summary>
        public float SlideHeight = 0.6f;

        /// <summary>Lowest point this character's grab reaches while standing, above its feet. Bodies that do not catch leave it 0.</summary>
        public float GrabLow;

        /// <summary>Highest point this character's grab reaches while standing, above its feet.</summary>
        public float GrabHigh;

        /// <summary>
        /// Half the front-to-back depth of the model's torso, measured by <c>BodyMeasure</c> from the model (the rules never
        /// read a look at run time, D-039). Together with <see cref="ArmReach"/> it sets how far apart a grab holds two bodies.
        /// </summary>
        public float TorsoHalfDepth = 0.2f;

        /// <summary>Shoulder joint to the first knuckle of the middle finger along the arm bones, measured by <c>BodyMeasure</c>.</summary>
        public float ArmReach = 0.65f;

        /// <summary>
        /// The chest block of the model (hip joint to shoulder joints) as a box in the body's frame, measured by
        /// <c>BodyMeasure</c>: half its side-to-side width...
        /// </summary>
        public float ArmourHalfWidth;

        /// <summary>...how far its front lies ahead of the body's vertical axis...</summary>
        public float ArmourFront;

        /// <summary>...how far its back lies behind the axis (the back tanks of the heavy oni)...</summary>
        public float ArmourBack;

        /// <summary>...and the heights of its underside and top above the feet while standing (scaled with posture, <see cref="Scale"/>).</summary>
        public float ArmourBottom;

        public float ArmourTop;

        /// <summary>
        /// The shoulder block (the pauldrons, rigid armour that is part of the body, the user's pick of 2026-11-02) as a second box
        /// in the body's frame, measured by <c>BodyMeasure</c>: half its side-to-side width (across both shoulders)...
        /// </summary>
        public float ShoulderHalfWidth;

        /// <summary>...how far its front lies ahead of the body's vertical axis...</summary>
        public float ShoulderFront;

        /// <summary>...how far its back lies behind the axis...</summary>
        public float ShoulderBack;

        /// <summary>...and the heights of its underside (the shoulder joint) and top above the feet while standing (scaled with posture, <see cref="Scale"/>).</summary>
        public float ShoulderBottom;

        public float ShoulderTop;

        /// <summary>
        /// The lower-body block (the boots and greaves, body like the chest armour and shoulder plates, the user's pick of 2026-11-02,
        /// "加下半身塊") as a third box in the body's frame, measured by <c>BodyMeasure</c>: half its side-to-side width...
        /// </summary>
        public float LegHalfWidth;

        /// <summary>...how far its front lies ahead of the body's vertical axis...</summary>
        public float LegFront;

        /// <summary>...how far its back lies behind the axis...</summary>
        public float LegBack;

        /// <summary>
        /// ...and the heights of its underside and top above the feet while standing (scaled with posture, <see cref="Scale"/>).
        /// The underside is the highest edge a body steps onto (0.35 m), not the floor: a box down to the floor would drag on it and
        /// block the step-up; below it the feet stay the solver's.
        /// </summary>
        public float LegBottom;

        public float LegTop;

        /// <summary>
        /// The body has an authored door push pose (the user's pick, 2026-11-02: the heavy onis push doors with their hands, relaxed), so
        /// its hands come out toward a door leaf before its chest meets it (<c>PushHands</c>). False for the survivor (it has no leaf-pushing
        /// hands rule). The Stalker plays the heavy oni's push pose (the user's pick, 2026-11-03). Data, not read from a model.
        /// </summary>
        public bool PushesDoorsWithHands;

        /// <summary>
        /// The measured lower-body block leaves the capsule (to a side, to the front or to the back). Only such a body gets a third
        /// box for it; the survivor's and the Stalker's legs are inside their capsules.
        /// </summary>
        public bool HasLegs => LegTop > LegBottom && (LegHalfWidth > Radius || LegFront > Radius || LegBack > Radius);

        /// <summary>
        /// The measured shoulder block leaves the capsule (to a side, to the front or to the back). Only such a body gets a second
        /// box for it; the survivor's and the Stalker's shoulders are inside their capsules.
        /// </summary>
        public bool HasShoulders => ShoulderTop > ShoulderBottom && (ShoulderHalfWidth > Radius || ShoulderFront > Radius || ShoulderBack > Radius);

        /// <summary>
        /// The measured chest block leaves the capsule: it reaches past <see cref="Radius"/> to a side, to the front or to
        /// the back. Only such a body gets a collider for it (a torso inside the capsule is already the capsule).
        /// </summary>
        public bool HasArmour => ArmourTop > ArmourBottom && (ArmourHalfWidth > Radius || ArmourFront > Radius || ArmourBack > Radius);

        /// <summary>
        /// The furthest the armour (chest block, shoulder block and lower-body block) reaches from the body's axis in a straight line to a side, to
        /// the front or to the back; 0 without any.
        /// </summary>
        public float ArmourReach
        {
            get
            {
                float reach = HasArmour ? Math.Max(ArmourHalfWidth, Math.Max(ArmourFront, ArmourBack)) : 0f;
                if (HasShoulders)
                {
                    reach = Math.Max(reach, Math.Max(ShoulderHalfWidth, Math.Max(ShoulderFront, ShoulderBack)));
                }

                return HasLegs ? Math.Max(reach, Math.Max(LegHalfWidth, Math.Max(LegFront, LegBack))) : reach;
            }
        }

        /// <summary>
        /// The half width this body needs to pass something spanning <paramref name="bottom"/> to <paramref name="top"/> above
        /// the floor, standing: <see cref="ClearanceRadius(float, float, bool)"/>.
        /// </summary>
        public float ClearanceRadius(float bottom, float top) => ClearanceRadius(bottom, top, false);

        /// <summary>
        /// The half width this body needs to pass something spanning <paramref name="bottom"/> to <paramref name="top"/> above
        /// the floor: the widest half width among the colliders (chest block, shoulder block, lower-body block) that block meets, otherwise the
        /// capsule's radius, and never less than the radius. A block meets a collider when its span overlaps the height the
        /// collider occupies in the body's posture: standing, or <paramref name="crouched"/> (the collider's height range scales
        /// with the crouch, its width does not). A body walks facing the way it goes, so the width across its travel is what a
        /// gap must fit; the blocks' front and back extents lie along the travel. Which posture a body has at a place is the
        /// map's to say (standing where there is headroom, crouched only where a low ceiling forces it): a 1.2 m crate passes
        /// under the standing shoulders (from 1.69 m) and meets only the chest block.
        /// </summary>
        public float ClearanceRadius(float bottom, float top, bool crouched)
        {
            float width = Radius;
            float scale = crouched ? Math.Min(1f, Scale(CrouchHeight)) : 1f;
            if (HasArmour && top > ArmourBottom * scale && bottom < ArmourTop * scale)
            {
                width = Math.Max(width, ArmourHalfWidth);
            }

            if (HasShoulders && top > ShoulderBottom * scale && bottom < ShoulderTop * scale)
            {
                width = Math.Max(width, ShoulderHalfWidth);
            }

            if (HasLegs && top > LegBottom * scale && bottom < LegTop * scale)
            {
                width = Math.Max(width, LegHalfWidth);
            }

            return width;
        }

        /// <summary>Seconds for a full change between standing and crouching.</summary>
        public float PostureSeconds = 0.25f;

        /// <summary>Seconds to drop from standing into a slide: much quicker than crouching.</summary>
        public float SlideDropSeconds = 0.1f;

        /// <summary>Whether this character archetype is susceptible to floor spike hazards.</summary>
        public bool VulnerableToFloorSpikes = true;

        /// <summary>Speed multiplier applied while limping from a spike puncture.</summary>
        public float SpikeSlowFactor = 0.5f;

        /// <summary>Duration of the limping slow in seconds.</summary>
        public float SpikeSlowDuration = 4.0f;

        /// <summary>Whether this character archetype can be stunned by high-beam flashlight strobes.</summary>
        public bool VulnerableToFlashlightStun = true;

        /// <summary>Duration of the flashlight dazzle stun in seconds.</summary>
        public float FlashlightStunDuration = 2.5f;

        public float HeightOf(Posture posture)
        {
            switch (posture)
            {
                case Posture.Crouch: return CrouchHeight;
                case Posture.Slide: return SlideHeight;
                default: return Height;
            }
        }

        /// <summary>How much of the standing body is left at <paramref name="height"/>; standing heights times this give the posed ones.</summary>
        public float Scale(float height) => Height <= 0f ? 1f : height / Height;

        public static BodySpec Player() => new BodySpec
        {
            // Measured from the model (Hide-N-Seek > Measure Bodies).
            TorsoHalfDepth = 0.16f,
            ArmReach = 0.65f,
            ShoulderHeight = 1.41f,
            ArmourHalfWidth = 0.18f,
            ArmourFront = 0.12f,
            ArmourBack = 0.17f,
            ArmourBottom = 0.96f,
            ArmourTop = 1.41f,
            ShoulderHalfWidth = 0.24f,
            ShoulderFront = 0.01f,
            ShoulderBack = 0.15f,
            ShoulderBottom = 1.44f,
            ShoulderTop = 1.50f,
            LegHalfWidth = 0.21f,
            LegFront = 0.08f,
            LegBack = 0.12f,
            LegBottom = 0.35f,
            LegTop = 0.75f,
            // The measured shoulders' half width (0.24) and a hair (the user's pick, 2026-11-03, "縮成 0.25 m"): with 0.35 the chest
            // stopped 0.23 m short of a wall and the bent arms reached only 0.15 m past the capsule.
            Radius = 0.25f,
            Height = 1.8f,
            EyeHeight = 1.65f,
            SightTargetHeight = 1.5f,
            ChestHeight = 1.0f,
            CameraHeight = 1.65f,
            // From the survivor's rig in FP_Body.blend: the first-person eye (FP_ViewCam, 0.14 m ahead of the root) is 0.16 m ahead of the
            // torso's middle (hips and upper chest, 0.02 m behind the root), and the shoulder joints are 0.05 m behind it.
            CameraAhead = 0.16f,
            ArmsRootAhead = -0.05f,
            Mass = 70f,
            DriveForce = 420f,
            BrakeForce = 630f,
            CrouchHeight = 1.1f,
            SlideHeight = 0.6f,
            PostureSeconds = 0.25f
        };

        public static BodySpec Oni() => WithStrength(new BodySpec
        {
            // Measured from the model (Hide-N-Seek > Measure Bodies).
            TorsoHalfDepth = 0.67f,
            ArmReach = 0.97f,
            ShoulderHeight = 1.66f,
            ArmourHalfWidth = 0.40f,
            ArmourFront = 0.54f,
            ArmourBack = 0.58f,
            ArmourBottom = 1.10f,
            ArmourTop = 1.66f,
            ShoulderHalfWidth = 0.67f,
            ShoulderFront = 0.20f,
            ShoulderBack = 0.25f,
            ShoulderBottom = 1.69f,
            ShoulderTop = 1.84f,
            LegHalfWidth = 0.57f,
            LegFront = 0.43f,
            LegBack = 0.20f,
            LegBottom = 0.35f,
            LegTop = 1.13f,
            PushesDoorsWithHands = true,
            Radius = 0.45f,
            Height = 2.2f,
            EyeHeight = 0.8f,
            EyeForward = 0f,
            SightTargetHeight = 1.5f,
            ChestHeight = 1.0f,
            CatchReach = 1.4f,
            CameraHeight = 1.65f,
            // A big 150 kg brute: 3.5 m/s2 to get going and 5 m/s2 to stop or turn, so it is slow off the mark and wide in corners.
            Mass = 150f,
            DriveForce = 525f,
            BrakeForce = 750f,
            // Crouched it fits a 1.2 m gap; its grab drops with it.
            CrouchHeight = 1.1f,
            SlideHeight = 1.1f,
            GrabLow = 0.8f,
            GrabHigh = 2.0f,
            PostureSeconds = 0.5f
        });

        public static BodySpec Breaker() => WithStrength(new BodySpec
        {
            // Measured from the model (Hide-N-Seek > Measure Bodies).
            TorsoHalfDepth = 0.79f,
            ArmReach = 1.15f,
            ShoulderHeight = 1.96f,
            ArmourHalfWidth = 0.47f,
            ArmourFront = 0.63f,
            ArmourBack = 0.68f,
            ArmourBottom = 1.30f,
            ArmourTop = 1.96f,
            ShoulderHalfWidth = 0.79f,
            ShoulderFront = 0.23f,
            ShoulderBack = 0.29f,
            ShoulderBottom = 2.00f,
            ShoulderTop = 2.17f,
            LegHalfWidth = 0.68f,
            LegFront = 0.50f,
            LegBack = 0.23f,
            LegBottom = 0.35f,
            LegTop = 1.34f,
            PushesDoorsWithHands = true,
            Radius = 0.48f,
            Height = 2.3f,
            EyeHeight = 0.85f,
            EyeForward = 0f,
            SightTargetHeight = 1.6f,
            ChestHeight = 1.1f,
            CatchReach = 1.6f,
            CameraHeight = 1.65f,
            Mass = 220f,
            DriveForce = 660f,
            BrakeForce = 880f,
            CrouchHeight = 1.6f, // Too tall to crawl in 1.2m low passage
            SlideHeight = 1.6f,
            GrabLow = 0.8f,
            GrabHigh = 2.2f,
            PostureSeconds = 0.6f,
            VulnerableToFloorSpikes = false, // Immune to spikes
            SpikeSlowFactor = 1.0f,
            SpikeSlowDuration = 0f,
            VulnerableToFlashlightStun = true,
            FlashlightStunDuration = 1.2f // Heavy resistance to stun
        });

        public static BodySpec Stalker() => WithStrength(new BodySpec
        {
            // The heavy oni's push pose, retargeted (the user's pick, 2026-11-03).
            PushesDoorsWithHands = true,
            // Measured from the model (Hide-N-Seek > Measure Bodies).
            TorsoHalfDepth = 0.24f,
            ArmReach = 0.57f,
            ShoulderHeight = 1.36f,
            ArmourHalfWidth = 0.15f,
            ArmourFront = 0.24f,
            ArmourBack = 0.19f,
            ArmourBottom = 1.02f,
            ArmourTop = 1.36f,
            ShoulderHalfWidth = 0.18f,
            ShoulderFront = 0.14f,
            ShoulderBack = 0.19f,
            ShoulderBottom = 1.38f,
            ShoulderTop = 1.46f,
            LegHalfWidth = 0.24f,
            LegFront = 0.19f,
            LegBack = 0.10f,
            LegBottom = 0.35f,
            LegTop = 0.92f,
            Radius = 0.32f,
            Height = 1.75f,
            EyeHeight = 0.75f,
            EyeForward = 0f,
            SightTargetHeight = 1.3f,
            ChestHeight = 0.85f,
            CatchReach = 1.3f,
            CameraHeight = 1.5f,
            Mass = 65f,
            DriveForce = 455f,
            BrakeForce = 650f,
            CrouchHeight = 0.85f, // Fits easily into 1.2m low passage
            SlideHeight = 0.85f,
            GrabLow = 0.5f,
            GrabHigh = 1.8f,
            PostureSeconds = 0.2f,
            VulnerableToFloorSpikes = true,
            SpikeSlowFactor = 0.4f, // Severely hurt by spikes
            SpikeSlowDuration = 5.0f,
            VulnerableToFlashlightStun = true,
            FlashlightStunDuration = 3.5f // Extremely vulnerable to light
        });

        /// <summary>Arm strength follows body mass (<see cref="StrengthSpec.ForMass"/>).</summary>
        private static BodySpec WithStrength(BodySpec body)
        {
            body.Strength = StrengthSpec.ForMass(body.Mass);
            return body;
        }

        public static BodySpec ForArchetype(OniArchetype archetype) => OniArchetypeCatalog.For(archetype).Body();
    }
}

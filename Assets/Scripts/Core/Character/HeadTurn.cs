using System;

namespace HideNSeek.Core
{
    /// <summary>
    /// How an oni's head turns toward the way it looks (the user's pick, 2026-11-02, "頭跟著視線轉"; drafted, awaiting the user's
    /// confirmation of the look). The rule of sight (<c>OniController.SightDirection</c>) is untouched and never delayed; this is
    /// looks only (D-039): the head follows where the rules say the oni looks, never the other way round, so a player reading
    /// the head reads the real line of sight (D-007).
    /// <para>
    /// <b>Speed.</b> The head turns toward the wanted yaw at <see cref="SpeedFor"/>: the main sequence of human head movements
    /// (peak velocity grows with amplitude), v = <see cref="RestSpeed"/> + k * error, capped at <see cref="PeakSpeed"/>.
    /// <see cref="PeakSpeed"/> 200 deg/s: yaw head turns of healthy adults asked to turn quickly reach speeds "up to and beyond
    /// 200 deg/s for large turns" with sigmoid trajectories (a review of head movement in hearing research, found by search and
    /// not re-read in full; voluntary maxima of 250 deg/s are seen in sensor studies of 65 people, and 780 deg/s median maxima in
    /// vigorous locomotion work, so 200 is the quiet end, the pace of a turn that is not a startle).
    /// <see cref="RestSpeed"/> 13.22 deg/s is the intercept of the fit "peak head velocity = 13.22 + 1.27 * amplitude" of the
    /// eye-head gaze-shift study in Royal Society Open Science 2024 ("Active head movements contribute to spatial updating across
    /// gaze shifts"; the fit is for head movements of about 20 degrees). The slope is not that study's 1.27 /s: that would reach
    /// the cap only at 147 degrees and make a 90 degree turn crawl for 1.8 s. It is the one that makes the largest jump the sight
    /// rule can produce, <see cref="ReferenceAmplitude"/> 90 degrees (a side step turns the cone a quarter turn at once), start
    /// exactly at the cap: k = (peak - rest) / reference = 2.08 /s. Smaller jumps start slower, as on the main sequence. This is a
    /// stated model, not a measurement of an oni.
    /// </para>
    /// <para>
    /// <b>Range and split.</b> A head turns on the trunk through the cervical spine (<see cref="CervicalRange"/> 72 degrees to each
    /// side, checked 2026-11-03: active rotation in 300 healthy adults aged 18-29 measured 71.1 +- 10.5 / 70.2 +- 9.7 degrees right /
    /// left with a digital goniometer, falling about 2 degrees a decade; the 80 often quoted came from a rheumatoid sample; C1-C2's
    /// share of it is 45-73 % across studies, most 50-60 %, so <see cref="HeadShareOfCervical"/> 0.5 stays) and through the thoracic
    /// spine (<see cref="ThoracicRange"/> 35 degrees to each side: White and Panjabi's segment ranges, about 7 degrees in the upper,
    /// 5 in the middle and 2-3 in the lowest segments, add up to roughly that) and the lumbar spine (<see cref="LumbarRange"/> 5
    /// degrees, the same tables' 1-2 degrees per segment; in vivo whole thoracic rotation measured about 85 degrees in all, about 42
    /// to a side). At rest every part works the same fraction of its own range (the neck is not left at its stop while the trunk
    /// stands still). The head bone (C0-C2) takes <see cref="HeadShareOfCervical"/> of the cervical part, the neck bone the other
    /// half; the trunk part (<see cref="TrunkRange"/>) goes equally to the spine bones the rig has.
    /// </para>
    /// <para>
    /// <b>The head leads, the trunk follows</b> (the user's pick, 2026-11-03: turning every part together looked unnatural). People
    /// turn eyes first, then the head, then the upper body, then the feet, and the trunk's part of a large gaze shift comes late in
    /// it (Anastasopoulos et al., fast gaze reorientations by eye, head, trunk and legs, PMC4369292). So the trunk's part of a turn
    /// does not jump with the look: it follows its at-rest share (<see cref="TrunkShare"/>) as a critically damped spring that
    /// settles to within 5 % in <see cref="TrunkSettleSeconds"/> (it starts with no speed, so it lags; the number is a stated model,
    /// no source gave the head-to-trunk lag), and the neck takes the rest at once, so the face stays on the look while the trunk
    /// comes round and the neck gives its angle back. The neck never goes past its own range: beyond it the trunk is pulled along.
    /// </para>
    /// <para>
    /// <b>The face, not the head bone, is aimed</b> (the user's pick, 2026-11-02, "頭轉角度不足的就用身體轉動去補償"). What a player
    /// reads is the face; on a model whose face is skinned only partly to the head bone (the heavy oni's helmet and mask: 0.4 head,
    /// 0.6 chest, <c>HELMET_HEAD_SHARE</c> in <c>tools/rig_meshy_oni.py</c>) the face turns by trunk + share * cervical, so the same
    /// fraction of every range is asked for until the face itself is on the sight: f = turn / <see cref="RangeFor"/>(share). The
    /// face can stand at most <see cref="RangeFor"/> from the pelvis (120 degrees for a face wholly on the head, 72 for the helmet);
    /// a wanted look further round is clamped to it. A share of 1 is a plain head.
    /// </para>
    /// </summary>
    /// <summary>
    /// How far one kind turns its look through the neck and through the trunk (degrees to each side). <see cref="HeadTurn.Human"/> is the
    /// anatomy in <see cref="HeadTurn"/>'s comment; a kind may differ (the user's pick, 2026-11-03: the heavy oni's helmet sits on a ring
    /// collar, so its neck turns less and its armoured trunk more, <c>OniLook.HeadRanges</c>). Looks only, like the rest of the head turn.
    /// </summary>
    public readonly struct HeadTurnRanges
    {
        public readonly float Cervical;
        public readonly float Trunk;

        public HeadTurnRanges(float cervical, float trunk)
        {
            Cervical = cervical;
            Trunk = trunk;
        }

        /// <summary>The most a face that follows <paramref name="faceShareOfHead"/> of the head bone can be turned from the pelvis.</summary>
        public float RangeFor(float faceShareOfHead) => Trunk + Math.Max(0f, Math.Min(1f, faceShareOfHead)) * Cervical;
    }

    public static class HeadTurn
    {
        /// <summary>A person's ranges: cervical <see cref="CervicalRange"/>, trunk <see cref="TrunkRange"/>.</summary>
        public static readonly HeadTurnRanges Human = new HeadTurnRanges(CervicalRange, ThoracicRange + LumbarRange);

        public const float PeakSpeed = 200f;
        public const float RestSpeed = 13.22f;
        public const float ReferenceAmplitude = 90f;
        public const float CervicalRange = 72f;
        public const float ThoracicRange = 35f;
        public const float LumbarRange = 5f;
        public const float HeadShareOfCervical = 0.5f;

        /// <summary>The trunk's share of a turn: thoracic and lumbar spine.</summary>
        public const float TrunkRange = ThoracicRange + LumbarRange;

        /// <summary>The slope of speed against remaining error (1/s): the largest jump starts at the peak.</summary>
        public const float Slope = (PeakSpeed - RestSpeed) / ReferenceAmplitude;

        /// <summary>The most a face wholly on the head bone can be turned from the pelvis (cervical plus trunk).</summary>
        public const float TotalRange = CervicalRange + TrunkRange;

        /// <summary>The most a face that follows <paramref name="faceShareOfHead"/> of the head bone (the rest on the top of the trunk) can be turned from the pelvis.</summary>
        public static float RangeFor(float faceShareOfHead)
        {
            return TrunkRange + Clamp01(faceShareOfHead) * CervicalRange;
        }

        private static float Clamp01(float v)
        {
            return Math.Max(0f, Math.Min(1f, v));
        }

        /// <summary>Seconds the look-at takes to fade out when an authored performance (roar, attack, hold) begins: the controller's own cross-fade into the roar (0.15 s).</summary>
        public const float FadeOutSeconds = 0.15f;

        /// <summary>Seconds it takes to come back: the controller's own cross-fade out of the roar (0.20 s).</summary>
        public const float FadeInSeconds = 0.20f;

        /// <summary>Seconds a turn of <paramref name="amplitude"/> degrees takes from the first step to arrival (the speed rule integrated; a turn above the reference amplitude first runs at the cap).</summary>
        public static float TurnSeconds(float amplitude)
        {
            float a = Math.Abs(amplitude);
            float atCap = Math.Max(0f, a - ReferenceAmplitude) / PeakSpeed;
            float rest = Math.Min(a, ReferenceAmplitude);
            return atCap + (float)Math.Log(1.0 + Slope * rest / RestSpeed) / Slope;
        }

        /// <summary>Signed shortest angle from <paramref name="from"/> to <paramref name="to"/> in degrees (-180..180].</summary>
        public static float DeltaAngle(float from, float to)
        {
            float d = (to - from) % 360f;
            if (d > 180f) d -= 360f;
            if (d <= -180f) d += 360f;
            return d;
        }

        /// <summary>Degrees per second the head turns at with <paramref name="error"/> degrees still to go.</summary>
        public static float SpeedFor(float error)
        {
            return Math.Min(PeakSpeed, RestSpeed + Slope * Math.Abs(error));
        }

        /// <summary>One step of the head's yaw toward the wanted one; never faster than <see cref="SpeedFor"/> and never past it.</summary>
        public static float Step(float current, float wanted, float deltaTime)
        {
            float error = DeltaAngle(current, wanted);
            float move = Math.Min(Math.Abs(error), SpeedFor(error) * Math.Max(0f, deltaTime));
            return current + Math.Sign(error) * move;
        }

        /// <summary>The wanted yaw held within <see cref="TotalRange"/> of the pelvis's yaw.</summary>
        public static float ClampToPelvis(float pelvisYaw, float wantedYaw)
        {
            return ClampToPelvis(pelvisYaw, wantedYaw, TotalRange);
        }

        /// <summary>The wanted yaw held within <paramref name="range"/> degrees of the pelvis's yaw.</summary>
        public static float ClampToPelvis(float pelvisYaw, float wantedYaw, float range)
        {
            float off = DeltaAngle(pelvisYaw, wantedYaw);
            return pelvisYaw + Math.Max(-range, Math.Min(range, off));
        }

        /// <summary>The shares of a turn of a face wholly on the head bone (degrees, same sign as <paramref name="turn"/>): the head bone, the neck bone and the trunk as a whole.</summary>
        public static void Share(float turn, out float head, out float neck, out float trunk)
        {
            Share(turn, 1f, out head, out neck, out trunk);
        }

        /// <summary>
        /// The shares that turn a face following <paramref name="faceShareOfHead"/> of the head bone by <paramref name="faceTurn"/>
        /// (same fraction of every range): the head bone, the neck bone and the trunk as a whole. The head bone itself turns by
        /// trunk + head + neck, more than the face when the share is below 1.
        /// </summary>
        public static void Share(float faceTurn, float faceShareOfHead, out float head, out float neck, out float trunk)
        {
            float fraction = faceTurn / RangeFor(faceShareOfHead);
            float cervical = fraction * CervicalRange;
            head = cervical * HeadShareOfCervical;
            neck = cervical - head;
            trunk = fraction * TrunkRange;
        }

        /// <summary>Seconds the trunk takes to come within 5 % of its share of a turn (critically damped; a stated model).</summary>
        public const float TrunkSettleSeconds = 0.6f;

        /// <summary>The trunk spring's natural frequency (1/s): a critically damped step is within 5 % after omega t = 4.744.</summary>
        public const float TrunkOmega = 4.744f / TrunkSettleSeconds;

        /// <summary>The trunk's at-rest part of a face turn of <paramref name="faceTurn"/> (same fraction of every range, <see cref="Share"/>).</summary>
        public static float TrunkShare(float faceTurn, float faceShareOfHead) => TrunkShare(faceTurn, faceShareOfHead, Human);

        /// <summary><see cref="TrunkShare(float, float)"/> with one kind's ranges.</summary>
        public static float TrunkShare(float faceTurn, float faceShareOfHead, HeadTurnRanges ranges)
        {
            float range = ranges.RangeFor(faceShareOfHead);
            return range <= 0f ? 0f : faceTurn / range * ranges.Trunk;
        }

        /// <summary>
        /// One step of the trunk's part of the turn toward <paramref name="target"/> as a critically damped spring (exact solution of
        /// x'' + 2 w x' + w^2 x = 0 over the step, so it cannot overshoot or blow up at any frame time).
        /// </summary>
        public static void FollowTrunk(ref float trunk, ref float velocity, float target, float deltaTime)
        {
            double w = TrunkOmega;
            double t = Math.Max(0f, deltaTime);
            double x = trunk - target;
            double v = velocity;
            double e = Math.Exp(-w * t);
            double c = v + w * x;
            trunk = (float)(target + (x + c * t) * e);
            velocity = (float)((v - w * c * t) * e);
        }

        /// <summary>
        /// The bone turns for a face turn of <paramref name="faceTurn"/> with the trunk at <paramref name="trunk"/>: the neck takes
        /// what the trunk does not (the face shows <paramref name="faceShareOfHead"/> of a cervical turn), held within the cervical
        /// range; past it the trunk is pulled along (<paramref name="trunk"/> comes back changed). Head bone and neck bone share the
        /// cervical part as in <see cref="Share"/>.
        /// </summary>
        public static void Split(float faceTurn, float faceShareOfHead, ref float trunk, out float head, out float neck) =>
            Split(faceTurn, faceShareOfHead, ref trunk, out head, out neck, Human);

        /// <summary><see cref="Split(float, float, ref float, out float, out float)"/> with one kind's ranges.</summary>
        public static void Split(float faceTurn, float faceShareOfHead, ref float trunk, out float head, out float neck, HeadTurnRanges ranges)
        {
            float share = Math.Max(1e-3f, Clamp01(faceShareOfHead));
            float cervical = (faceTurn - trunk) / share;
            if (Math.Abs(cervical) > ranges.Cervical)
            {
                cervical = Math.Sign(cervical) * ranges.Cervical;
                trunk = faceTurn - cervical * share;
            }

            head = cervical * HeadShareOfCervical;
            neck = cervical - head;
        }

        /// <summary>Moves a weight toward 0 (an authored performance is on) or 1, at the fade times above.</summary>
        public static float FadeWeight(float weight, bool authored, float deltaTime)
        {
            return authored
                ? Math.Max(0f, weight - deltaTime / FadeOutSeconds)
                : Math.Min(1f, weight + deltaTime / FadeInSeconds);
        }
    }
}

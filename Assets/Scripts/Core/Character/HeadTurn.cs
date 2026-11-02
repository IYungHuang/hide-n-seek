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
    /// <b>Range and split.</b> A head turns on the trunk through the cervical spine (<see cref="CervicalRange"/> 80 degrees to each
    /// side: clinical norms for cervical axial rotation are 80-90 degrees, with the atlanto-axial joint C1-C2 about half of it;
    /// found no source in this session that states both figures together, the C1-C2 share in an upright CT study is 66 %, the
    /// classic CT figure about 50 %, so <see cref="HeadShareOfCervical"/> is 0.5, the neutral choice) and through the thoracic
    /// spine (<see cref="ThoracicRange"/> 35 degrees to each side: White and Panjabi's segment ranges, about 7 degrees in the upper,
    /// 5 in the middle and 2-3 in the lowest segments, add up to roughly that) and the lumbar spine (<see cref="LumbarRange"/> 5
    /// degrees, the same tables' 1-2 degrees per segment). Every part works the same fraction of its own range (the neck is not run
    /// to its stop while the trunk stands still). The head bone (C0-C2) takes <see cref="HeadShareOfCervical"/> of the cervical
    /// part, the neck bone the other half; the trunk part (<see cref="TrunkRange"/>) goes equally to the spine bones the rig has.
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
    public static class HeadTurn
    {
        public const float PeakSpeed = 200f;
        public const float RestSpeed = 13.22f;
        public const float ReferenceAmplitude = 90f;
        public const float CervicalRange = 80f;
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

        /// <summary>Moves a weight toward 0 (an authored performance is on) or 1, at the fade times above.</summary>
        public static float FadeWeight(float weight, bool authored, float deltaTime)
        {
            return authored
                ? Math.Max(0f, weight - deltaTime / FadeOutSeconds)
                : Math.Min(1f, weight + deltaTime / FadeInSeconds);
        }
    }
}

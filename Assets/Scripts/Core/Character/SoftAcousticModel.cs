namespace HideNSeek.Core
{
    /// <summary>Procedural foley sound category produced by soft-body physics motion and contact.</summary>
    public enum SoftAcousticKind
    {
        ClothFlutter,
        LeatherCreak,
        WhipCrack,
        MetalClank
    }

    /// <summary>Pure-data acoustic thresholds, gain, pitch, cooldown, and audible range for a material.</summary>
    public readonly struct SoftAcousticSpec
    {
        public readonly SoftAcousticKind Kind;
        public readonly float SpeedThreshold;
        public readonly float ImpactThreshold;
        public readonly float BaseVolume;
        public readonly float BasePitch;
        public readonly float CooldownSeconds;
        public readonly float AudibleRangeMeters;

        public SoftAcousticSpec(
            SoftAcousticKind kind,
            float speedThreshold,
            float impactThreshold,
            float baseVolume,
            float basePitch,
            float cooldownSeconds,
            float audibleRangeMeters)
        {
            Kind = kind;
            SpeedThreshold = speedThreshold;
            ImpactThreshold = impactThreshold;
            BaseVolume = baseVolume;
            BasePitch = basePitch;
            CooldownSeconds = cooldownSeconds;
            AudibleRangeMeters = audibleRangeMeters;
        }
    }

    /// <summary>Default acoustic profiles calibrated to each <see cref="SoftMaterialKind"/>.</summary>
    public static class SoftAcousticCatalog
    {
        public static SoftAcousticSpec For(SoftMaterialKind kind)
        {
            switch (kind)
            {
                case SoftMaterialKind.HeavyCanvas:
                    return new SoftAcousticSpec(
                        SoftAcousticKind.ClothFlutter,
                        speedThreshold: 3.6f,
                        impactThreshold: 99f,
                        baseVolume: 0.12f,
                        basePitch: 0.90f,
                        cooldownSeconds: 0.35f,
                        audibleRangeMeters: 4.5f);

                case SoftMaterialKind.ThinCloth:
                    return new SoftAcousticSpec(
                        SoftAcousticKind.ClothFlutter,
                        speedThreshold: 2.8f,
                        impactThreshold: 99f,
                        baseVolume: 0.09f,
                        basePitch: 1.15f,
                        cooldownSeconds: 0.30f,
                        audibleRangeMeters: 3.5f);

                case SoftMaterialKind.Leather:
                    return new SoftAcousticSpec(
                        SoftAcousticKind.LeatherCreak,
                        speedThreshold: 3.0f,
                        impactThreshold: 2.0f,
                        baseVolume: 0.15f,
                        basePitch: 0.92f,
                        cooldownSeconds: 0.38f,
                        audibleRangeMeters: 5.5f);

                case SoftMaterialKind.RubberWhip:
                    return new SoftAcousticSpec(
                        SoftAcousticKind.WhipCrack,
                        speedThreshold: 6.5f,
                        impactThreshold: 2.5f,
                        baseVolume: 0.72f,
                        basePitch: 1.00f,
                        cooldownSeconds: 0.25f,
                        audibleRangeMeters: 18.0f);

                case SoftMaterialKind.MetalChain:
                    return new SoftAcousticSpec(
                        SoftAcousticKind.MetalClank,
                        speedThreshold: 2.4f,
                        impactThreshold: 0.6f,
                        baseVolume: 0.62f,
                        basePitch: 1.00f,
                        cooldownSeconds: 0.20f,
                        audibleRangeMeters: 16.0f);

                default:
                    return For(SoftMaterialKind.HeavyCanvas);
            }
        }
    }

    /// <summary>Result of evaluating a soft-body acoustic frame.</summary>
    public readonly struct SoftAcousticTrigger
    {
        public readonly bool Triggered;
        public readonly SoftAcousticKind Kind;
        public readonly float Volume;
        public readonly float Pitch;
        public readonly bool IsImpact;

        public SoftAcousticTrigger(
            bool triggered,
            SoftAcousticKind kind,
            float volume,
            float pitch,
            bool isImpact)
        {
            Triggered = triggered;
            Kind = kind;
            Volume = volume;
            Pitch = pitch;
            IsImpact = isImpact;
        }
    }

    /// <summary>
    /// Stateful cooldown-gated detector converting tip speed and floor contact events into foley triggers.
    /// </summary>
    public sealed class SoftAcousticDetector
    {
        private float cooldownRemaining;
        private bool wasFloorContacting;

        public void Reset()
        {
            cooldownRemaining = 0f;
            wasFloorContacting = false;
        }

        public SoftAcousticTrigger Evaluate(
            in SoftAcousticSpec spec,
            float tipSpeed,
            bool floorContact,
            float dt)
        {
            if (cooldownRemaining > 0f)
            {
                cooldownRemaining = dt < cooldownRemaining ? cooldownRemaining - dt : 0f;
            }

            bool impactEdge = floorContact && !wasFloorContacting;
            wasFloorContacting = floorContact;

            bool impactHit = impactEdge && tipSpeed >= spec.ImpactThreshold;
            bool speedHit = tipSpeed >= spec.SpeedThreshold;

            if ((!impactHit && !speedHit) || cooldownRemaining > 0f)
            {
                return default;
            }

            float refThresh = impactHit ? spec.ImpactThreshold : spec.SpeedThreshold;
            float ratio = refThresh > 1e-4f ? tipSpeed / refThresh : 1f;
            float intensity = Clamp(0.65f + 0.35f * (ratio - 1f), 0.35f, 1.35f);

            float vol = Clamp(spec.BaseVolume * intensity, 0f, 1f);
            float pitch = Clamp(spec.BasePitch * (0.94f + 0.12f * Clamp(ratio - 1f, 0f, 1f)), 0.65f, 1.45f);

            cooldownRemaining = spec.CooldownSeconds > 0f ? spec.CooldownSeconds : 0.15f;
            return new SoftAcousticTrigger(true, spec.Kind, vol, pitch, impactHit);
        }

        private static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);
    }
}

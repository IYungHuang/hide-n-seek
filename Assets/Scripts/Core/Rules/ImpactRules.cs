namespace HideNSeek.Core
{
    public enum ImpactGrade { None, Graze, Hit, Knockdown }

    /// <summary>Momentum (prop mass x its own speed toward the body, kg*m/s) where each grade starts.</summary>
    public sealed class ImpactTuning
    {
        public float GrazeMomentum = 170f;
        public float HitMomentum = 690f;
        public float KnockdownMomentum = 1000f;
    }

    /// <summary>How hard a moving prop hurts a player. A still prop never does; only what it carries into the body counts.</summary>
    public static class ImpactRules
    {
        public static ImpactGrade Grade(float momentum, ImpactTuning tuning)
        {
            if (!(momentum >= tuning.GrazeMomentum))
            {
                return ImpactGrade.None;
            }

            if (momentum > tuning.KnockdownMomentum)
            {
                return ImpactGrade.Knockdown;
            }

            return momentum >= tuning.HitMomentum ? ImpactGrade.Hit : ImpactGrade.Graze;
        }

        public static DamageTier TierFor(ImpactGrade grade)
        {
            switch (grade)
            {
                case ImpactGrade.Hit: return DamageTier.Hit;
                case ImpactGrade.Knockdown: return DamageTier.Tackle;
                default: return DamageTier.Graze;
            }
        }
    }
}

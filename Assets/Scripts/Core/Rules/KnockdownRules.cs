namespace HideNSeek.Core
{
    public enum KnockdownOutcome
    {
        GetUp,
        TooTired,
        TooHurt
    }

    /// <summary>The 1/4 rule: after a knockdown the body gets up only with enough health and enough left in the tank.</summary>
    public static class KnockdownRules
    {
        /// <summary>HP before the knockdown damage and stamina at the moment of the grab. Both low reads as hurt.</summary>
        public static KnockdownOutcome Judge(int hpBefore, int maxHp, float staminaAtGrab, float maxStamina)
        {
            if (hpBefore <= maxHp / 4)
            {
                return KnockdownOutcome.TooHurt;
            }

            if (staminaAtGrab <= maxStamina / 4f)
            {
                return KnockdownOutcome.TooTired;
            }

            return KnockdownOutcome.GetUp;
        }

        public static string Describe(KnockdownOutcome outcome)
        {
            switch (outcome)
            {
                case KnockdownOutcome.TooTired:
                    return "被抓時太累，爬不起來";
                case KnockdownOutcome.TooHurt:
                    return "傷勢太重，爬不起來";
                default:
                    return "";
            }
        }
    }
}

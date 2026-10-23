namespace HideNSeek.Core
{
    /// <summary>Deterministic random source. Gameplay code must not use UnityEngine.Random.</summary>
    public interface IRandom
    {
        /// <summary>Returns an int in [0, maxExclusive).</summary>
        int NextInt(int maxExclusive);

        /// <summary>Returns an int in [minInclusive, maxExclusive).</summary>
        int NextInt(int minInclusive, int maxExclusive);

        /// <summary>Returns a float in [0, 1).</summary>
        float NextFloat();
    }
}

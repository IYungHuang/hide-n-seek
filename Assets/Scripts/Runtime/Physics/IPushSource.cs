namespace HideNSeek
{
    /// <summary>A body that leans on things with its legs: how hard it is pushing right now, in newtons.</summary>
    public interface IPushSource
    {
        float PushForce { get; }

        /// <summary>Newtons the arms hold with (what a hand can keep up against a load): <see cref="HideNSeek.Core.StrengthSpec.HoldForce"/>.</summary>
        float HoldForce { get; }
    }
}

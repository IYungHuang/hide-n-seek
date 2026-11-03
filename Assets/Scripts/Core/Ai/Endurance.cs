namespace HideNSeek.Core
{
    /// <summary>What a body is doing this tick, as far as its endurance is concerned.</summary>
    public enum Exertion
    {
        Rest,
        Walk,
        Chase,
        /// <summary>Holding someone in a grab.</summary>
        Hold,
    }

    /// <summary>
    /// How long a kind of oni can keep going (the user's call, 2026-11-03: not every oni has stamina; a drone, an alarm or a clinging
    /// kind would run out of something else or of nothing at all, so the rest of the game reads only this, never a stamina value).
    /// A kind that never tires is <see cref="Tireless"/>, not a missing value. How a spent body looks (breath, a faded cone, a
    /// dimmed motor) is the look's business; the rules read <see cref="Effort"/> only.
    /// </summary>
    public interface IEndurance
    {
        /// <summary>How much the body can give now, 0 to 1: drive force and top speed scale with it.</summary>
        float Effort { get; }

        /// <summary>It has run out and has not yet recovered enough to go all out again.</summary>
        bool IsSpent { get; }

        /// <summary>How much is left, 0 to 1 (for looks and readouts).</summary>
        float Ratio { get; }

        void Tick(float deltaTime, Exertion exertion);

        /// <summary>Full again (a new round).</summary>
        void Reset();
    }

    /// <summary>A kind that never tires (machines, alarms): always all out, never spent.</summary>
    public sealed class Tireless : IEndurance
    {
        public float Effort => 1f;
        public bool IsSpent => false;
        public float Ratio => 1f;

        public void Tick(float deltaTime, Exertion exertion)
        {
        }

        public void Reset()
        {
        }
    }
}

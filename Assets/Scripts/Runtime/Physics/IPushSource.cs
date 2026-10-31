namespace HideNSeek
{
    /// <summary>A body that leans on things with its legs: how hard it is pushing right now, in newtons.</summary>
    public interface IPushSource
    {
        float PushForce { get; }
    }
}

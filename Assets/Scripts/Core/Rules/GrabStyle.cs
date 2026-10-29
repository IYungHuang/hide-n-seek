namespace HideNSeek.Core
{
    /// <summary>How an oni holds: a heavy one pins, a light one drags, one in between starts loose and bears down.</summary>
    public enum GrabStyle
    {
        Pin,
        Drag,
        Mixed
    }

    /// <summary>Tentative numbers; expect tuning after playtests.</summary>
    public sealed class GrabStyleTuning
    {
        public float PinMass = 200f;
        public float DragMass = 90f;
    }

    /// <summary>The style comes only from the body's mass, never from which archetype it is (no switch on archetype).</summary>
    public static class GrabStyleRules
    {
        public static GrabStyle For(BodySpec body, GrabStyleTuning tuning)
        {
            if (body == null || tuning == null || float.IsNaN(body.Mass))
            {
                return GrabStyle.Mixed;
            }

            if (body.Mass >= tuning.PinMass)
            {
                return GrabStyle.Pin;
            }

            return body.Mass <= tuning.DragMass ? GrabStyle.Drag : GrabStyle.Mixed;
        }
    }
}

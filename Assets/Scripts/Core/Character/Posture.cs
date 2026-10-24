namespace HideNSeek.Core
{
    public enum Posture { Stand, Crouch, Slide }

    /// <summary>How tall a body is right now: it moves toward its posture's height over time and never above the free headroom.</summary>
    public sealed class PostureState
    {
        private readonly BodySpec body;

        public PostureState(BodySpec body)
        {
            this.body = body;
            Snap(Posture.Stand);
        }

        public Posture Target { get; private set; }
        public float Height { get; private set; }
        public bool IsLow => Height < body.Height - 0.01f;

        public void Set(Posture target) => Target = target;

        /// <summary>Takes the posture's height at once (reset, teleport).</summary>
        public void Snap(Posture posture)
        {
            Target = posture;
            Height = body.HeightOf(posture);
        }

        public void Tick(float deltaTime, float maxHeight)
        {
            float goal = body.HeightOf(Target);
            if (goal > maxHeight)
            {
                goal = maxHeight < Height ? Height : maxHeight;
            }

            bool dropping = Target == Posture.Slide && goal < Height;
            float span = dropping ? body.Height - body.SlideHeight : body.Height - body.CrouchHeight;
            float seconds = dropping ? body.SlideDropSeconds : body.PostureSeconds;
            float rate = seconds > 0f && span > 0f ? span / seconds : float.MaxValue;
            float step = rate * deltaTime;
            Height = Height < goal ? (Height + step > goal ? goal : Height + step) : (Height - step < goal ? goal : Height - step);
        }
    }
}

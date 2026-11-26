namespace HideNSeek.Core
{
    public enum StoryScreen { None, Preview, Intermission, Defeat }

    /// <summary>One line that names what was just handed over. It blocks nothing and fades by itself.</summary>
    public sealed class StoryFlash
    {
        public const float VisibleSeconds = 6f;
        public const float FadeSeconds = 1f;

        public string Text { get; private set; } = "";
        public StoryScreen Screen { get; private set; } = StoryScreen.None;

        bool started;
        double startedAt;

        public void Show(string text, StoryScreen screen)
        {
            Text = text ?? "";
            Screen = screen;
            started = false;
        }

        public void Clear()
        {
            Text = "";
            Screen = StoryScreen.None;
            started = false;
        }

        /// <summary>0 unless <paramref name="screen"/> is the one the line was meant for. The first query for it starts the clock.</summary>
        public float Alpha(StoryScreen screen, double now)
        {
            if (Screen == StoryScreen.None || screen != Screen || string.IsNullOrEmpty(Text))
            {
                return 0f;
            }

            if (!started)
            {
                started = true;
                startedAt = now;
            }

            double age = now - startedAt;
            if (age <= VisibleSeconds)
            {
                return 1f;
            }

            double fade = 1.0 - (age - VisibleSeconds) / FadeSeconds;
            return fade <= 0.0 ? 0f : (float)fade;
        }
    }
}

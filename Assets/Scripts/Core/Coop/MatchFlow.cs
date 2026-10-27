namespace HideNSeek.Core
{
    public enum MatchPhase { ModeSelect, MapPreview, Playing, Over }

    /// <summary>Mode select, then a map preview everyone has to ready up in, then play, then the result.</summary>
    public sealed class MatchFlow
    {
        private bool[] ready = new bool[0];

        public MatchPhase Phase { get; private set; } = MatchPhase.ModeSelect;

        public int PlayerCount { get; private set; }

        public bool AllReady
        {
            get
            {
                if (ready.Length == 0)
                {
                    return false;
                }

                foreach (bool isReady in ready)
                {
                    if (!isReady)
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        public void SelectPlayers(int count)
        {
            if (Phase != MatchPhase.ModeSelect || count < 1 || count > 2)
            {
                return;
            }

            PlayerCount = count;
            ready = new bool[count];
            Phase = MatchPhase.MapPreview;
        }

        public bool ReadyOf(int playerId) => playerId >= 0 && playerId < ready.Length && ready[playerId];

        public void SetReady(int playerId, bool isReady)
        {
            if (Phase != MatchPhase.MapPreview || playerId < 0 || playerId >= ready.Length)
            {
                return;
            }

            ready[playerId] = isReady;
        }

        public void Tick()
        {
            if (Phase == MatchPhase.MapPreview && AllReady)
            {
                Phase = MatchPhase.Playing;
            }
        }

        public void End()
        {
            if (Phase == MatchPhase.Playing)
            {
                Phase = MatchPhase.Over;
            }
        }

        /// <summary>Back to the mode select from the map preview or the result; ignored while playing.</summary>
        public void Back()
        {
            if (Phase != MatchPhase.MapPreview && Phase != MatchPhase.Over)
            {
                return;
            }

            ready = new bool[0];
            PlayerCount = 0;
            Phase = MatchPhase.ModeSelect;
        }

        public void Restart()
        {
            if (Phase != MatchPhase.Over)
            {
                return;
            }

            ready = new bool[PlayerCount];
            Phase = MatchPhase.MapPreview;
        }

        /// <summary>Resets match flow back to map preview (e.g. when advancing to a new floor or restarting a run).</summary>
        public void ResetToPreview(int count = -1)
        {
            if (count > 0)
            {
                PlayerCount = count;
            }
            if (PlayerCount <= 0)
            {
                PlayerCount = 1;
            }
            ready = new bool[PlayerCount];
            Phase = MatchPhase.MapPreview;
        }
    }
}

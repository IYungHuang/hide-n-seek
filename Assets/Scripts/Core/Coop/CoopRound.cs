using System;

namespace HideNSeek.Core
{
    public enum PlayerStatus { Alive, Out, Escaped }

    public enum CoopOutcome { InProgress, Perfect, Success, Failed }

    /// <summary>Who is still in the maze, and how a round of one or two players ended.</summary>
    public sealed class CoopRound
    {
        private readonly PlayerStatus[] statuses;

        public CoopRound(int playerCount)
        {
            if (playerCount < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(playerCount));
            }

            statuses = new PlayerStatus[playerCount];
        }

        public int PlayerCount => statuses.Length;

        public int AliveCount
        {
            get
            {
                int alive = 0;
                foreach (PlayerStatus status in statuses)
                {
                    if (status == PlayerStatus.Alive)
                    {
                        alive++;
                    }
                }

                return alive;
            }
        }

        public bool IsOver => AliveCount == 0;

        public CoopOutcome Outcome
        {
            get
            {
                if (!IsOver)
                {
                    return CoopOutcome.InProgress;
                }

                int escaped = 0;
                foreach (PlayerStatus status in statuses)
                {
                    if (status == PlayerStatus.Escaped)
                    {
                        escaped++;
                    }
                }

                if (escaped == 0)
                {
                    return CoopOutcome.Failed;
                }

                // Alone, getting out is simply a success; "perfect" means the whole team made it.
                return escaped == statuses.Length && statuses.Length > 1 ? CoopOutcome.Perfect : CoopOutcome.Success;
            }
        }

        public PlayerStatus StatusOf(int playerId)
        {
            Check(playerId);
            return statuses[playerId];
        }

        public void MarkOut(int playerId) => Mark(playerId, PlayerStatus.Out);

        public void MarkEscaped(int playerId) => Mark(playerId, PlayerStatus.Escaped);

        private void Mark(int playerId, PlayerStatus status)
        {
            Check(playerId);
            if (statuses[playerId] == PlayerStatus.Alive)
            {
                statuses[playerId] = status;
            }
        }

        private void Check(int playerId)
        {
            if (playerId < 0 || playerId >= statuses.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(playerId));
            }
        }
    }
}

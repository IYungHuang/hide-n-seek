using System;

namespace HideNSeek.Core
{
    public enum DebriefGrade { S, A, B }

    /// <summary>What happened on one floor, shown in the intermission's debrief. Cleared when a floor starts.</summary>
    public sealed class FloorStats
    {
        /// <summary>Seconds of actual play (pause, menu and preview do not count).</summary>
        public float Seconds { get; private set; }

        /// <summary>Times an oni broke into a chase.</summary>
        public int Chases { get; private set; }

        /// <summary>Spike hits taken by any player.</summary>
        public int SpikeHits { get; private set; }

        /// <summary>Items and key items picked up.</summary>
        public int ItemsCollected { get; private set; }

        public void Tick(float deltaTime)
        {
            if (deltaTime > 0f)
            {
                Seconds += deltaTime;
            }
        }

        public void AddChase() => Chases++;

        public void AddSpikeHit() => SpikeHits++;

        public void AddItem() => ItemsCollected++;

        public void Reset()
        {
            Seconds = 0f;
            Chases = 0;
            SpikeHits = 0;
            ItemsCollected = 0;
        }
    }

    public sealed class DebriefTuning
    {
        /// <summary>Clearing under this many seconds costs nothing.</summary>
        public float ParSeconds = 120f;

        /// <summary>Points lost per full 10 seconds over par.</summary>
        public float PointsPerTenSecondsOver = 4f;

        public float PointsPerChase = 10f;
        public float PointsPerSpikeHit = 15f;
        public float PointsPerItem = 3f;
        public float MaxItemPoints = 12f;

        public float GradeS = 85f;
        public float GradeA = 60f;
    }

    /// <summary>Scores a cleared floor: start at 100, lose points for time over par, chases and spike hits; items add a little.</summary>
    public static class Debrief
    {
        public static float Score(FloorStats stats, DebriefTuning tuning)
        {
            if (stats == null)
            {
                return 0f;
            }

            tuning = tuning ?? new DebriefTuning();
            float over = Math.Max(0f, stats.Seconds - tuning.ParSeconds);
            float score = 100f;
            score -= (float)Math.Floor(over / 10f) * tuning.PointsPerTenSecondsOver;
            score -= stats.Chases * tuning.PointsPerChase;
            score -= stats.SpikeHits * tuning.PointsPerSpikeHit;
            score += Math.Min(tuning.MaxItemPoints, stats.ItemsCollected * tuning.PointsPerItem);
            return Math.Max(0f, Math.Min(100f, score));
        }

        public static DebriefGrade Grade(FloorStats stats, DebriefTuning tuning = null)
        {
            tuning = tuning ?? new DebriefTuning();
            float score = Score(stats, tuning);
            if (score >= tuning.GradeS)
            {
                return DebriefGrade.S;
            }

            return score >= tuning.GradeA ? DebriefGrade.A : DebriefGrade.B;
        }
    }
}

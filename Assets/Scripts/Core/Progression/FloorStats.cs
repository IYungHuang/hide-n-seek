using System;
using System.Collections.Generic;

namespace HideNSeek.Core
{
    public enum DebriefGrade { S, A, B }

    /// <summary>How a floor ended, for the playtest CSV.</summary>
    public enum FloorOutcome { None, Cleared, Died, Abandoned, Fell }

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

        /// <summary>Distinct rooms any player entered, the spawn room included.</summary>
        public int RoomsEntered => visitedRooms.Count;

        public int ItemsUsed { get; private set; }

        /// <summary>Oni touches that only grazed.</summary>
        public int Grazes { get; private set; }

        public int Grabs { get; private set; }

        public int Knockdowns { get; private set; }

        /// <summary>Struggle escapes, item escapes included.</summary>
        public int Escapes { get; private set; }

        public int ItemEscapes { get; private set; }

        public int Flings { get; private set; }

        public int Shoves { get; private set; }

        /// <summary>Players that fell into the gap between rooms.</summary>
        public int Falls { get; private set; }

        public FloorOutcome Outcome { get; private set; }

        /// <summary>Play seconds of the first tremor warning and of the first move of the rooms; NaN while none has happened (story clipping time).</summary>
        public float FirstWarningAt { get; private set; } = float.NaN;

        public float FirstMoveAt { get; private set; } = float.NaN;

        public float FirstBreachAt { get; private set; } = float.NaN;

        public void NoteWarning()
        {
            if (float.IsNaN(FirstWarningAt))
            {
                FirstWarningAt = Seconds;
            }
        }

        public void NoteMove()
        {
            if (float.IsNaN(FirstMoveAt))
            {
                FirstMoveAt = Seconds;
            }
        }

        public void NoteBreach()
        {
            if (float.IsNaN(FirstBreachAt))
            {
                FirstBreachAt = Seconds;
            }
        }

        readonly HashSet<int> visitedRooms = new HashSet<int>();

        /// <summary>Seconds a player spent watching the onis through the observe camera. Not part of <see cref="Seconds"/>; a floor with any is not a normal playtest floor.</summary>
        public float ObservedSeconds { get; private set; }

        public void TickObserved(float deltaTime)
        {
            if (deltaTime > 0f)
            {
                ObservedSeconds += deltaTime;
            }
        }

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

        public void EnterRoom(int roomKey) => visitedRooms.Add(roomKey);

        public void AddItemUsed() => ItemsUsed++;

        public void AddGraze() => Grazes++;

        public void AddGrab() => Grabs++;

        /// <summary>Grabs and escapes per hold style (index = (int)GrabStyle: Pin, Drag, Mixed), so tuning can tell onis apart.</summary>
        private readonly int[] grabsByStyle = new int[3];
        private readonly int[] escapesByStyle = new int[3];

        public int GrabsBy(GrabStyle style) => grabsByStyle[(int)style];
        public int EscapesBy(GrabStyle style) => escapesByStyle[(int)style];

        public void AddGrab(GrabStyle style)
        {
            AddGrab();
            grabsByStyle[(int)style]++;
        }

        public void AddEscape(bool byItem, GrabStyle style)
        {
            AddEscape(byItem);
            escapesByStyle[(int)style]++;
        }

        public void AddKnockdown() => Knockdowns++;

        public void AddEscape(bool byItem)
        {
            Escapes++;
            if (byItem)
            {
                ItemEscapes++;
            }
        }

        public void AddFling() => Flings++;

        public void AddShove() => Shoves++;

        public void AddFall() => Falls++;

        /// <summary>The first outcome wins; later ones are ignored.</summary>
        public void SetOutcome(FloorOutcome outcome)
        {
            if (Outcome == FloorOutcome.None)
            {
                Outcome = outcome;
            }
        }

        public void Reset()
        {
            visitedRooms.Clear();
            ItemsUsed = 0;
            Grazes = 0;
            Grabs = 0;
            System.Array.Clear(grabsByStyle, 0, grabsByStyle.Length);
            System.Array.Clear(escapesByStyle, 0, escapesByStyle.Length);
            Knockdowns = 0;
            Escapes = 0;
            ItemEscapes = 0;
            Flings = 0;
            Shoves = 0;
            Falls = 0;
            Outcome = FloorOutcome.None;
            FirstWarningAt = float.NaN;
            FirstMoveAt = float.NaN;
            FirstBreachAt = float.NaN;
            Seconds = 0f;
            ObservedSeconds = 0f;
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

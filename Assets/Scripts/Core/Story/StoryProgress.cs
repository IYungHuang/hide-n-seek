using System;
using System.Collections.Generic;

namespace HideNSeek.Core
{
    /// <summary>When a document was first opened and how many times (real time; for reading the playtest afterwards).</summary>
    [Serializable]
    public sealed class StoryRead
    {
        public string Id;
        public string FirstOpened = "";
        public int Count;
    }

    /// <summary>
    /// What the story has handed the player so far. Plain serialisable data: Runtime's <c>StoryStore</c> writes it as JSON.
    /// Only narrative progress; nothing here changes play (D-015, D-016).
    /// </summary>
    [Serializable]
    public sealed class StoryProgress
    {
        public static readonly int[] BaseHistoricalSensors = { 3, 6, 8, 11, 12, 14, 15, 16 };

        public int Version = 2;
        public List<string> Boxes = new List<string>();
        public List<string> Envelopes = new List<string>();

        /// <summary>Document ids received, in order.</summary>
        public List<string> Fragments = new List<string>();

        /// <summary>How many of fixed2, fixed3 were issued (0..2).</summary>
        public int FixedIssued;

        public bool Comment1Issued;

        /// <summary>The day box 1 arrived, as <see cref="StoryRules.FormatDate"/>.</summary>
        public string Box1Date = "";

        /// <summary>The newspaper's time, written when the envelope opens.</summary>
        public string ClippingTime = "";

        public string Box2Date = "";
        public string Box2RecentYear = "";
        public string Box2StillSource = "";
        public string Box2StillTime = "";
        public string Box3Date = "";
        public string Box3TapeDate = "";
        public string Box3PeakTime = "";
        public string Box3LatePeakTime = "";
        public string Box4Date = "";
        public string Box4TapeDate = "";
        public string ClearDate = "";
        public string Box1AfterDate = "";

        public bool GameCleared;
        public bool IntroVideoPlayed;
        public bool Sensor17Used;
        public int CurrentSensorNumber;
        public int NextSensorNumber = 17;
        public int TotalFalls;
        public List<int> FallenSensors = new List<int>();
        public int FirstFallSensor;
        public int HighestFloorReached;
        public List<string> SpecialEvents = new List<string>();
        public List<string> RecentPoolIds = new List<string>();
        public int LeapMissStreak;

        public List<StoryRead> Reads = new List<StoryRead>();

        public int FinalOniFaceCount => BaseHistoricalSensors.Length + TotalFalls + 1;

        public int MaxUnlockedDepth => !Boxes.Contains("box1")
            ? 0
            : (HighestFloorReached >= 10 ? 4 : HighestFloorReached >= 7 ? 3 : HighestFloorReached >= 4 ? 2 : 1);

        /// <summary>JsonUtility may leave lists or strings null: put empties back and migrate v1 data.</summary>
        public void Normalize()
        {
            if (Boxes == null) Boxes = new List<string>();
            if (Envelopes == null) Envelopes = new List<string>();
            if (Fragments == null) Fragments = new List<string>();
            if (FallenSensors == null) FallenSensors = new List<int>();
            if (SpecialEvents == null) SpecialEvents = new List<string>();
            if (RecentPoolIds == null) RecentPoolIds = new List<string>();
            if (Reads == null) Reads = new List<StoryRead>();
            if (Box1Date == null) Box1Date = "";
            if (ClippingTime == null) ClippingTime = "";
            if (Box2Date == null) Box2Date = "";
            if (Box2RecentYear == null) Box2RecentYear = "";
            if (Box2StillSource == null) Box2StillSource = "";
            if (Box2StillTime == null) Box2StillTime = "";
            if (Box3Date == null) Box3Date = "";
            if (Box3TapeDate == null) Box3TapeDate = "";
            if (Box3PeakTime == null) Box3PeakTime = "";
            if (Box3LatePeakTime == null) Box3LatePeakTime = "";
            if (Box4Date == null) Box4Date = "";
            if (Box4TapeDate == null) Box4TapeDate = "";
            if (ClearDate == null) ClearDate = "";
            if (Box1AfterDate == null) Box1AfterDate = "";

            for (int i = Reads.Count - 1; i >= 0; i--)
            {
                if (Reads[i] == null || string.IsNullOrEmpty(Reads[i].Id))
                {
                    Reads.RemoveAt(i);
                }
                else if (Reads[i].FirstOpened == null)
                {
                    Reads[i].FirstOpened = "";
                }
            }

            if (Boxes.Contains("box1") && !Sensor17Used)
            {
                Sensor17Used = true;
            }

            if (Boxes.Contains("box1") && CurrentSensorNumber <= 0)
            {
                CurrentSensorNumber = 17;
            }

            if (NextSensorNumber <= 0 || (Sensor17Used && NextSensorNumber <= 17))
            {
                NextSensorNumber = Sensor17Used ? 18 : 17;
            }

            if (Boxes.Contains("box1") && HighestFloorReached <= 0)
            {
                if (Envelopes.Contains("env4") || Boxes.Contains("box4")) HighestFloorReached = 10;
                else if (Envelopes.Contains("env3") || Boxes.Contains("box3")) HighestFloorReached = 7;
                else if (Envelopes.Contains("env2") || Boxes.Contains("box2")) HighestFloorReached = 4;
                else HighestFloorReached = Envelopes.Contains("env1") ? 3 : 1;
            }

            if (TotalFalls < FallenSensors.Count)
            {
                TotalFalls = FallenSensors.Count;
            }

            if (Version < 2)
            {
                Version = 2;
            }
        }

        public bool Has(string docId) => Fragments.Contains(docId);

        /// <summary>Null if the document was never opened.</summary>
        public StoryRead ReadOf(string docId)
        {
            for (int i = 0; i < Reads.Count; i++)
            {
                if (Reads[i].Id == docId)
                {
                    return Reads[i];
                }
            }

            return null;
        }

        public StoryRead MarkOpened(string docId, string nowStamp)
        {
            StoryRead read = ReadOf(docId);
            if (read == null)
            {
                read = new StoryRead { Id = docId };
                Reads.Add(read);
            }

            read.Count++;
            if (string.IsNullOrEmpty(read.FirstOpened))
            {
                read.FirstOpened = nowStamp ?? "";
            }

            return read;
        }
    }
}

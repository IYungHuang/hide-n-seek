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
        public int Version = 1;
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

        public List<StoryRead> Reads = new List<StoryRead>();

        /// <summary>JsonUtility may leave lists or strings null: put empties back.</summary>
        public void Normalize()
        {
            if (Boxes == null) Boxes = new List<string>();
            if (Envelopes == null) Envelopes = new List<string>();
            if (Fragments == null) Fragments = new List<string>();
            if (Reads == null) Reads = new List<StoryRead>();
            if (Box1Date == null) Box1Date = "";
            if (ClippingTime == null) ClippingTime = "";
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

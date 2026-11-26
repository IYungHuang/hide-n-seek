using System;
using System.Collections.Generic;

namespace HideNSeek.Core
{
    public enum StoryFloorEnd { Cleared, Died }

    public enum StoryDeliveryKind { None, Box, Fixed, Envelope, Comment }

    /// <summary>What one event handed over. <see cref="Title"/> is the line that flashes.</summary>
    public sealed class StoryDelivery
    {
        public static readonly StoryDelivery None = new StoryDelivery(StoryDeliveryKind.None, new List<string>(), "");

        public StoryDeliveryKind Kind { get; }
        public List<string> DocIds { get; }
        public string Title { get; }

        public StoryDelivery(StoryDeliveryKind kind, List<string> docIds, string title)
        {
            Kind = kind;
            DocIds = docIds;
            Title = title;
        }
    }

    /// <summary>Who gets what and when (spec 2026-11-25). Events in, deliveries out; no IO.</summary>
    public static class StoryRules
    {
        public static string FormatDate(DateTime d) => d.Year + "." + d.Month + "." + d.Day;

        static void Give(StoryProgress p, string id)
        {
            if (!p.Fragments.Contains(id))
            {
                p.Fragments.Add(id);
            }
        }

        static string NewRecord(string entryId)
        {
            StoryEntry e = StoryCatalog.Entry(entryId);
            return "新紀錄 · " + (e != null ? e.Title : entryId);
        }

        public static StoryDelivery OnSinglePlayerStart(StoryProgress p, DateTime today)
        {
            p.Normalize();
            if (p.Boxes.Contains("box1"))
            {
                return StoryDelivery.None;
            }

            p.Boxes.Add("box1");
            Give(p, "box1");
            Give(p, "fixed1");
            p.Box1Date = FormatDate(today);
            return new StoryDelivery(StoryDeliveryKind.Box, new List<string> { "box1", "fixed1" }, "包裹已收到");
        }

        public static StoryDelivery OnFloorEnded(StoryProgress p, int floor, StoryFloorEnd end, float clippingSeconds)
        {
            p.Normalize();
            if (!p.Boxes.Contains("box1"))
            {
                return StoryDelivery.None;
            }

            if (end == StoryFloorEnd.Cleared && floor == 3 && !p.Envelopes.Contains("env1"))
            {
                p.Envelopes.Add("env1");
                List<string> ids = new List<string> { "env1.label", "env1.reportA", "env1.reportB", "env1.clipping" };
                for (int i = 0; i < ids.Count; i++)
                {
                    Give(p, ids[i]);
                }

                p.ClippingTime = ReelClock.ClippingTime(clippingSeconds);
                return new StoryDelivery(StoryDeliveryKind.Envelope, ids, "第 1 盒 · 紙袋已拆");
            }

            if (p.FixedIssued < 2)
            {
                string id = p.FixedIssued == 0 ? "fixed2" : "fixed3";
                p.FixedIssued++;
                Give(p, id);
                return new StoryDelivery(StoryDeliveryKind.Fixed, new List<string> { id }, NewRecord(id));
            }

            if (p.Envelopes.Contains("env1") && !p.Comment1Issued)
            {
                p.Comment1Issued = true;
                Give(p, "comment1");
                return new StoryDelivery(StoryDeliveryKind.Comment, new List<string> { "comment1" }, NewRecord("comment1"));
            }

            return StoryDelivery.None;
        }
    }
}

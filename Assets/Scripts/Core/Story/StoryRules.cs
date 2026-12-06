using System;
using System.Collections.Generic;

namespace HideNSeek.Core
{
    public enum StoryFloorEnd { Cleared, Died }

    public enum StoryDeliveryKind { None, Box, Fixed, Envelope, Comment, Subsidence, SpecialEvent, Pool, DuplicateNote }

    public struct StoryFloorContext
    {
        public float ClippingSeconds;
        public float ClearSeconds;
        public float PeakSeconds;
        public DateTime Today;
        public StoryEndCause Cause;
        public bool EncounteredStandardOni;
        public bool WasDragged;
        public bool WallBreached;
    }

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
        const int PoolCooldownLength = 4;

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

        public static StoryEndCause ClassifyDeathCause(string defeatCause)
        {
            if (string.IsNullOrEmpty(defeatCause))
            {
                return StoryEndCause.Caught;
            }

            if (defeatCause.IndexOf("刺", StringComparison.Ordinal) >= 0
                || defeatCause.IndexOf("Spike", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return StoryEndCause.Spike;
            }

            if (defeatCause.IndexOf("深淵", StringComparison.Ordinal) >= 0
                || defeatCause.IndexOf("墜", StringComparison.Ordinal) >= 0)
            {
                return StoryEndCause.Fall;
            }

            return StoryEndCause.Caught;
        }

        public static StoryDelivery OnSinglePlayerStart(StoryProgress p, DateTime today)
        {
            p.Normalize();
            if (!p.Boxes.Contains("box1"))
            {
                p.Boxes.Add("box1");
                Give(p, "box1");
                Give(p, "fixed1");
                p.Box1Date = FormatDate(today);
                p.Sensor17Used = true;
                p.CurrentSensorNumber = 17;
                p.NextSensorNumber = 18;
                if (p.HighestFloorReached < 1)
                {
                    p.HighestFloorReached = 1;
                }

                return new StoryDelivery(StoryDeliveryKind.Box, new List<string> { "box1", "fixed1" }, "包裹已收到");
            }

            p.CurrentSensorNumber = p.NextSensorNumber++;
            if (p.GameCleared && !p.Boxes.Contains("box1.after"))
            {
                p.Boxes.Add("box1.after");
                Give(p, "box1.after");
                p.Box1AfterDate = FormatDate(today);
                return new StoryDelivery(StoryDeliveryKind.Box, new List<string> { "box1.after" }, "包裹再次收到");
            }

            return StoryDelivery.None;
        }

        public static StoryDelivery OnFloorEntered(StoryProgress p, int floor, DateTime today)
        {
            p.Normalize();
            if (!p.Boxes.Contains("box1"))
            {
                return StoryDelivery.None;
            }

            if (floor > p.HighestFloorReached)
            {
                p.HighestFloorReached = floor;
            }

            if (floor == 4 && !p.Boxes.Contains("box2"))
            {
                p.Boxes.Add("box2");
                Give(p, "box2");
                Give(p, "box2.note");
                p.Box2Date = FormatDate(today);
                int recentYear = today.Year > 1 ? today.Year - 1 : 1;
                p.Box2RecentYear = recentYear.ToString();
                return new StoryDelivery(StoryDeliveryKind.Box, new List<string> { "box2", "box2.note" }, "第 2 盒 · 包裹已收到");
            }

            if (floor == 7 && !p.Boxes.Contains("box3"))
            {
                p.Boxes.Add("box3");
                Give(p, "box3");
                p.Box3Date = FormatDate(today);
                p.Box3TapeDate = ReelClock.OuterDubDate(8, today);
                return new StoryDelivery(StoryDeliveryKind.Box, new List<string> { "box3" }, "第 3 盒 · 包裹已收到");
            }

            if (floor == 10 && !p.Boxes.Contains("box4"))
            {
                p.Boxes.Add("box4");
                Give(p, "box4");
                p.Box4Date = FormatDate(today);
                p.Box4TapeDate = ReelClock.OuterDubDate(10, today);
                return new StoryDelivery(StoryDeliveryKind.Box, new List<string> { "box4" }, "第 4 盒 · 包裹已收到");
            }

            return StoryDelivery.None;
        }

        public static StoryDelivery OnPlayerFell(StoryProgress p, int floor)
        {
            p.Normalize();
            if (!p.Boxes.Contains("box1"))
            {
                return StoryDelivery.None;
            }

            if (floor > p.HighestFloorReached)
            {
                p.HighestFloorReached = floor;
            }

            int fallen = p.CurrentSensorNumber > 0 ? p.CurrentSensorNumber : 17;
            p.TotalFalls++;
            p.FallenSensors.Add(fallen);
            p.CurrentSensorNumber = p.NextSensorNumber++;

            if (!p.SpecialEvents.Contains("first_fall"))
            {
                p.SpecialEvents.Add("first_fall");
                p.FirstFallSensor = fallen;
                Give(p, "fall.first");
                return new StoryDelivery(StoryDeliveryKind.Subsidence, new List<string> { "fall.first" }, NewRecord("fall.first"));
            }

            if (p.MaxUnlockedDepth >= 2 && !p.Has("fall.d2"))
            {
                Give(p, "fall.d2");
                return new StoryDelivery(StoryDeliveryKind.Subsidence, new List<string> { "fall.d2" }, NewRecord("fall.d2"));
            }

            if (p.MaxUnlockedDepth >= 3 && !p.Has("fall.d3"))
            {
                Give(p, "fall.d3");
                return new StoryDelivery(StoryDeliveryKind.Subsidence, new List<string> { "fall.d3" }, NewRecord("fall.d3"));
            }

            return StoryDelivery.None;
        }

        public static StoryDelivery OnFloorEnded(StoryProgress p, int floor, StoryFloorEnd end, float clippingSeconds)
        {
            return OnFloorEnded(p, floor, end, new StoryFloorContext
            {
                ClippingSeconds = clippingSeconds,
                ClearSeconds = clippingSeconds,
                PeakSeconds = clippingSeconds,
                Today = DateTime.UtcNow,
                Cause = end == StoryFloorEnd.Cleared ? StoryEndCause.Cleared : StoryEndCause.Caught,
            }, null);
        }

        public static StoryDelivery OnFloorEnded(StoryProgress p, int floor, StoryFloorEnd end, StoryFloorContext ctx, IRandom rng = null)
        {
            p.Normalize();
            if (!p.Boxes.Contains("box1"))
            {
                return StoryDelivery.None;
            }

            if (floor > p.HighestFloorReached)
            {
                p.HighestFloorReached = floor;
            }

            DateTime today = ctx.Today.Year > 1 ? ctx.Today : DateTime.UtcNow;

            if (end == StoryFloorEnd.Cleared)
            {
                if (floor == 3 && !p.Envelopes.Contains("env1"))
                {
                    p.Envelopes.Add("env1");
                    List<string> ids = new List<string> { "env1.label", "env1.reportA", "env1.reportB", "env1.clipping" };
                    for (int i = 0; i < ids.Count; i++)
                    {
                        Give(p, ids[i]);
                    }

                    p.ClippingTime = ReelClock.ClippingTime(ctx.ClippingSeconds);
                    return new StoryDelivery(StoryDeliveryKind.Envelope, ids, "第 1 盒 · 紙袋已拆");
                }

                if (floor == 6 && !p.Envelopes.Contains("env2"))
                {
                    p.Envelopes.Add("env2");
                    if (string.IsNullOrEmpty(p.Box2RecentYear))
                    {
                        int recentYear = today.Year > 1 ? today.Year - 1 : 1;
                        p.Box2RecentYear = recentYear.ToString();
                    }

                    float stillSec = ctx.ClearSeconds > 0f ? ctx.ClearSeconds : ctx.ClippingSeconds;
                    p.Box2StillTime = ReelClock.InnerReelDate(6, today) + " " + ReelClock.ModernTime(6, stillSec);
                    p.Box2StillSource = ctx.EncounteredStandardOni
                        ? "[靜止畫面 · 第 6 卷 · 疊加體迫近]\n畫面失焦。裝甲左側僅辨識末三碼：419\n右側刻有第二組編號（查無司法登錄）"
                        : "[轉監紀錄附照 · 編號 P-419]\n未見第 6 卷對應體近距畫面，暫以移送建檔照片比對\n裝甲左側編碼建檔尾碼：419";

                    List<string> ids = new List<string> { "env2.transfer", "env2.seismo", "env2.roster", "env2.still", "env2.note" };
                    for (int i = 0; i < ids.Count; i++)
                    {
                        Give(p, ids[i]);
                    }

                    return new StoryDelivery(StoryDeliveryKind.Envelope, ids, "第 2 盒 · 紙袋已拆");
                }

                if (floor == 9 && !p.Envelopes.Contains("env3"))
                {
                    p.Envelopes.Add("env3");
                    if (string.IsNullOrEmpty(p.Box3Date))
                    {
                        p.Box3Date = FormatDate(today);
                    }

                    if (string.IsNullOrEmpty(p.Box3TapeDate))
                    {
                        p.Box3TapeDate = ReelClock.OuterDubDate(8, today);
                    }

                    float peakSec = !float.IsNaN(ctx.PeakSeconds) && ctx.PeakSeconds >= 0f ? ctx.PeakSeconds : ctx.ClearSeconds;
                    float clearSec = ctx.ClearSeconds > 0f ? ctx.ClearSeconds : peakSec;
                    p.Box3PeakTime = ReelClock.FormalTime(9, peakSec);
                    p.Box3LatePeakTime = ReelClock.FormalTime(9, clearSec + 180f);

                    List<string> ids = new List<string> { "env3.resonance", "env3.holmDeath", "env3.holmDuty", "env3.photo", "env3.tape" };
                    for (int i = 0; i < ids.Count; i++)
                    {
                        Give(p, ids[i]);
                    }

                    return new StoryDelivery(StoryDeliveryKind.Envelope, ids, "第 3 盒 · 紙袋已拆");
                }

                if (floor == 12 && !p.Envelopes.Contains("env4"))
                {
                    p.Envelopes.Add("env4");
                    p.GameCleared = true;
                    p.ClearDate = FormatDate(today);

                    List<string> ids = new List<string> { "env4.drilling", "env4.reel13", "env4.still", "env4.stack", "ending.comment" };
                    for (int i = 0; i < ids.Count; i++)
                    {
                        Give(p, ids[i]);
                    }

                    return new StoryDelivery(StoryDeliveryKind.Envelope, ids, "第 4 盒 · 紙袋已拆");
                }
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

            if (ctx.WasDragged && !p.SpecialEvents.Contains("first_drag"))
            {
                p.SpecialEvents.Add("first_drag");
                Give(p, "event.drag");
                return new StoryDelivery(StoryDeliveryKind.SpecialEvent, new List<string> { "event.drag" }, NewRecord("event.drag"));
            }

            if (ctx.WallBreached && !p.SpecialEvents.Contains("first_breach"))
            {
                p.SpecialEvents.Add("first_breach");
                Give(p, "event.breach");
                return new StoryDelivery(StoryDeliveryKind.SpecialEvent, new List<string> { "event.breach" }, NewRecord("event.breach"));
            }

            if (ctx.Cause == StoryEndCause.CoopOneEscaped && !p.SpecialEvents.Contains("coop_wave"))
            {
                p.SpecialEvents.Add("coop_wave");
                Give(p, "pool.coop.wave");
                return new StoryDelivery(StoryDeliveryKind.SpecialEvent, new List<string> { "pool.coop.wave" }, NewRecord("pool.coop.wave"));
            }

            if (rng != null)
            {
                return DrawFromPool(p, end, ctx.Cause, rng);
            }

            return StoryDelivery.None;
        }

        static void TrackRecent(StoryProgress p, string docId)
        {
            p.RecentPoolIds.Remove(docId);
            p.RecentPoolIds.Add(docId);
            while (p.RecentPoolIds.Count > PoolCooldownLength)
            {
                p.RecentPoolIds.RemoveAt(0);
            }
        }

        static StoryDelivery DrawFromPool(StoryProgress p, StoryFloorEnd end, StoryEndCause rawCause, IRandom rng)
        {
            List<StoryPoolItem> unownedLeap = new List<StoryPoolItem>();
            IReadOnlyList<StoryPoolItem> all = StoryCatalog.Pool;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].IsLeapfrog && !p.Has(all[i].DocId))
                {
                    unownedLeap.Add(all[i]);
                }
            }

            if (unownedLeap.Count > 0)
            {
                float chance = Math.Min(0.50f, 0.10f + 0.05f * p.LeapMissStreak);
                if (rng.NextFloat() < chance)
                {
                    p.LeapMissStreak = 0;
                    StoryPoolItem pick = unownedLeap[rng.NextInt(unownedLeap.Count)];
                    Give(p, pick.DocId);
                    TrackRecent(p, pick.DocId);
                    return new StoryDelivery(StoryDeliveryKind.Pool, new List<string> { pick.DocId }, NewRecord(pick.DocId));
                }

                p.LeapMissStreak++;
            }

            int maxDepth = p.MaxUnlockedDepth;
            List<StoryPoolItem> eligible = new List<StoryPoolItem>();
            for (int i = 0; i < all.Count; i++)
            {
                StoryPoolItem item = all[i];
                if (!item.IsLeapfrog
                    && item.MinDepth <= maxDepth
                    && item.Category != StoryEndCause.Fall
                    && item.Category != StoryEndCause.CoopOneEscaped)
                {
                    eligible.Add(item);
                }
            }

            if (eligible.Count == 0)
            {
                return StoryDelivery.None;
            }

            StoryEndCause preferred = rawCause == StoryEndCause.None
                ? (end == StoryFloorEnd.Cleared ? StoryEndCause.Cleared : StoryEndCause.Caught)
                : rawCause;

            StoryDelivery picked = null;
            if (rng.NextInt(2) == 0)
            {
                List<StoryPoolItem> byCause = new List<StoryPoolItem>();
                for (int i = 0; i < eligible.Count; i++)
                {
                    if (eligible[i].Category == preferred)
                    {
                        byCause.Add(eligible[i]);
                    }
                }

                picked = PickFromSubset(p, byCause, rng);
            }

            if (picked == null)
            {
                picked = PickFromSubset(p, eligible, rng);
            }

            return picked ?? StoryDelivery.None;
        }

        static StoryDelivery PickFromSubset(StoryProgress p, List<StoryPoolItem> items, IRandom rng)
        {
            if (items.Count == 0)
            {
                return null;
            }

            List<string> candidates = new List<string>();
            for (int i = 0; i < items.Count; i++)
            {
                string id = items[i].DocId;
                if (!p.Has(id) && !p.RecentPoolIds.Contains(id))
                {
                    candidates.Add(id);
                }
            }

            if (candidates.Count > 0)
            {
                return IssuePoolDoc(p, candidates[rng.NextInt(candidates.Count)], StoryDeliveryKind.Pool);
            }

            for (int i = 0; i < items.Count; i++)
            {
                string id = items[i].DocId;
                if (!p.Has(id))
                {
                    candidates.Add(id);
                }
            }

            if (candidates.Count > 0)
            {
                return IssuePoolDoc(p, candidates[rng.NextInt(candidates.Count)], StoryDeliveryKind.Pool);
            }

            for (int i = 0; i < items.Count; i++)
            {
                StoryPoolItem item = items[i];
                if (p.Has(item.DocId)
                    && !string.IsNullOrEmpty(item.DuplicateDocId)
                    && !p.Has(item.DuplicateDocId)
                    && !p.RecentPoolIds.Contains(item.DuplicateDocId))
                {
                    candidates.Add(item.DuplicateDocId);
                }
            }

            if (candidates.Count > 0)
            {
                return IssuePoolDoc(p, candidates[rng.NextInt(candidates.Count)], StoryDeliveryKind.DuplicateNote);
            }

            for (int i = 0; i < items.Count; i++)
            {
                StoryPoolItem item = items[i];
                if (p.Has(item.DocId)
                    && !string.IsNullOrEmpty(item.DuplicateDocId)
                    && !p.Has(item.DuplicateDocId))
                {
                    candidates.Add(item.DuplicateDocId);
                }
            }

            if (candidates.Count > 0)
            {
                return IssuePoolDoc(p, candidates[rng.NextInt(candidates.Count)], StoryDeliveryKind.DuplicateNote);
            }

            return null;
        }

        static StoryDelivery IssuePoolDoc(StoryProgress p, string docId, StoryDeliveryKind kind)
        {
            Give(p, docId);
            TrackRecent(p, docId);
            return new StoryDelivery(kind, new List<string> { docId }, NewRecord(docId));
        }
    }
}

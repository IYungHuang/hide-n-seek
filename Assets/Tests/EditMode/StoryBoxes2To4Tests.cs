using System;
using System.Collections.Generic;
using NUnit.Framework;
using HideNSeek.Core;

namespace HideNSeek.Tests
{
    public class StoryBoxes2To4Tests
    {
        static readonly DateTime Day = new DateTime(2026, 12, 6);

        static StoryProgress Started()
        {
            StoryProgress p = new StoryProgress();
            StoryRules.OnSinglePlayerStart(p, Day);
            return p;
        }

        static StoryFloorContext Ctx(
            float clearSec = 120f,
            StoryEndCause cause = StoryEndCause.Cleared,
            bool standardOni = false,
            bool dragged = false,
            bool breached = false,
            DateTime? today = null)
        {
            return new StoryFloorContext
            {
                ClippingSeconds = 40f,
                ClearSeconds = clearSec,
                PeakSeconds = 45f,
                Today = today ?? Day,
                Cause = cause,
                EncounteredStandardOni = standardOni,
                WasDragged = dragged,
                WallBreached = breached,
            };
        }

        [Test]
        public void FullTwelveFloorRunDeliversBoxesTwoToFourEndingAndPostClearResend()
        {
            StoryProgress p = Started();
            SeededRandom rng = new SeededRandom(12345UL);

            Assert.AreEqual(17, p.CurrentSensorNumber);
            Assert.IsTrue(p.Sensor17Used);
            Assert.AreEqual(StoryDeliveryKind.None, StoryRules.OnFloorEntered(p, 2, Day).Kind);
            Assert.AreEqual(StoryDeliveryKind.Envelope, StoryRules.OnFloorEnded(p, 3, StoryFloorEnd.Cleared, Ctx(), rng).Kind);

            // Box 2 arrives on Floor 4.
            StoryDelivery b2 = StoryRules.OnFloorEntered(p, 4, Day);
            Assert.AreEqual(StoryDeliveryKind.Box, b2.Kind);
            CollectionAssert.AreEqual(new[] { "box2", "box2.note" }, b2.DocIds);
            Assert.AreEqual("2026.12.6", p.Box2Date);
            Assert.AreEqual("2025", p.Box2RecentYear);
            Assert.AreEqual(2, p.MaxUnlockedDepth);
            Assert.AreEqual(StoryDeliveryKind.None, StoryRules.OnFloorEntered(p, 4, Day.AddDays(1)).Kind);

            // Envelope 2 opens on Floor 6 clear (with Standard oni encounter).
            StoryDelivery e2 = StoryRules.OnFloorEnded(p, 6, StoryFloorEnd.Cleared, Ctx(clearSec: 180f, standardOni: true), rng);
            Assert.AreEqual(StoryDeliveryKind.Envelope, e2.Kind);
            CollectionAssert.AreEqual(new[] { "env2.transfer", "env2.seismo", "env2.roster", "env2.still", "env2.note" }, e2.DocIds);
            Assert.AreEqual("2025-03-19 20:18", p.Box2StillTime);
            StringAssert.Contains("419", p.Box2StillSource);
            StringAssert.Contains("查無司法登錄", p.Box2StillSource);

            // Box 3 arrives on Floor 7 (hand-delivered, 3 days later than dub tape 8).
            StoryDelivery b3 = StoryRules.OnFloorEntered(p, 7, Day);
            Assert.AreEqual(StoryDeliveryKind.Box, b3.Kind);
            CollectionAssert.AreEqual(new[] { "box3" }, b3.DocIds);
            Assert.AreEqual("2026.12.6", p.Box3Date);
            Assert.AreEqual("2026.12.3", p.Box3TapeDate);
            Assert.AreEqual(3, p.MaxUnlockedDepth);

            // Envelope 3 opens on Floor 9 clear with PeakTime from Reel 9 + 3 min late peak after clear.
            StoryFloorContext ctx9 = new StoryFloorContext
            {
                ClippingSeconds = 40f,
                ClearSeconds = 360f, // 22:12 + 6m = 22 時 18 分; +3m = 22 時 21 分
                PeakSeconds = 120f,  // 22:12 + 2m = 22 時 14 分
                Today = Day,
                Cause = StoryEndCause.Cleared,
            };
            StoryDelivery e3 = StoryRules.OnFloorEnded(p, 9, StoryFloorEnd.Cleared, ctx9, rng);
            Assert.AreEqual(StoryDeliveryKind.Envelope, e3.Kind);
            CollectionAssert.AreEqual(new[] { "env3.resonance", "env3.holmDeath", "env3.holmDuty", "env3.photo", "env3.tape" }, e3.DocIds);
            Assert.AreEqual("22 時 14 分", p.Box3PeakTime);
            Assert.AreEqual("22 時 21 分", p.Box3LatePeakTime);

            // Box 4 arrives on Floor 10 with future outer dub date (+3 days).
            StoryDelivery b4 = StoryRules.OnFloorEntered(p, 10, Day);
            Assert.AreEqual(StoryDeliveryKind.Box, b4.Kind);
            CollectionAssert.AreEqual(new[] { "box4" }, b4.DocIds);
            Assert.AreEqual("2026.12.6", p.Box4Date);
            Assert.AreEqual("2026.12.9", p.Box4TapeDate);
            Assert.AreEqual(4, p.MaxUnlockedDepth);
            Assert.IsFalse(p.GameCleared);

            // Envelope 4 + Ending on Floor 12 clear.
            StoryDelivery e4 = StoryRules.OnFloorEnded(p, 12, StoryFloorEnd.Cleared, Ctx(), rng);
            Assert.AreEqual(StoryDeliveryKind.Envelope, e4.Kind);
            CollectionAssert.AreEqual(new[] { "env4.drilling", "env4.reel13", "env4.still", "env4.stack", "ending.comment" }, e4.DocIds);
            Assert.IsTrue(p.GameCleared);
            Assert.AreEqual("2026.12.6", p.ClearDate);
            Assert.AreEqual(9, p.FinalOniFaceCount);

            string stackText = StoryCatalog.Fill(StoryCatalog.Doc("env4.stack").Body, p);
            StringAssert.Contains("17（已回收）", stackText);
            StringAssert.Contains("目前合計模板數　9", stackText);

            // Post-clear new run receives Box 1 resent with his messy handwriting, once only.
            StoryDelivery resend = StoryRules.OnSinglePlayerStart(p, Day.AddDays(2));
            Assert.AreEqual(StoryDeliveryKind.Box, resend.Kind);
            CollectionAssert.AreEqual(new[] { "box1.after" }, resend.DocIds);
            Assert.AreEqual("2026.12.8", p.Box1AfterDate);
            Assert.AreEqual(18, p.CurrentSensorNumber);

            StoryDelivery thirdRun = StoryRules.OnSinglePlayerStart(p, Day.AddDays(3));
            Assert.AreEqual(StoryDeliveryKind.None, thirdRun.Kind);
            Assert.AreEqual(19, p.CurrentSensorNumber);
        }

        [Test]
        public void Box2WithoutStandardOniUsesTransferPhotoFallback()
        {
            StoryProgress p = Started();
            StoryRules.OnFloorEntered(p, 4, Day);
            StoryDelivery e2 = StoryRules.OnFloorEnded(p, 6, StoryFloorEnd.Cleared, Ctx(standardOni: false), new SeededRandom(9UL));
            Assert.AreEqual(StoryDeliveryKind.Envelope, e2.Kind);
            StringAssert.Contains("轉監紀錄附照", p.Box2StillSource);
            StringAssert.Contains("P-419", p.Box2StillSource);
        }

        [Test]
        public void SensorNumbersAndSubsidenceCarryAcrossFallsAndRuns()
        {
            StoryProgress p = Started();
            Assert.AreEqual(17, p.CurrentSensorNumber);

            // First fall on Floor 3 (Depth 1).
            StoryDelivery f1 = StoryRules.OnPlayerFell(p, 3);
            Assert.AreEqual(StoryDeliveryKind.Subsidence, f1.Kind);
            CollectionAssert.AreEqual(new[] { "fall.first" }, f1.DocIds);
            Assert.AreEqual(1, p.TotalFalls);
            Assert.AreEqual(17, p.FirstFallSensor);
            Assert.AreEqual(18, p.CurrentSensorNumber);
            CollectionAssert.AreEqual(new[] { 17 }, p.FallenSensors);

            string firstReport = StoryCatalog.Fill(StoryCatalog.Doc("fall.first").Body, p);
            StringAssert.Contains("沉降測點　17", firstReport);
            StringAssert.Contains("補設測點　17", firstReport);

            // Second fall still at Depth 1 yields no new subsidence doc, but keeps counting.
            Assert.AreEqual(StoryDeliveryKind.None, StoryRules.OnPlayerFell(p, 3).Kind);
            Assert.AreEqual(2, p.TotalFalls);
            Assert.AreEqual(19, p.CurrentSensorNumber);

            // Unlock Depth 2 and Depth 3: fall.d2 and fall.d3 become eligible.
            StoryRules.OnFloorEntered(p, 4, Day);
            StoryDelivery f2 = StoryRules.OnPlayerFell(p, 4);
            Assert.AreEqual(StoryDeliveryKind.Subsidence, f2.Kind);
            CollectionAssert.AreEqual(new[] { "fall.d2" }, f2.DocIds);

            StoryRules.OnFloorEntered(p, 7, Day);
            StoryDelivery f3 = StoryRules.OnPlayerFell(p, 7);
            Assert.AreEqual(StoryDeliveryKind.Subsidence, f3.Kind);
            CollectionAssert.AreEqual(new[] { "fall.d3" }, f3.DocIds);

            // Many more falls accumulate cleanly and stay one page on env4.stack.
            for (int i = 0; i < 46; i++)
            {
                StoryRules.OnPlayerFell(p, 7);
            }

            Assert.AreEqual(50, p.TotalFalls);
            Assert.AreEqual(8 + 50 + 1, p.FinalOniFaceCount);
            string stack = StoryCatalog.Fill(StoryCatalog.Doc("env4.stack").Body, p);
            StringAssert.Contains("等共 50 名", stack);
            Assert.LessOrEqual(StoryText.Layout(stack, StoryCatalog.PageColumns).Count, StoryCatalog.PageLines);
        }

        [Test]
        public void SpecialEventsDeliverOnceEach()
        {
            StoryProgress p = Started();
            SeededRandom rng = new SeededRandom(11UL);
            // Exhaust fixed1-3 & env1 + comment1 first.
            StoryRules.OnFloorEnded(p, 1, StoryFloorEnd.Died, Ctx(cause: StoryEndCause.Caught), rng);
            StoryRules.OnFloorEnded(p, 2, StoryFloorEnd.Cleared, Ctx(), rng);
            StoryRules.OnFloorEnded(p, 3, StoryFloorEnd.Cleared, Ctx(), rng);
            StoryRules.OnFloorEnded(p, 3, StoryFloorEnd.Cleared, Ctx(), rng);

            StoryDelivery drag = StoryRules.OnFloorEnded(p, 2, StoryFloorEnd.Died, Ctx(dragged: true), rng);
            Assert.AreEqual(StoryDeliveryKind.SpecialEvent, drag.Kind);
            CollectionAssert.AreEqual(new[] { "event.drag" }, drag.DocIds);

            StoryDelivery breach = StoryRules.OnFloorEnded(p, 3, StoryFloorEnd.Cleared, Ctx(dragged: true, breached: true), rng);
            Assert.AreEqual(StoryDeliveryKind.SpecialEvent, breach.Kind);
            CollectionAssert.AreEqual(new[] { "event.breach" }, breach.DocIds);

            StoryDelivery coop = StoryRules.OnFloorEnded(
                p,
                2,
                StoryFloorEnd.Cleared,
                Ctx(cause: StoryEndCause.CoopOneEscaped, dragged: true, breached: true),
                rng);
            Assert.AreEqual(StoryDeliveryKind.SpecialEvent, coop.Kind);
            CollectionAssert.AreEqual(new[] { "pool.coop.wave" }, coop.DocIds);

            // Already triggered: next call draws from pool instead of repeating special events.
            StoryDelivery next = StoryRules.OnFloorEnded(
                p,
                2,
                StoryFloorEnd.Cleared,
                Ctx(cause: StoryEndCause.CoopOneEscaped, dragged: true, breached: true),
                rng);
            Assert.AreNotEqual(StoryDeliveryKind.SpecialEvent, next.Kind);
        }

        [Test]
        public void PoolRespectsDepthGateUnseenPriorityDuplicateNotesAndExhaustion()
        {
            StoryProgress p = Started();
            // Mark fixed + comment done cleanly.
            p.FixedIssued = 2;
            p.Envelopes.Add("env1");
            p.Comment1Issued = true;

            SeededRandom rng = new SeededRandom(777UL);
            List<string> got = new List<string>();
            for (int i = 0; i < 40; i++)
            {
                StoryDelivery d = StoryRules.OnFloorEnded(p, 2, StoryFloorEnd.Cleared, Ctx(), rng);
                if (d.Kind == StoryDeliveryKind.None)
                {
                    break;
                }

                got.Add(d.DocIds[0]);
            }

            // Should never deliver Depth 2-4 items while max floor is <= 3.
            foreach (StoryPoolItem item in StoryCatalog.Pool)
            {
                if (item.MinDepth >= 2)
                {
                    Assert.IsFalse(p.Has(item.DocId), "depth-gated " + item.DocId + " leaked at Depth 1");
                }
            }

            // All Depth 1 base items + Depth 1 duplicate notes + leapfrog items should eventually exhaust to None.
            Assert.IsTrue(p.Has("pool.caught.d1a"));
            Assert.IsTrue(p.Has("pool.caught.d1a.dup"));
            Assert.IsTrue(p.Has("pool.spike.d1a"));
            Assert.IsTrue(p.Has("pool.spike.d1a.dup"));
            Assert.IsTrue(p.Has("pool.clear.d1a"));
            Assert.IsTrue(p.Has("pool.clear.d1a.dup"));
            Assert.AreEqual(StoryDeliveryKind.None, StoryRules.OnFloorEnded(p, 2, StoryFloorEnd.Cleared, Ctx(), rng).Kind);

            // Advancing to Depth 2 unlocks Depth 2 pool docs immediately.
            StoryRules.OnFloorEntered(p, 4, Day);
            StoryDelivery depth2 = StoryRules.OnFloorEnded(p, 4, StoryFloorEnd.Died, Ctx(cause: StoryEndCause.Caught), rng);
            Assert.AreNotEqual(StoryDeliveryKind.None, depth2.Kind);
        }

        [Test]
        public void PoolSoftlyPrefersMatchingDeathCause()
        {
            int spikeOnSpike = 0;
            int totalDraws = 200;

            for (int seed = 1; seed <= totalDraws; seed++)
            {
                StoryProgress p = Started();
                p.FixedIssued = 2;
                p.Envelopes.Add("env1");
                p.Comment1Issued = true;
                // Mark leapfrogs owned so this test specifically measures regular cause affinity.
                p.Fragments.Add("pool.caught.leap");
                p.Fragments.Add("pool.clear.leap");

                StoryDelivery d = StoryRules.OnFloorEnded(
                    p,
                    2,
                    StoryFloorEnd.Died,
                    Ctx(cause: StoryEndCause.Spike),
                    new SeededRandom((ulong)seed));
                if (d.DocIds.Count > 0 && d.DocIds[0].StartsWith("pool.spike."))
                {
                    spikeOnSpike++;
                }
            }

            // Soft preference: 50% forced Spike + 50% uniform across 6 Depth-1 items (2/6 Spike) ~= 66.7%.
            Assert.Greater(spikeOnSpike, 100, "expected spike cause affinity well above 33% baseline, got " + spikeOnSpike + "/200");
            Assert.Less(spikeOnSpike, 190, "expected soft preference rather than 100%, got " + spikeOnSpike + "/200");
        }

        [Test]
        public void LeapfrogProbabilityGrowsWithMissesAndResetsOnHit()
        {
            StoryProgress p = Started();
            p.FixedIssued = 2;
            p.Envelopes.Add("env1");
            p.Comment1Issued = true;
            SeededRandom rng = new SeededRandom(42UL);

            bool sawLeap = false;
            bool streakIncremented = false;
            for (int i = 0; i < 20; i++)
            {
                int prevStreak = p.LeapMissStreak;
                StoryDelivery d = StoryRules.OnFloorEnded(p, 1, StoryFloorEnd.Cleared, Ctx(), rng);
                if (d.DocIds.Count > 0 && d.DocIds[0].EndsWith(".leap"))
                {
                    sawLeap = true;
                    Assert.AreEqual(0, p.LeapMissStreak);
                    break;
                }

                if (p.LeapMissStreak > prevStreak)
                {
                    streakIncremented = true;
                }
            }

            Assert.IsTrue(sawLeap, "pity streak should guarantee leapfrog hit within 20 draws");
            Assert.IsTrue(streakIncremented || p.LeapMissStreak == 0);
        }

        [Test]
        public void ClassifyDeathCauseMapsAllSourcesCorrectly()
        {
            Assert.AreEqual(StoryEndCause.Spike, StoryRules.ClassifyDeathCause("spikes"));
            Assert.AreEqual(StoryEndCause.Spike, StoryRules.ClassifyDeathCause("地刺"));
            Assert.AreEqual(StoryEndCause.Fall, StoryRules.ClassifyDeathCause("墜入深淵"));
            Assert.AreEqual(StoryEndCause.Caught, StoryRules.ClassifyDeathCause("重裝魔王"));
            Assert.AreEqual(StoryEndCause.Caught, StoryRules.ClassifyDeathCause("被抓時太累"));
            Assert.AreEqual(StoryEndCause.Caught, StoryRules.ClassifyDeathCause("傷勢太重"));
            Assert.AreEqual(StoryEndCause.Caught, StoryRules.ClassifyDeathCause(""));
            Assert.AreEqual(StoryEndCause.Caught, StoryRules.ClassifyDeathCause(null));
        }

        [Test]
        public void LegacyVersionOneProgressNormalizesCleanly()
        {
            StoryProgress legacy = new StoryProgress
            {
                Version = 1,
                Box1Date = "2026.11.26",
                ClippingTime = "下午 2 時 31 分",
                FixedIssued = 2,
                Comment1Issued = true,
                FallenSensors = null,
                SpecialEvents = null,
                RecentPoolIds = null,
                NextSensorNumber = 0,
            };
            legacy.Boxes.Add("box1");
            legacy.Envelopes.Add("env1");
            legacy.Fragments.AddRange(new[] { "box1", "fixed1", "fixed2", "fixed3", "env1.label", "env1.reportA", "env1.reportB", "env1.clipping", "comment1" });

            legacy.Normalize();
            Assert.AreEqual(2, legacy.Version);
            Assert.IsTrue(legacy.Sensor17Used);
            Assert.AreEqual(17, legacy.CurrentSensorNumber);
            Assert.AreEqual(18, legacy.NextSensorNumber);
            Assert.AreEqual(3, legacy.HighestFloorReached);
            Assert.AreEqual(1, legacy.MaxUnlockedDepth);
            Assert.IsNotNull(legacy.FallenSensors);
            Assert.IsNotNull(legacy.SpecialEvents);
            Assert.IsNotNull(legacy.RecentPoolIds);
            Assert.AreEqual("", legacy.Box2Date);

            // Entering Floor 4 next continues seamlessly into Box 2.
            StoryDelivery b2 = StoryRules.OnFloorEntered(legacy, 4, Day);
            Assert.AreEqual(StoryDeliveryKind.Box, b2.Kind);
            Assert.IsTrue(legacy.Has("box2"));
        }
    }
}

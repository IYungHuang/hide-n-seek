using System;
using NUnit.Framework;
using HideNSeek.Core;

namespace HideNSeek.Tests
{
    public class StoryRulesTests
    {
        static readonly DateTime Day = new DateTime(2026, 11, 26);

        static StoryProgress Started()
        {
            StoryProgress p = new StoryProgress();
            StoryRules.OnSinglePlayerStart(p, Day);
            return p;
        }

        [Test]
        public void TheBoxAndTheNoteComeOnceAndTheDateIsKept()
        {
            StoryProgress p = new StoryProgress();
            StoryDelivery first = StoryRules.OnSinglePlayerStart(p, Day);
            Assert.AreEqual(StoryDeliveryKind.Box, first.Kind);
            CollectionAssert.AreEqual(new[] { "box1", "fixed1" }, p.Fragments);
            Assert.AreEqual("2026.11.26", p.Box1Date);

            StoryDelivery second = StoryRules.OnSinglePlayerStart(p, new DateTime(2027, 1, 2));
            Assert.AreEqual(StoryDeliveryKind.None, second.Kind);
            Assert.AreEqual("2026.11.26", p.Box1Date);
            Assert.AreEqual(2, p.Fragments.Count);
        }

        [Test]
        public void TheFixedFragmentsCarryAcrossRuns()
        {
            StoryProgress p = Started();
            StoryDelivery a = StoryRules.OnFloorEnded(p, 1, StoryFloorEnd.Died, 10f);
            Assert.AreEqual(StoryDeliveryKind.Fixed, a.Kind);
            CollectionAssert.AreEqual(new[] { "fixed2" }, a.DocIds);
            StoryDelivery b = StoryRules.OnFloorEnded(p, 1, StoryFloorEnd.Cleared, 10f);
            CollectionAssert.AreEqual(new[] { "fixed3" }, b.DocIds);
            Assert.AreEqual(2, p.FixedIssued);
            Assert.AreEqual(StoryDeliveryKind.None, StoryRules.OnFloorEnded(p, 1, StoryFloorEnd.Died, 10f).Kind);
        }

        [Test]
        public void TheEnvelopeComesFirstOnTheThirdFloorAndTheFixedOnesFollow()
        {
            StoryProgress p = Started();
            StoryDelivery e = StoryRules.OnFloorEnded(p, 3, StoryFloorEnd.Cleared, 33 * 60f);
            Assert.AreEqual(StoryDeliveryKind.Envelope, e.Kind);
            CollectionAssert.AreEqual(new[] { "env1.label", "env1.reportA", "env1.reportB", "env1.clipping" }, e.DocIds);
            Assert.AreEqual("下午 2 時 31 分", p.ClippingTime);
            Assert.AreEqual(0, p.FixedIssued);
            Assert.AreEqual("fixed2", StoryRules.OnFloorEnded(p, 1, StoryFloorEnd.Died, 1f).DocIds[0]);
            Assert.AreEqual("fixed3", StoryRules.OnFloorEnded(p, 1, StoryFloorEnd.Died, 1f).DocIds[0]);
            Assert.AreEqual("comment1", StoryRules.OnFloorEnded(p, 1, StoryFloorEnd.Died, 1f).DocIds[0]);
            Assert.AreEqual(StoryDeliveryKind.None, StoryRules.OnFloorEnded(p, 1, StoryFloorEnd.Died, 1f).Kind);
        }

        [Test]
        public void TheEnvelopeOpensOnlyOnce()
        {
            StoryProgress p = Started();
            StoryRules.OnFloorEnded(p, 3, StoryFloorEnd.Cleared, 100f);
            string time = p.ClippingTime;
            StoryDelivery again = StoryRules.OnFloorEnded(p, 3, StoryFloorEnd.Cleared, 900f);
            Assert.AreNotEqual(StoryDeliveryKind.Envelope, again.Kind);
            Assert.AreEqual(time, p.ClippingTime);
        }

        [Test]
        public void TheCommentNeedsTheEnvelopeAndBothFixedOnes()
        {
            StoryProgress p = Started();
            StoryRules.OnFloorEnded(p, 1, StoryFloorEnd.Died, 1f);
            StoryRules.OnFloorEnded(p, 1, StoryFloorEnd.Died, 1f);
            Assert.AreEqual(StoryDeliveryKind.None, StoryRules.OnFloorEnded(p, 1, StoryFloorEnd.Died, 1f).Kind, "no envelope yet");
            Assert.IsFalse(p.Comment1Issued);
            StoryRules.OnFloorEnded(p, 3, StoryFloorEnd.Cleared, 1f);
            StoryDelivery c = StoryRules.OnFloorEnded(p, 2, StoryFloorEnd.Cleared, 1f);
            Assert.AreEqual(StoryDeliveryKind.Comment, c.Kind);
            Assert.AreEqual("新紀錄 · 頻道留言", c.Title);
            Assert.AreEqual(StoryDeliveryKind.None, StoryRules.OnFloorEnded(p, 2, StoryFloorEnd.Cleared, 1f).Kind);
        }

        [Test]
        public void ADeathCountsAndADeathOnTheThirdFloorDoesNotOpenTheEnvelope()
        {
            StoryProgress p = Started();
            StoryDelivery d = StoryRules.OnFloorEnded(p, 3, StoryFloorEnd.Died, 5f);
            Assert.AreEqual(StoryDeliveryKind.Fixed, d.Kind);
            Assert.AreEqual(0, p.Envelopes.Count);
            Assert.AreEqual("", p.ClippingTime);
        }

        [Test]
        public void NothingBeforeTheBox()
        {
            StoryProgress p = new StoryProgress();
            Assert.AreEqual(StoryDeliveryKind.None, StoryRules.OnFloorEnded(p, 3, StoryFloorEnd.Cleared, 5f).Kind);
            Assert.AreEqual(0, p.Fragments.Count);
            Assert.AreEqual(0, p.FixedIssued);
        }

        [Test]
        public void TitlesNameWhatCame()
        {
            StoryProgress p = new StoryProgress();
            Assert.AreEqual("包裹已收到", StoryRules.OnSinglePlayerStart(p, Day).Title);
            Assert.AreEqual("新紀錄 · 操作員錄音 · 第 1 卷", StoryRules.OnFloorEnded(p, 1, StoryFloorEnd.Died, 1f).Title);
            StoryRules.OnFloorEnded(p, 1, StoryFloorEnd.Died, 1f);
            Assert.AreEqual("第 1 盒 · 紙袋已拆", StoryRules.OnFloorEnded(p, 3, StoryFloorEnd.Cleared, 1f).Title);
        }

        [Test]
        public void ReadsCountOpeningsAndKeepTheFirstTime()
        {
            StoryProgress p = new StoryProgress();
            Assert.IsNull(p.ReadOf("box1"));
            p.MarkOpened("box1", "t1");
            StoryRead r = p.MarkOpened("box1", "t2");
            Assert.AreEqual(2, r.Count);
            Assert.AreEqual("t1", r.FirstOpened);
        }
    }
}

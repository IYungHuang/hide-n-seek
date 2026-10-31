using System.Collections.Generic;
using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class TerminalReadoutTests
    {
        [Test]
        public void BarRoundsToCellsAndClamps()
        {
            Assert.AreEqual("#######---", TerminalText.Bar(0.7f, 10, "#", "-"));
            Assert.AreEqual("----------", TerminalText.Bar(-1f, 10, "#", "-"));
            Assert.AreEqual("##########", TerminalText.Bar(2f, 10, "#", "-"));
            Assert.AreEqual("----------", TerminalText.Bar(float.NaN, 10, "#", "-"));
        }

        [Test]
        public void PulseFollowsPressureStaminaAndCritical()
        {
            Assert.AreEqual(PulseLevel.Calm, TerminalText.Pulse(0f, 1f, false));
            Assert.AreEqual(PulseLevel.Raised, TerminalText.Pulse(0.4f, 1f, false));
            Assert.AreEqual(PulseLevel.Racing, TerminalText.Pulse(0f, 0.2f, false));
            Assert.AreEqual(PulseLevel.Racing, TerminalText.Pulse(0f, 1f, true));
            Assert.AreEqual("平穩", TerminalText.PulseLabel(PulseLevel.Calm));
            Assert.AreEqual("偏高", TerminalText.PulseLabel(PulseLevel.Raised));
            Assert.AreEqual("急促", TerminalText.PulseLabel(PulseLevel.Racing));
        }

        [Test]
        public void InjuriesMapToPartsInOrderAndMerge()
        {
            Assert.IsEmpty(InjuryMap.Describe(0));

            List<InjuryLine> one = InjuryMap.Describe(1);
            Assert.AreEqual(1, one.Count);
            Assert.AreEqual(BodyPart.LegLeft, one[0].Part);
            Assert.AreEqual(1, one[0].Count);

            List<InjuryLine> seven = InjuryMap.Describe(7);
            Assert.AreEqual(BodyPart.LegLeft, seven[0].Part);
            Assert.AreEqual(2, seven[0].Count);
            int total = 0;
            foreach (InjuryLine line in seven) total += line.Count;
            Assert.AreEqual(7, total);
            Assert.AreEqual(6, seven.Count);
        }

        [Test]
        public void PartForCyclesAndToleratesNegatives()
        {
            Assert.AreEqual(BodyPart.LegLeft, InjuryMap.PartFor(-3));
            Assert.AreEqual(BodyPart.Head, InjuryMap.PartFor(5));
            Assert.AreEqual(BodyPart.LegLeft, InjuryMap.PartFor(6));
            Assert.AreEqual("左腿", InjuryMap.PartName(BodyPart.LegLeft));
            Assert.AreEqual("頭部", InjuryMap.PartName(BodyPart.Head));
        }
    }
}

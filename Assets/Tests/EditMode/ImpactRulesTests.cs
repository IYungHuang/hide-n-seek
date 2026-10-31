using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests.EditMode
{
    [TestFixture]
    public class ImpactRulesTests
    {
        static readonly ImpactTuning Tuning = new ImpactTuning();

        [Test]
        public void GradesFollowTheMomentumBands()
        {
            Assert.AreEqual(ImpactGrade.None, ImpactRules.Grade(169f, Tuning));
            Assert.AreEqual(ImpactGrade.Graze, ImpactRules.Grade(170f, Tuning));
            Assert.AreEqual(ImpactGrade.Graze, ImpactRules.Grade(689f, Tuning));
            Assert.AreEqual(ImpactGrade.Hit, ImpactRules.Grade(690f, Tuning));
            Assert.AreEqual(ImpactGrade.Hit, ImpactRules.Grade(1000f, Tuning));
            Assert.AreEqual(ImpactGrade.Knockdown, ImpactRules.Grade(1001f, Tuning));
        }

        [Test]
        public void NanAndNegativeMomentumAreHarmless()
        {
            Assert.AreEqual(ImpactGrade.None, ImpactRules.Grade(float.NaN, Tuning));
            Assert.AreEqual(ImpactGrade.None, ImpactRules.Grade(-500f, Tuning));
        }

        [Test]
        public void GradesMapToDamageTiers()
        {
            Assert.AreEqual(DamageTier.Graze, ImpactRules.TierFor(ImpactGrade.Graze));
            Assert.AreEqual(DamageTier.Hit, ImpactRules.TierFor(ImpactGrade.Hit));
            Assert.AreEqual(DamageTier.Tackle, ImpactRules.TierFor(ImpactGrade.Knockdown));
        }
    }
}

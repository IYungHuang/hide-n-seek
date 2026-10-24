using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class PassageInfoTests
    {
        private static PassageInfo Passage() => new PassageInfo(0f, 0f, true);

        [Test]
        public void MouthsSitPastEachEnd()
        {
            PassageInfo passage = Passage();
            passage.Mouth(0, 1f, out float x0, out float z0);
            passage.Mouth(1, 1f, out float x1, out float z1);

            Assert.AreEqual(-2.2f, x0, 1e-4f, "the negative mouth, 1 m past the end");
            Assert.AreEqual(0f, z0, 1e-4f);
            Assert.AreEqual(2.2f, x1, 1e-4f, "the positive mouth");
            Assert.AreEqual(0f, z1, 1e-4f);
        }

        [Test]
        public void ZoneCoversInsideAndJustPastTheMouths()
        {
            PassageInfo passage = Passage();
            Assert.IsTrue(passage.InZone(0f, 0f, 1f), "the middle");
            Assert.IsTrue(passage.InZone(1.9f, 0f, 1f), "just past a mouth");
            Assert.IsFalse(passage.InZone(2.5f, 0f, 1f), "too far past the mouth");
            Assert.IsFalse(passage.InZone(0f, 1.2f, 1f), "beside the passage, not in it");
        }

        [Test]
        public void NearerMouthPicksTheCloserEnd()
        {
            PassageInfo passage = Passage();
            Assert.AreEqual(0, passage.NearerMouth(-4f, 2f));
            Assert.AreEqual(1, passage.NearerMouth(4f, -2f));
            Assert.AreEqual(1, passage.NearerMouth(0.2f, 0f));
        }
    }
}

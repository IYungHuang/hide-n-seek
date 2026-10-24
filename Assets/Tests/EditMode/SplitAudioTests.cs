using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class SplitAudioTests
    {
        [Test]
        public void OnePlayerKeepsFullPan()
        {
            Assert.AreEqual(-1f, SplitAudio.Pan(0, 1, -1f), 0.0001f);
            Assert.AreEqual(0.3f, SplitAudio.Pan(0, 1, 0.3f), 0.0001f);
            Assert.AreEqual(1f, SplitAudio.Pan(0, 1, 1f), 0.0001f);
        }

        [Test]
        public void PlayerOneIsLeftPlayerTwoIsRight()
        {
            Assert.AreEqual(-1f, SplitAudio.Pan(0, 2, -1f), 0.0001f);
            Assert.AreEqual(0f, SplitAudio.Pan(0, 2, 1f), 0.0001f);
            Assert.AreEqual(0f, SplitAudio.Pan(1, 2, -1f), 0.0001f);
            Assert.AreEqual(1f, SplitAudio.Pan(1, 2, 1f), 0.0001f);
            Assert.AreEqual(-0.25f, SplitAudio.Pan(0, 2, 0.5f), 0.0001f);
            Assert.AreEqual(0.75f, SplitAudio.Pan(1, 2, 0.5f), 0.0001f);
        }

        [Test]
        public void VolumeFallsToZeroAtMax()
        {
            Assert.AreEqual(1f, SplitAudio.Volume(1f, 2f, 18f), 0.0001f, "inside the near distance");
            Assert.AreEqual(0.5f, SplitAudio.Volume(10f, 2f, 18f), 0.0001f, "halfway is half volume");
            Assert.AreEqual(0f, SplitAudio.Volume(18f, 2f, 18f), 0.0001f, "at the far distance it is silent");
            Assert.AreEqual(0f, SplitAudio.Volume(40f, 2f, 18f), 0.0001f, "and beyond");
        }
    }
}

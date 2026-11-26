using NUnit.Framework;
using HideNSeek.Core;

namespace HideNSeek.Tests
{
    public class StoryFlashTests
    {
        [Test]
        public void ItShowsOnlyOnItsOwnScreen()
        {
            StoryFlash f = new StoryFlash();
            f.Show("x", StoryScreen.Defeat);
            Assert.AreEqual(0f, f.Alpha(StoryScreen.Preview, 0.0));
            Assert.AreEqual(0f, f.Alpha(StoryScreen.Intermission, 0.0));
            Assert.AreEqual(1f, f.Alpha(StoryScreen.Defeat, 100.0));
        }

        [Test]
        public void TheClockStartsAtTheFirstQueryThenFades()
        {
            StoryFlash f = new StoryFlash();
            f.Show("x", StoryScreen.Preview);
            Assert.AreEqual(1f, f.Alpha(StoryScreen.Preview, 50.0));
            Assert.AreEqual(1f, f.Alpha(StoryScreen.Preview, 55.9));
            Assert.AreEqual(0.5f, f.Alpha(StoryScreen.Preview, 56.5), 0.001f);
            Assert.AreEqual(0f, f.Alpha(StoryScreen.Preview, 57.1));
            Assert.AreEqual(0f, f.Alpha(StoryScreen.Preview, 500.0));
        }

        [Test]
        public void ShowStartsOverAndClearHides()
        {
            StoryFlash f = new StoryFlash();
            f.Show("x", StoryScreen.Preview);
            f.Alpha(StoryScreen.Preview, 0.0);
            Assert.AreEqual(0f, f.Alpha(StoryScreen.Preview, 20.0));
            f.Show("y", StoryScreen.Preview);
            Assert.AreEqual(1f, f.Alpha(StoryScreen.Preview, 21.0));
            Assert.AreEqual("y", f.Text);
            f.Clear();
            Assert.AreEqual(0f, f.Alpha(StoryScreen.Preview, 21.5));
            Assert.AreEqual("", f.Text);
        }
    }
}

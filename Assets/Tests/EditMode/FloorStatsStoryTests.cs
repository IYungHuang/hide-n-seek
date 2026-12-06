using NUnit.Framework;
using HideNSeek.Core;

namespace HideNSeek.Tests
{
    public class FloorStatsStoryTests
    {
        [Test]
        public void FirstWarningAndMoveAreNaNUntilNotedAndKeepTheFirstTime()
        {
            FloorStats s = new FloorStats();
            Assert.IsTrue(float.IsNaN(s.FirstWarningAt));
            Assert.IsTrue(float.IsNaN(s.FirstMoveAt));
            s.Tick(0f);
            s.NoteWarning();
            Assert.AreEqual(0f, s.FirstWarningAt);
            s.Tick(10f);
            s.NoteWarning();
            s.NoteMove();
            s.Tick(5f);
            s.NoteMove();
            Assert.AreEqual(0f, s.FirstWarningAt);
            Assert.AreEqual(10f, s.FirstMoveAt);
            s.Reset();
            Assert.IsTrue(float.IsNaN(s.FirstWarningAt));
            Assert.IsTrue(float.IsNaN(s.FirstMoveAt));
        }

        [Test]
        public void FirstBreachAtIsNaNUntilNotedAndResets()
        {
            FloorStats s = new FloorStats();
            Assert.IsTrue(float.IsNaN(s.FirstBreachAt));
            s.Tick(7f);
            s.NoteBreach();
            Assert.AreEqual(7f, s.FirstBreachAt);
            s.Tick(5f);
            s.NoteBreach();
            Assert.AreEqual(7f, s.FirstBreachAt);
            s.Reset();
            Assert.IsTrue(float.IsNaN(s.FirstBreachAt));
        }
    }
}

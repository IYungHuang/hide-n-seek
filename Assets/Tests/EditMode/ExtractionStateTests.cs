using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests.EditMode
{
    [TestFixture]
    public class ExtractionStateTests
    {
        [Test]
        public void InitialStateIsLockedAndRequiresPinsOrToolkit()
        {
            var extraction = new ExtractionState();
            Assert.AreEqual(ExtractionStage.Locked, extraction.Stage);
            Assert.IsTrue(extraction.IsLocked);
            Assert.IsFalse(extraction.IsAlarmActive);
            Assert.IsFalse(extraction.IsGateFullyOpen);

            Assert.IsFalse(extraction.CanStartLockpicking(0, false));
            Assert.IsTrue(extraction.CanStartLockpicking(1, false));
            Assert.IsTrue(extraction.CanStartLockpicking(0, true));
        }

        [Test]
        public void LockpickingWithHairpinConsumesPinAndTriggersOpening()
        {
            var extraction = new ExtractionState
            {
                BaseLockpickSeconds = 2.0f,
                GateCountdownSeconds = 10.0f
            };

            int pins = 2;
            bool unlocked;

            // Halfway
            extraction.UpdateLockpicking(1.0f, true, false, ref pins, out unlocked);
            Assert.IsFalse(unlocked);
            Assert.AreEqual(ExtractionStage.Lockpicking, extraction.Stage);
            Assert.AreEqual(2, pins, "Pin should not be consumed until lock opens");
            Assert.AreEqual(0.5f, extraction.PickProgress, 0.01f);

            // Finish picking
            extraction.UpdateLockpicking(1.0f, true, false, ref pins, out unlocked);
            Assert.IsTrue(unlocked);
            Assert.AreEqual(1, pins, "One pin consumed on success");
            Assert.AreEqual(ExtractionStage.Opening, extraction.Stage);
            Assert.IsTrue(extraction.IsAlarmActive);
            Assert.IsFalse(extraction.IsGateFullyOpen);
        }

        [Test]
        public void LockpickingWithToolkitIsFasterAndDoesNotConsumePins()
        {
            var extraction = new ExtractionState
            {
                BaseLockpickSeconds = 4.0f,
                ToolkitLockpickSeconds = 1.0f
            };

            int pins = 0;
            bool unlocked;

            extraction.UpdateLockpicking(1.0f, true, true, ref pins, out unlocked);
            Assert.IsTrue(unlocked);
            Assert.AreEqual(0, pins);
            Assert.AreEqual(ExtractionStage.Opening, extraction.Stage);
        }

        [Test]
        public void GateCountdownProgressesAndFullyOpens()
        {
            var extraction = new ExtractionState
            {
                GateCountdownSeconds = 8.0f
            };

            int pins = 1;
            extraction.UpdateLockpicking(10f, true, false, ref pins, out _);
            Assert.AreEqual(ExtractionStage.Opening, extraction.Stage);

            bool opened;
            extraction.UpdateGate(4.0f, out opened);
            Assert.IsFalse(opened);
            Assert.AreEqual(4.0f, extraction.RemainingGateSeconds, 0.01f);
            Assert.AreEqual(0.5f, extraction.GateOpenRatio, 0.01f);

            extraction.UpdateGate(4.0f, out opened);
            Assert.IsTrue(opened);
            Assert.AreEqual(ExtractionStage.Escaping, extraction.Stage);
            Assert.AreEqual(1.0f, extraction.GateOpenRatio, 0.01f);
            Assert.IsTrue(extraction.IsGateFullyOpen);
        }

        [Test]
        public void InterruptionDecaysPickProgressGracefully()
        {
            var extraction = new ExtractionState
            {
                BaseLockpickSeconds = 4.0f
            };

            int pins = 1;
            extraction.UpdateLockpicking(2.0f, true, false, ref pins, out _);
            Assert.AreEqual(0.5f, extraction.PickProgress, 0.01f);

            // Stop interacting for 1 second
            extraction.UpdateLockpicking(1.0f, false, false, ref pins, out _);
            Assert.AreEqual(0.25f, extraction.PickProgress, 0.01f);
            Assert.AreEqual(1, pins, "Pins are intact");
        }
    }
}

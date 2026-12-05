using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests
{
    public class CalibrationTutorialTests
    {
        [Test]
        public void FloorZeroHasTutorialLayoutAndSlowSingleOni()
        {
            FloorState f0 = new FloorState(0, 12345UL);
            Assert.IsTrue(f0.IsTutorial);
            Assert.IsFalse(f0.SpikesEnabled);
            Assert.AreEqual(0, f0.FloorNumber);
            Assert.AreEqual(3, f0.GridWidth);
            Assert.AreEqual(2, f0.GridHeight);
            Assert.AreEqual(1, f0.OniCount);
            Assert.AreEqual(0.65f, f0.OniSpeedMultiplier, 1e-5f);
        }

        [Test]
        public void RunStateCompletesTutorialIntoFloorOneWithoutBackpack()
        {
            RunState run = new RunState(999UL);
            Assert.IsTrue(run.StartAtFloor(0));
            Assert.AreEqual(0, run.CurrentFloor);
            Assert.IsTrue(run.CurrentFloorState.IsTutorial);

            run.CompleteTutorial();

            Assert.AreEqual(1, run.CurrentFloor);
            Assert.AreEqual(0, run.EscapesCount);
            Assert.IsFalse(run.HasTacticalBackpack);
            Assert.IsFalse(run.InCardDraft);
            Assert.IsTrue(run.CurrentFloorState.SpikesEnabled);
        }

        [Test]
        public void StageOneItemsCompleteInAnyOrderAndUnlockOnce()
        {
            var tut = new CalibrationTutorial();
            Assert.IsFalse(tut.Room1Unlocked);

            var r1 = tut.Report(false, false, false, true, false, false);
            Assert.IsTrue(r1.AnyNewCheck);
            Assert.AreEqual("貼牆橫移", r1.CompletedLabel);
            Assert.IsFalse(r1.JustUnlockedRoom1);

            var r2 = tut.Report(true, true, false, false, false, false, true);
            Assert.IsTrue(r2.AnyNewCheck);
            Assert.IsFalse(r2.JustUnlockedRoom1);
            Assert.IsFalse(tut.Room1Unlocked);

            var r3 = tut.Report(false, false, true, false, false, false, false);
            Assert.IsTrue(r3.AnyNewCheck);
            Assert.IsTrue(r3.JustUnlockedRoom1);
            Assert.IsTrue(tut.Room1Unlocked);

            // Second call does not re-fire JustUnlockedRoom1
            var r4 = tut.Report(true, true, true, true, false, false, true);
            Assert.IsFalse(r4.AnyNewCheck);
            Assert.IsFalse(r4.JustUnlockedRoom1);
        }

        [Test]
        public void StageTwoTracksPeekAndItemForExtraction()
        {
            var tut = new CalibrationTutorial();
            tut.Report(true, true, true, true, false, false, true);
            Assert.IsTrue(tut.Room1Unlocked);
            Assert.IsFalse(tut.ReadyToExtract);

            tut.Report(false, false, false, false, true, false);
            Assert.IsTrue(tut.Peeked);
            Assert.IsFalse(tut.ReadyToExtract);

            tut.Report(false, false, false, false, false, true);
            Assert.IsTrue(tut.UsedItem);
            Assert.IsTrue(tut.ReadyToExtract);
        }

        [Test]
        public void RelativeDirectionMapsForwardRightBackLeft()
        {
            Assert.AreEqual("前方", CalibrationTutorial.RelativeDirection(0.9f, 0f));
            Assert.AreEqual("右前方", CalibrationTutorial.RelativeDirection(0.4f, 0.8f));
            Assert.AreEqual("左前方", CalibrationTutorial.RelativeDirection(0.4f, -0.8f));
            Assert.AreEqual("右側", CalibrationTutorial.RelativeDirection(0f, 1f));
            Assert.AreEqual("左側", CalibrationTutorial.RelativeDirection(0f, -1f));
            Assert.AreEqual("後方", CalibrationTutorial.RelativeDirection(-0.9f, 0f));
        }
    }
}

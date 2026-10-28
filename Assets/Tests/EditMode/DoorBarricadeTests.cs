using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests.EditMode
{
    [TestFixture]
    public class DoorBarricadeTests
    {
        [Test]
        public void NormalDoorIsNotBarricaded()
        {
            var def = new DoorDefinition();
            var door = new SwingDoor(def);
            Assert.IsFalse(door.IsBarricaded);
            Assert.AreEqual(0, door.BarricadeHealth);
        }

        [Test]
        public void BarricadedDoorBlocksPushAndTakesHitsToBreak()
        {
            var def = new DoorDefinition();
            var door = new SwingDoor(def);

            door.Barricade(3);
            Assert.IsTrue(door.IsBarricaded);
            Assert.AreEqual(3, door.BarricadeHealth);

            // While barricaded, pushes do not open the door
            var push = new DoorPush { Side = 1, Loudness = 1.0f };
            door.Tick(0.1f, push, 0, 90f);
            Assert.AreEqual(0f, door.Angle, 0.001f);
            Assert.IsTrue(door.IsJammed);

            // Hit 1
            bool broken = door.HitBarricade();
            Assert.IsFalse(broken);
            Assert.AreEqual(2, door.BarricadeHealth);
            Assert.IsTrue(door.IsBarricaded);

            // Hit 2
            broken = door.HitBarricade();
            Assert.IsFalse(broken);
            Assert.AreEqual(1, door.BarricadeHealth);
            Assert.IsTrue(door.IsBarricaded);

            // Hit 3 breaks the barricade
            broken = door.HitBarricade();
            Assert.IsTrue(broken);
            Assert.AreEqual(0, door.BarricadeHealth);
            Assert.IsFalse(door.IsBarricaded);

            // Now door can be pushed open
            door.Tick(0.2f, push, 0, 90f);
            Assert.AreNotEqual(0f, door.Angle);
        }

        [Test]
        public void ResetClearsBarricade()
        {
            var def = new DoorDefinition();
            var door = new SwingDoor(def);
            door.Barricade(3);
            Assert.IsTrue(door.IsBarricaded);

            door.Reset();
            Assert.IsFalse(door.IsBarricaded);
            Assert.AreEqual(0, door.BarricadeHealth);
        }
    }
}

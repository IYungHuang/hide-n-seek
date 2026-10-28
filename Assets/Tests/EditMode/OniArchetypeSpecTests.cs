using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests.EditMode
{
    [TestFixture]
    public class OniArchetypeSpecTests
    {
        [Test]
        public void BodySpecHasSpikeAndFlashlightVulnerabilitiesByDefault()
        {
            var body = new BodySpec();
            Assert.IsTrue(body.VulnerableToFloorSpikes);
            Assert.AreEqual(0.5f, body.SpikeSlowFactor);
            Assert.AreEqual(4.0f, body.SpikeSlowDuration);

            Assert.IsTrue(body.VulnerableToFlashlightStun);
            Assert.AreEqual(2.5f, body.FlashlightStunDuration);
        }

        [Test]
        public void FutureArchetypesCanBeImmuneToSpikesOrFlashlight()
        {
            var floatingOni = new BodySpec
            {
                VulnerableToFloorSpikes = false,
                VulnerableToFlashlightStun = true
            };
            Assert.IsFalse(floatingOni.VulnerableToFloorSpikes);

            var blindGoliath = new BodySpec
            {
                VulnerableToFloorSpikes = true,
                VulnerableToFlashlightStun = false
            };
            Assert.IsFalse(blindGoliath.VulnerableToFlashlightStun);
        }

        [Test]
        public void BreakerArchetypeHasHeavyMassAndCannotFitPassages()
        {
            BodySpec breaker = BodySpec.ForArchetype(OniArchetype.Breaker);
            Assert.AreEqual(220f, breaker.Mass);
            Assert.AreEqual(2.3f, breaker.Height);
            Assert.AreEqual(0.48f, breaker.Radius);
            Assert.Greater(breaker.CrouchHeight, 1.2f, "Breaker crouch height (1.6m) cannot fit in 1.2m passage");
            Assert.IsFalse(breaker.VulnerableToFloorSpikes, "Breaker is immune to floor spike hazards");
            Assert.AreEqual(1.2f, breaker.FlashlightStunDuration, "Breaker has high stun resistance");
            Assert.AreEqual(1.6f, breaker.CatchReach);
        }

        [Test]
        public void StalkerArchetypeHasLightAgileMassAndFitsPassages()
        {
            BodySpec stalker = BodySpec.ForArchetype(OniArchetype.Stalker);
            Assert.AreEqual(65f, stalker.Mass);
            Assert.AreEqual(1.75f, stalker.Height);
            Assert.AreEqual(0.32f, stalker.Radius);
            Assert.Less(stalker.CrouchHeight, 1.2f, "Stalker crouch height (0.85m) fits into 1.2m passage");
            Assert.IsTrue(stalker.VulnerableToFloorSpikes, "Stalker is vulnerable to floor spikes");
            Assert.AreEqual(0.4f, stalker.SpikeSlowFactor, "Stalker suffers 60% slow from spikes");
            Assert.AreEqual(3.5f, stalker.FlashlightStunDuration, "Stalker is intensely stunned by high-beam flashlight");
        }

        [Test]
        public void BreakerPassageGameNeverEntersPassage()
        {
            PassageGame game = new PassageGame(new PassageTuning());
            PassageHabits habits = new PassageHabits();

            // Even if an ally is at the far mouth (which normally forces Follow), Breaker cannot enter
            PassagePlan plan = game.Begin(0, 0, 0, AllySeen.AtFarMouth, habits, null, canEnter: false);
            Assert.AreEqual(PassagePlan.Flank, plan, "Incapable oni must always flank");

            // Tick timeout should never switch to Follow if canEnter is false
            game.Tick(10f, true, canEnter: false);
            Assert.AreEqual(PassagePlan.Flank, game.Plan, "Must remain flank and not switch to follow");
        }

        [Test]
        public void BreakerInflictsDoubleDamageToBarricadedDoors()
        {
            var def = new DoorDefinition();
            SwingDoor door = new SwingDoor(def);
            door.Barricade(3);
            Assert.IsTrue(door.IsBarricaded);
            Assert.AreEqual(3, door.BarricadeHealth);

            // Breaker bash: 2 damage per hit
            bool brokenHit1 = door.HitBarricade(2);
            Assert.IsFalse(brokenHit1);
            Assert.AreEqual(1, door.BarricadeHealth);

            bool brokenHit2 = door.HitBarricade(2);
            Assert.IsTrue(brokenHit2);
            Assert.AreEqual(0, door.BarricadeHealth);
            Assert.IsFalse(door.IsBarricaded);
        }

        [Test]
        public void StalkerTakesThreeHitsToBreakStandardBarricade()
        {
            var def = new DoorDefinition();
            SwingDoor door = new SwingDoor(def);
            door.Barricade(3);

            // Stalker bash: 1 damage per hit
            Assert.IsFalse(door.HitBarricade(1));
            Assert.AreEqual(2, door.BarricadeHealth);
            Assert.IsFalse(door.HitBarricade(1));
            Assert.AreEqual(1, door.BarricadeHealth);
            Assert.IsTrue(door.HitBarricade(1));
            Assert.AreEqual(0, door.BarricadeHealth);
        }
    }
}

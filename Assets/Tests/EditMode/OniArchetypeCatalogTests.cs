using System;
using HideNSeek.Core;
using NUnit.Framework;

namespace HideNSeek.Tests.EditMode
{
    [TestFixture]
    public class OniArchetypeCatalogTests
    {
        [Test]
        public void EveryArchetypeHasADefinition()
        {
            foreach (OniArchetype id in Enum.GetValues(typeof(OniArchetype)))
            {
                OniArchetypeDefinition definition = OniArchetypeCatalog.For(id);
                Assert.AreEqual(id, definition.Id, id + " has its own entry");
                Assert.IsNotNull(definition.Body);
                Assert.IsNotNull(definition.Tuning);
                Assert.Greater(definition.ChaseSpeed, definition.PatrolSpeed);
            }

            Assert.AreEqual(Enum.GetValues(typeof(OniArchetype)).Length, OniArchetypeCatalog.All.Count);
        }

        [TestCase(OniArchetype.Standard, 2.52f, 3.24f, 4.59f, 150f, 0.45f, 2.2f, 1.4f, 1, 1.35f)]
        [TestCase(OniArchetype.Breaker, 2.15f, 2.85f, 4.15f, 220f, 0.48f, 2.3f, 1.6f, 2, 1.0f)]
        [TestCase(OniArchetype.Stalker, 2.65f, 3.45f, 4.85f, 65f, 0.32f, 1.75f, 1.3f, 1, 1.35f)]
        public void TheCatalogKeepsTodaysNumbers(
            OniArchetype id, float patrol, float investigate, float chase,
            float mass, float radius, float height, float catchReach, int bash, float bashCooldown)
        {
            OniArchetypeDefinition definition = OniArchetypeCatalog.For(id);
            Assert.AreEqual(patrol, definition.PatrolSpeed);
            Assert.AreEqual(investigate, definition.InvestigateSpeed);
            Assert.AreEqual(chase, definition.ChaseSpeed);
            BodySpec body = definition.Body();
            Assert.AreEqual(mass, body.Mass);
            Assert.AreEqual(radius, body.Radius);
            Assert.AreEqual(height, body.Height);
            Assert.AreEqual(catchReach, body.CatchReach);
            Assert.AreEqual(bash, definition.BarricadeBashDamage);
            Assert.AreEqual(bashCooldown, definition.DoorBashCooldown);
        }

        [Test]
        public void BodySpecForArchetypeUsesTheCatalog()
        {
            foreach (OniArchetypeDefinition definition in OniArchetypeCatalog.All)
            {
                BodySpec viaSpec = BodySpec.ForArchetype(definition.Id);
                BodySpec viaCatalog = definition.Body();
                Assert.AreEqual(viaCatalog.Mass, viaSpec.Mass);
                Assert.AreEqual(viaCatalog.Radius, viaSpec.Radius);
                Assert.AreEqual(viaCatalog.Height, viaSpec.Height);
                Assert.AreNotSame(viaCatalog, viaSpec, "each oni gets its own body");
                Assert.AreEqual(definition.Tuning().VisionRange, OniTuning.ForArchetype(definition.Id).VisionRange);
            }
        }
    }
}

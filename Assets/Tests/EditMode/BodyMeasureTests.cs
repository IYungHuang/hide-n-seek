using HideNSeek.Core;
using HideNSeek.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HideNSeek.Tests.EditMode
{
    /// <summary>The numbers in <see cref="BodySpec"/> come from the models; when a model changes, run Hide-N-Seek > Measure Bodies and copy them again.</summary>
    [TestFixture]
    public class BodyMeasureTests
    {
        private const float Tolerance = 0.02f;

        private static void Matches(string name, BodySpec spec, GameObject model, float scale)
        {
            Assert.IsNotNull(model, name + " model");
            BodyMeasurement measured = BodyMeasure.Measure(model, scale);
            Assert.AreEqual(measured.TorsoHalfDepth, spec.TorsoHalfDepth, Tolerance, name + " TorsoHalfDepth");
            Assert.AreEqual(measured.ArmReach, spec.ArmReach, Tolerance, name + " ArmReach");
            Assert.AreEqual(measured.ShoulderHeight, spec.ShoulderHeight, Tolerance, name + " ShoulderHeight");
            Assert.AreEqual(measured.ArmourHalfWidth, spec.ArmourHalfWidth, Tolerance, name + " ArmourHalfWidth");
            Assert.AreEqual(measured.ArmourFront, spec.ArmourFront, Tolerance, name + " ArmourFront");
            Assert.AreEqual(measured.ArmourBack, spec.ArmourBack, Tolerance, name + " ArmourBack");
            Assert.AreEqual(measured.ArmourBottom, spec.ArmourBottom, Tolerance, name + " ArmourBottom");
            Assert.AreEqual(measured.ArmourTop, spec.ArmourTop, Tolerance, name + " ArmourTop");
            Assert.AreEqual(measured.ShoulderHalfWidth, spec.ShoulderHalfWidth, Tolerance, name + " ShoulderHalfWidth");
            Assert.AreEqual(measured.ShoulderFront, spec.ShoulderFront, Tolerance, name + " ShoulderFront");
            Assert.AreEqual(measured.ShoulderBack, spec.ShoulderBack, Tolerance, name + " ShoulderBack");
            Assert.AreEqual(measured.ShoulderBottom, spec.ShoulderBottom, Tolerance, name + " ShoulderBottom");
            Assert.AreEqual(measured.ShoulderTop, spec.ShoulderTop, Tolerance, name + " ShoulderTop");
            Assert.AreEqual(measured.LegHalfWidth, spec.LegHalfWidth, Tolerance, name + " LegHalfWidth");
            Assert.AreEqual(measured.LegFront, spec.LegFront, Tolerance, name + " LegFront");
            Assert.AreEqual(measured.LegBack, spec.LegBack, Tolerance, name + " LegBack");
            Assert.AreEqual(measured.LegBottom, spec.LegBottom, Tolerance, name + " LegBottom");
            Assert.AreEqual(measured.LegTop, spec.LegTop, Tolerance, name + " LegTop");
        }

        [Test]
        public void OnlyTheHeavyOnisArmourLeavesTheirCapsule()
        {
            Assert.IsFalse(BodySpec.Player().HasArmour, "the survivor's chest is inside its capsule");
            Assert.IsTrue(BodySpec.Oni().HasArmour);
            Assert.IsTrue(BodySpec.Breaker().HasArmour);
            Assert.IsFalse(BodySpec.Stalker().HasArmour, "the Stalker's torso (front 0.24, back 0.19, half width 0.15) is inside its 0.32 capsule");
        }

        [Test]
        public void OnlyTheHeavyOnisShouldersLeaveTheirCapsule()
        {
            Assert.IsFalse(BodySpec.Player().HasShoulders, "the survivor's shoulders (half width 0.24) are inside its 0.35 capsule");
            Assert.IsTrue(BodySpec.Oni().HasShoulders);
            Assert.IsTrue(BodySpec.Breaker().HasShoulders);
            Assert.IsFalse(BodySpec.Stalker().HasShoulders, "the Stalker's shoulders (half 0.18, front 0.14, back 0.19) are inside its 0.32 capsule");
        }

        [Test]
        public void OnlyTheHeavyOnisLowerBodyLeavesTheirCapsule()
        {
            Assert.IsFalse(BodySpec.Player().HasLegs, "the survivor's legs (half width 0.21) are inside its 0.35 capsule");
            Assert.IsTrue(BodySpec.Oni().HasLegs);
            Assert.IsTrue(BodySpec.Breaker().HasLegs);
            Assert.IsFalse(BodySpec.Stalker().HasLegs, "the Stalker's legs (half 0.24, front 0.19, back 0.10) are inside its 0.32 capsule");
        }

        [Test]
        public void TheLowerBodyBlockStartsAtTheHighestStepAndEndsAtTheHips()
        {
            foreach (BodySpec oni in new[] { BodySpec.Oni(), BodySpec.Breaker() })
            {
                Assert.AreEqual(HideNSeek.RigidCharacter.MaxStep, oni.LegBottom, 1e-5f, "not the floor: a box to the floor would block the step-up");
                Assert.AreEqual(oni.ArmourBottom, oni.LegTop, 0.06f, "the thigh skin ends at the hip joint, where the chest block begins");
                Assert.Greater(oni.LegHalfWidth, oni.Radius, "boots and greaves stand out past the capsule");
                Assert.GreaterOrEqual(oni.LegFront, 0f);
                Assert.GreaterOrEqual(oni.LegBack, 0f);
            }
        }

        [Test]
        public void TheLowerBodyBlockSetsTheClearanceWidthAtItsHeights()
        {
            BodySpec oni = BodySpec.Oni();
            Assert.AreEqual(oni.LegHalfWidth, oni.ClearanceRadius(0.5f, 0.9f), 1e-5f, "a block at knee height meets the lower body");
            Assert.AreEqual(oni.Radius, oni.ClearanceRadius(0f, 0.3f), 1e-5f, "a kerb under the box is the feet's");
            Assert.AreEqual(oni.LegHalfWidth, oni.ClearanceRadius(0f, 1.2f), 1e-5f, "a 1.2 m crate meets the standing lower body (0.35 to 1.13 m)");
        }

        [Test]
        public void TheShoulderBlockStartsAtTheShoulderJointAndSitsOverTheChest()
        {
            foreach (BodySpec oni in new[] { BodySpec.Oni(), BodySpec.Breaker() })
            {
                Assert.AreEqual(oni.ShoulderHeight, oni.ShoulderBottom, 0.05f, "the plates are cut at the shoulder joint's height");
                Assert.Greater(oni.ShoulderTop, oni.ShoulderBottom);
                Assert.Less(oni.ShoulderTop, oni.Height, "under the crown");
                Assert.Greater(oni.ShoulderHalfWidth, oni.ArmourHalfWidth, "pauldrons stand out past the chest plate");
                Assert.Greater(oni.ShoulderHalfWidth, oni.Radius, "and past the capsule");
                Assert.GreaterOrEqual(oni.ShoulderFront, 0f, "the plates straddle the axis");
                Assert.GreaterOrEqual(oni.ShoulderBack, 0f);
            }
        }

        [Test]
        public void TheWidestBlockSetsTheClearanceWidth()
        {
            BodySpec oni = BodySpec.Oni();
            Assert.AreEqual(oni.ShoulderHalfWidth, oni.ClearanceRadius(1.2f, 2.5f), 1e-5f, "a lintel at 1.2 m meets both blocks standing: the wider shoulders count");
            Assert.AreEqual(oni.LegHalfWidth, oni.ClearanceRadius(0f, 0.7f), 1e-5f, "standing, a block to 0.7 m meets the lower body (from 0.35 m) but is under the chest block and shoulders (from 1.10 m and 1.69 m)");
            Assert.AreEqual(oni.LegHalfWidth, oni.ClearanceRadius(0f, 0.7f, true), 1e-5f, "crouched it reaches the lower body and the chest block (from 1.10 x 0.5 = 0.55 m, half width 0.40 m, inside the capsule) but not the shoulders (from 0.85 m)");
            Assert.AreEqual(oni.LegHalfWidth, oni.ClearanceRadius(0f, 1.2f), 1e-5f, "a 1.2 m crate meets the standing lower body (0.35-1.13 m, wider than the capsule) and the chest block (inside the capsule) but passes under the standing shoulders (from 1.69 m)");
            Assert.AreEqual(oni.ShoulderHalfWidth, oni.ClearanceRadius(0f, 1.2f, true), 1e-5f, "the same crate reaches the crouched shoulders (from 0.85 m)");
            Assert.AreEqual(oni.Radius, oni.ClearanceRadius(0f, 0.3f), 1e-5f, "a low block at the feet meets none (the lower body starts at 0.35 m)");
            Assert.AreEqual(oni.LegHalfWidth, oni.ClearanceRadius(0f, 0.3f, true), 1e-5f, "crouched, the lower body is down at 0.175-0.57 m and a block to 0.3 m meets it");
            Assert.AreEqual(oni.ShoulderHalfWidth, oni.ClearanceRadius(1.7f, 1.8f), 1e-5f, "a block at shoulder height meets the shoulders");
            Assert.AreEqual(oni.Radius, oni.ClearanceRadius(1.7f, 1.8f, true), 1e-5f, "crouched the shoulders are down at 0.85-0.92 m, the block is over them");
            Assert.AreEqual(BodySpec.Stalker().Radius, BodySpec.Stalker().ClearanceRadius(0f, 2.5f), 1e-5f, "no blocks outside the capsule");
        }

        [Test]
        public void OnlyTheHeavyOnisPushDoorsWithTheirHandsAndTheHandsStandAheadOfTheBodyBlocks()
        {
            Assert.IsFalse(BodySpec.Player().PushesDoorsWithHands);
            Assert.IsFalse(BodySpec.Stalker().PushesDoorsWithHands, "no push clip for the Stalker");
            foreach (BodySpec oni in new[] { BodySpec.Oni(), BodySpec.Breaker() })
            {
                Assert.IsTrue(oni.PushesDoorsWithHands);
                float front = PushHands.DoorFront(oni);
                Assert.Greater(front, oni.ArmourFront, "the hands meet a door before the chest plate does");
                Assert.Greater(front, oni.ShoulderFront);
                Assert.Greater(front, oni.LegFront);
                Assert.Less(2f * oni.Radius, 1.8f, "and are narrower than the doorway");
            }
        }

        [Test]
        public void BodySpecsMatchTheirModels()
        {
            Matches("Player", BodySpec.Player(), AssetDatabase.LoadAssetAtPath<GameObject>(BodyMeasure.SurvivorPath), 1f);
            foreach (OniArchetypeDefinition definition in OniArchetypeCatalog.All)
            {
                OniLook look = OniLooks.For(definition.Id);
                Matches(definition.Id.ToString(), definition.Body(),
                    AssetDatabase.LoadAssetAtPath<GameObject>(BodyMeasure.PathFor(look.Prefab)), look.Scale);
            }
        }

        private static void MatchesParts(string name, PartRadii table, string path)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(model, name + " model");
            PartRadii measured = BodyMeasure.MeasureParts(model);
            const float tolerance = 0.01f;
            Assert.AreEqual(measured.Head, table.Head, tolerance, name + " Head");
            Assert.AreEqual(measured.HeadLength, table.HeadLength, tolerance, name + " HeadLength");
            Assert.AreEqual(measured.Torso, table.Torso, tolerance, name + " Torso");
            Assert.AreEqual(measured.UpperArm, table.UpperArm, tolerance, name + " UpperArm");
            Assert.AreEqual(measured.LowerArm, table.LowerArm, tolerance, name + " LowerArm");
            Assert.AreEqual(measured.Hand, table.Hand, tolerance, name + " Hand");
            Assert.AreEqual(measured.UpperLeg, table.UpperLeg, tolerance, name + " UpperLeg");
            Assert.AreEqual(measured.LowerLeg, table.LowerLeg, tolerance, name + " LowerLeg");
            Assert.AreEqual(measured.Foot, table.Foot, tolerance, name + " Foot");
        }

        [Test]
        public void PartRadiiMatchTheirModels()
        {
            MatchesParts("Survivor", PartRadii.Survivor, BodyMeasure.SurvivorPath);
            MatchesParts("HeavyOni", PartRadii.HeavyOni, BodyMeasure.HeavyOniPath);
            MatchesParts("StalkerOni", PartRadii.StalkerOni, BodyMeasure.StalkerOniPath);
        }

        [Test]
        public void MeasuringIsRepeatable()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(BodyMeasure.SurvivorPath);
            BodyMeasurement a = BodyMeasure.Measure(model, 1f);
            BodyMeasurement b = BodyMeasure.Measure(model, 1f);
            Assert.AreEqual(a.TorsoHalfDepth, b.TorsoHalfDepth, 1e-5f);
            Assert.AreEqual(a.ArmReach, b.ArmReach, 1e-5f);
            Assert.AreEqual(a.ShoulderHeight, b.ShoulderHeight, 1e-5f);
            Assert.AreEqual(a.ArmourFront, b.ArmourFront, 1e-5f);
            Assert.AreEqual(a.ArmourBack, b.ArmourBack, 1e-5f);
            Assert.AreEqual(a.ArmourHalfWidth, b.ArmourHalfWidth, 1e-5f);
        }
    }
}

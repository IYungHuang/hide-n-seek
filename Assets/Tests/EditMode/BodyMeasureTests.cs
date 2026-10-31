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
        }
    }
}

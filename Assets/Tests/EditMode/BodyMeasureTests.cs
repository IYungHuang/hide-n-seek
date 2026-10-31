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

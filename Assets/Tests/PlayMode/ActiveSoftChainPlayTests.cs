using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class ActiveSoftChainPlayTests
    {
        [UnityTest]
        public IEnumerator StandaloneWhipAndTentacleOperateInEmptySceneWithoutCharacters()
        {
            Scene temp = SceneManager.CreateScene("SoftObjectsPlayTest");
            SceneManager.SetActiveScene(temp);
            Time.captureFramerate = 60;

            var root = new GameObject("SoftTestRoot");
            ActiveSoftChain whip = ActiveSoftChain.Spawn(
                "SoftObjects/Whip", "SoftObjects/Mat_Whip", root.transform, SoftMaterialKind.RubberWhip,
                new Vector3(-1f, 1.5f, 0f));
            ActiveSoftChain tentacle = ActiveSoftChain.Spawn(
                "SoftObjects/Tentacle", "SoftObjects/Mat_Tentacle", root.transform, SoftMaterialKind.Leather,
                new Vector3(1f, 0.5f, 0f), Quaternion.Euler(-75f, 0f, 0f));

            Assert.NotNull(whip);
            Assert.NotNull(tentacle);
            Assert.AreEqual(11, whip.NodeCount);
            Assert.AreEqual(11, tentacle.NodeCount);

            whip.SetFloorY(0f);
            tentacle.SetFloorY(0f);
            yield return null;

            // Whip crack test
            whip.TriggerWhipCrack(Vector3.forward, Vector3.up, 0.60f, 0.45f);
            for (int f = 0; f < 40; f++)
            {
                yield return null;
            }
            Assert.Greater(whip.Solver.PeakTipSpeed, 6f, "whip crack accelerates tip in LateUpdate");

            // Tentacle slither & reach test
            Vector3 target = new Vector3(1.45f, 1.65f, 0.65f);
            tentacle.SetReachTarget(target, 0.90f);
            for (int f = 0; f < 45; f++)
            {
                yield return null;
            }

            float dist = Vector3.Distance(tentacle.TipWorldPosition, target);
            Assert.Less(dist, 0.15f, $"tentacle tip reached target in PlayMode (dist={dist:F3}m)");

            tentacle.SetReachTarget(null);
            tentacle.SetTentacleSlither(true, 0.18f, 3.0f);
            Vector3 pA = tentacle.TipWorldPosition;
            for (int f = 0; f < 10; f++)
            {
                yield return null;
            }
            Vector3 pB = tentacle.TipWorldPosition;
            Assert.Greater(Vector3.Distance(pA, pB), 0.05f, "tentacle slithers continuously");

            whip.SnapToRest();
            Object.Destroy(root);
            Time.captureFramerate = 0;
        }

        [UnityTest]
        public IEnumerator StandaloneTatteredCloakAndArmourWaistclothRespondDistinctlyByMaterial()
        {
            Time.captureFramerate = 60;
            var root = new GameObject("StandaloneClothTestRoot");

            var cloakAnchor = new GameObject("TatteredCloakAnchor");
            cloakAnchor.transform.SetParent(root.transform, false);
            cloakAnchor.transform.position = new Vector3(-0.7f, 1.5f, 0f);
            SpringBoneGroup cloak = SpringBoneGroup.SpawnStandalone(
                "SoftObjects/TatteredCloak",
                "SoftObjects/Mat_TatteredCloak",
                cloakAnchor.transform,
                SoftMaterialKind.ThinCloth);

            var waistAnchor = new GameObject("ArmourWaistclothAnchor");
            waistAnchor.transform.SetParent(root.transform, false);
            waistAnchor.transform.position = new Vector3(0.7f, 1.5f, 0f);
            SpringBoneGroup waist = SpringBoneGroup.SpawnStandalone(
                "SoftObjects/ArmourWaistcloth",
                "SoftObjects/Mat_ArmourWaistcloth",
                waistAnchor.transform,
                SoftMaterialKind.Leather);

            Assert.That(cloak, Is.Not.Null);
            Assert.That(waist, Is.Not.Null);
            Assert.That(cloak.ChainCount, Is.EqualTo(3));
            Assert.That(waist.ChainCount, Is.EqualTo(3));
            Assert.That(cloak.ActiveMaterial.Kind, Is.EqualTo(SoftMaterialKind.ThinCloth));
            Assert.That(waist.ActiveMaterial.Kind, Is.EqualTo(SoftMaterialKind.Leather));

            // Apply identical lateral wind impulse and measure tip deflection
            Vector3 wind = new Vector3(0f, 0f, -14f);
            cloak.SetExternalWind(wind);
            waist.SetExternalWind(wind);

            for (int i = 0; i < 20; i++)
            {
                yield return null;
            }

            float cloakDeflection = Mathf.Abs(FindTipZ(cloak) - cloakAnchor.transform.position.z);
            float waistDeflection = Mathf.Abs(FindTipZ(waist) - waistAnchor.transform.position.z);
            Assert.That(cloakDeflection, Is.GreaterThan(waistDeflection),
                $"ThinCloth ({cloakDeflection:F3}m) should deflect further under wind than Leather ({waistDeflection:F3}m).");

            Object.Destroy(root);
            Time.captureFramerate = 0;
        }

        private static float FindTipZ(SpringBoneGroup group)
        {
            foreach (Transform t in group.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Cape_C_4")
                {
                    return t.position.z;
                }
            }
            Assert.Fail("Cape_C_4 not found");
            return 0f;
        }
    }
}

using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class SoftTentacleClusterPlayTests
    {
        [UnityTest]
        public IEnumerator ClusterController_ReachesAndStrikesWhenTargetApproaches_ReturnsToSlitherWhenRetreats()
        {
            Time.captureFramerate = 60;

            var rigRoot = new GameObject("TentacleClusterRig");
            var upperChest = new GameObject("UpperChest");
            upperChest.transform.SetParent(rigRoot.transform, false);
            upperChest.transform.localPosition = new Vector3(0f, 1.45f, 0f);

            var rig = rigRoot.AddComponent<SoftAttachmentRig>();
            rig.MountTentacleFan(SoftSocketBone.UpperChest, 6, new Vector3(0f, 0f, -0.15f));

            var targetObj = new GameObject("TargetOrb");
            targetObj.transform.position = new Vector3(-0.9f, 1.45f, -1.2f);

            var controller = rigRoot.AddComponent<SoftTentacleClusterController>();
            controller.Target = targetObj.transform;
            controller.BindFromRig(rig);

            for (int i = 0; i < 90; i++)
            {
                yield return null;
            }

            Assert.That(controller.Logic.TotalStrikesTriggered, Is.GreaterThanOrEqualTo(1));

            int reachCount = 0;
            int slitherCount = 0;
            for (int i = 0; i < controller.BoundChains.Count; i++)
            {
                ActiveSoftMode mode = controller.BoundChains[i].Solver.Mode;
                if (mode == ActiveSoftMode.TentacleReach)
                {
                    reachCount++;
                }
                else if (mode == ActiveSoftMode.TentacleSlither)
                {
                    slitherCount++;
                }
            }

            Assert.That(reachCount, Is.GreaterThanOrEqualTo(1), "Closest tentacles should reach toward the target.");
            Assert.That(slitherCount, Is.GreaterThanOrEqualTo(2), "Farther tentacles should remain in slither.");

            // Retreat target far outside ReachRangeMeters
            targetObj.transform.position = new Vector3(0f, 1.45f, -10f);
            for (int i = 0; i < 60; i++)
            {
                yield return null;
            }

            for (int i = 0; i < controller.BoundChains.Count; i++)
            {
                Assert.That(
                    controller.BoundChains[i].Solver.Mode,
                    Is.EqualTo(ActiveSoftMode.TentacleSlither),
                    $"Chain {i} should return to TentacleSlither after target retreats.");
            }

            rig.UnmountAll();
            Object.Destroy(targetObj);
            Object.Destroy(rigRoot);
            Time.captureFramerate = 0;
        }
    }
}

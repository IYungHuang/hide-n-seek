using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class SoftObstaclePlayTests
    {
        [UnityTest]
        public IEnumerator ActiveSoftChain_AutoCollidesWithSoftObstacleWallAndHostBody()
        {
            Time.captureFramerate = 60;

            var rigRoot = new GameObject("ObstacleTestRig");
            var upperChest = new GameObject("UpperChest");
            upperChest.transform.SetParent(rigRoot.transform, false);
            upperChest.transform.localPosition = new Vector3(0f, 1.45f, 0f);

            var rig = rigRoot.AddComponent<SoftAttachmentRig>();
            rig.MountTentacleFan(SoftSocketBone.UpperChest, 4, new Vector3(0f, 0f, -0.12f));

            // Add a SoftObstacleCollider wall directly behind the rig (front +Z face at z = -0.40)
            var wallObj = new GameObject("BackWallObstacle");
            wallObj.transform.position = new Vector3(0f, 1.25f, -0.55f);
            wallObj.transform.localScale = new Vector3(4.0f, 2.5f, 0.30f);
            wallObj.AddComponent<BoxCollider>();
            wallObj.AddComponent<SoftObstacleCollider>();

            // Blow wind toward the wall (-Z)
            var windObj = new GameObject("BackWind");
            var wind = windObj.AddComponent<SoftWindZone>();
            wind.Direction = new Vector3(0f, 0f, -1f);
            wind.BaseStrength = 12f;
            wind.GustStrength = 0f;
            wind.TurbulenceStrength = 0f;

            for (int i = 0; i < 45; i++)
            {
                yield return null;
            }

            Assert.That(rig.MountedChains.Count, Is.EqualTo(4));
            for (int c = 0; c < rig.MountedChains.Count; c++)
            {
                ActiveSoftChain chain = rig.MountedChains[c];
                for (int n = 1; n < chain.NodeCount; n++)
                {
                    Vector3 pos = chain.GetNodeWorldPosition(n);
                    Assert.That(pos.z, Is.GreaterThanOrEqualTo(-0.43f), $"Chain {c} node {n} penetrated wall at z={pos.z:F3}");
                }
            }

            rig.UnmountAll();
            Object.Destroy(windObj);
            Object.Destroy(wallObj);
            Object.Destroy(rigRoot);
            Time.captureFramerate = 0;
        }
    }
}

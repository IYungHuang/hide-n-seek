using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class SoftWindAndAudioPlayTests
    {
        [UnityTest]
        public IEnumerator SoftWindZoneDrivesStandaloneClothAndChain()
        {
            Time.captureFramerate = 60;
            var root = new GameObject("WindTestRoot");

            var windObj = new GameObject("TestWindZone");
            windObj.transform.SetParent(root.transform, false);
            var wind = windObj.AddComponent<SoftWindZone>();
            wind.Direction = new Vector3(0f, 0f, -1f);
            wind.BaseStrength = 14f;
            wind.GustStrength = 4f;
            wind.TurbulenceStrength = 1.5f;
            wind.Radius = 0f;

            var cloakAnchor = new GameObject("CloakAnchor");
            cloakAnchor.transform.SetParent(root.transform, false);
            cloakAnchor.transform.position = new Vector3(-0.7f, 1.5f, 0f);
            SpringBoneGroup cloak = SpringBoneGroup.SpawnStandalone(
                "SoftObjects/TatteredCloak",
                "SoftObjects/Mat_TatteredCloak",
                cloakAnchor.transform,
                SoftMaterialKind.ThinCloth);

            var chainAnchor = new GameObject("ChainAnchor");
            chainAnchor.transform.SetParent(root.transform, false);
            chainAnchor.transform.position = new Vector3(0.7f, 1.5f, 0f);
            ActiveSoftChain chain = ActiveSoftChain.Spawn(
                "SoftObjects/MetalChain",
                "SoftObjects/Mat_MetalChain",
                chainAnchor.transform,
                SoftMaterialKind.MetalChain);
            chain.SetFloorY(0f);

            for (int i = 0; i < 24; i++)
            {
                yield return null;
            }

            float cloakDeflect = Mathf.Abs(cloak.GetNodeWorldPosition(1, 4).z - cloakAnchor.transform.position.z);
            float chainDeflect = Mathf.Abs(chain.TipWorldPosition.z - chainAnchor.transform.position.z);
            Assert.That(cloakDeflect, Is.GreaterThan(0.15f), "Global SoftWindZone should billow ThinCloth.");
            Assert.That(chainDeflect, Is.GreaterThan(0.02f), "Global SoftWindZone should slightly sway heavy MetalChain.");
            Assert.That(cloakDeflect, Is.GreaterThan(chainDeflect), "ThinCloth should billow further than heavy MetalChain.");

            Object.Destroy(root);
            Time.captureFramerate = 0;
        }

        [UnityTest]
        public IEnumerator SoftBodyAudioTriggersDistinctFoleyForWhipCrackAndMetalChainFloorContact()
        {
            Time.captureFramerate = 60;
            var root = new GameObject("AudioTestRoot");

            var whipAnchor = new GameObject("WhipAnchor");
            whipAnchor.transform.SetParent(root.transform, false);
            whipAnchor.transform.position = new Vector3(-1.0f, 1.5f, 0f);
            ActiveSoftChain whip = ActiveSoftChain.Spawn(
                "SoftObjects/Whip",
                "SoftObjects/Mat_Whip",
                whipAnchor.transform,
                SoftMaterialKind.RubberWhip);
            var whipAudio = whip.gameObject.AddComponent<SoftBodyAudio>();
            whip.TriggerWhipCrack(Vector3.forward, Vector3.up, 0.65f, 0.45f);

            var chainAnchor = new GameObject("ChainAnchor");
            chainAnchor.transform.SetParent(root.transform, false);
            chainAnchor.transform.position = new Vector3(1.0f, 1.45f, 0f);
            ActiveSoftChain chain = ActiveSoftChain.Spawn(
                "SoftObjects/MetalChain",
                "SoftObjects/Mat_MetalChain",
                chainAnchor.transform,
                SoftMaterialKind.MetalChain);
            chain.SetFloorY(0f);
            var chainAudio = chain.gameObject.AddComponent<SoftBodyAudio>();

            for (int i = 0; i < 45; i++)
            {
                // Lower chain at ~0.9 m/s (< 2.2 SpeedThreshold, >= 0.6 ImpactThreshold) onto floorY=0
                float y = Mathf.Lerp(1.45f, 0.85f, Mathf.Clamp01(i / 40f));
                chainAnchor.transform.position = new Vector3(1.0f, y, 0f);
                yield return null;
            }

            Assert.That(whipAudio.TriggerCount, Is.GreaterThanOrEqualTo(1), "WhipCrack should trigger foley audio.");
            Assert.That(whipAudio.LastTrigger.Kind, Is.EqualTo(SoftAcousticKind.WhipCrack));

            Assert.That(chainAudio.TriggerCount, Is.GreaterThanOrEqualTo(1), "MetalChain floor contact should trigger foley audio.");
            Assert.That(chainAudio.LastTrigger.Kind, Is.EqualTo(SoftAcousticKind.MetalClank));
            Assert.That(chainAudio.LastTrigger.IsImpact, Is.True);

            Object.Destroy(root);
            Time.captureFramerate = 0;
        }
    }
}

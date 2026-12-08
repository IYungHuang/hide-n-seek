using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    public class SoftAttachmentRigPlayTests
    {
        [UnityTest]
        public IEnumerator MountsProfileEntriesToTargetBonesAndUnmountsCleanly()
        {
            Time.captureFramerate = 60;

            var rigRoot = new GameObject("DummyRigRoot");
            var chest = new GameObject("Chest");
            chest.transform.SetParent(rigRoot.transform, false);
            chest.transform.localPosition = new Vector3(0f, 1.35f, 0f);

            var rightHand = new GameObject("RightHand");
            rightHand.transform.SetParent(rigRoot.transform, false);
            rightHand.transform.localPosition = new Vector3(0.45f, 1.0f, 0f);

            var rig = rigRoot.AddComponent<SoftAttachmentRig>();
            Assert.That(rig.AutoApplyOnStart, Is.False);

            var profile = ScriptableObject.CreateInstance<SoftAttachmentProfile>();
            profile.Entries.Add(new SoftAttachmentEntry
            {
                ObjectId = SoftObjectId.TatteredCloak,
                SocketBone = SoftSocketBone.Chest,
                LocalPosition = new Vector3(0f, 0.05f, -0.15f),
                LocalEulerAngles = Vector3.zero,
                LocalScale = new Vector3(1.1f, 1.1f, 1.1f),
                OverrideMaterial = true,
                MaterialOverride = SoftMaterialKind.HeavyCanvas
            });
            profile.Entries.Add(new SoftAttachmentEntry
            {
                ObjectId = SoftObjectId.MetalChain,
                SocketBone = SoftSocketBone.RightHand,
                LocalPosition = new Vector3(0f, -0.02f, 0f),
                LocalEulerAngles = Vector3.zero,
                LocalScale = Vector3.one,
                OverrideMaterial = false
            });

            yield return null;
            Assert.That(rig.MountedObjects.Count, Is.EqualTo(0), "AutoApplyOnStart=false should leave rig unmounted.");

            rig.ApplyProfile(profile);
            Assert.That(rig.MountedObjects.Count, Is.EqualTo(2));

            GameObject cloakObj = rig.MountedObjects[0];
            GameObject chainObj = rig.MountedObjects[1];
            Assert.That(cloakObj.transform.parent, Is.EqualTo(chest.transform));
            Assert.That(chainObj.transform.parent, Is.EqualTo(rightHand.transform));
            Assert.That(Vector3.Distance(cloakObj.transform.localScale, new Vector3(1.1f, 1.1f, 1.1f)), Is.LessThan(1e-4f));

            var clothComp = cloakObj.GetComponent<SpringBoneGroup>();
            var chainComp = chainObj.GetComponent<ActiveSoftChain>();
            Assert.That(clothComp, Is.Not.Null);
            Assert.That(chainComp, Is.Not.Null);
            Assert.That(clothComp.ActiveMaterial.Kind, Is.EqualTo(SoftMaterialKind.HeavyCanvas));
            Assert.That(chainComp.ActiveMaterial.Kind, Is.EqualTo(SoftMaterialKind.MetalChain));

            rig.SetFloorY(0f);
            rig.SetGlobalWind(new Vector3(4f, 0f, -6f));
            for (int i = 0; i < 6; i++)
            {
                yield return null;
            }

            rig.UnmountAll();
            yield return null;

            Assert.That(rig.MountedObjects.Count, Is.EqualTo(0));
            Assert.That(cloakObj == null, Is.True);
            Assert.That(chainObj == null, Is.True);

            Object.Destroy(profile);
            Object.Destroy(rigRoot);
            Time.captureFramerate = 0;
        }

        [UnityTest]
        public IEnumerator PhysicsMaterialOverrideAssetAppliesCustomSpecToMountedObjects()
        {
            Time.captureFramerate = 60;

            var rigRoot = new GameObject("OverrideRigRoot");
            var chest = new GameObject("Chest");
            chest.transform.SetParent(rigRoot.transform, false);
            var rightHand = new GameObject("RightHand");
            rightHand.transform.SetParent(rigRoot.transform, false);

            var customClothMat = ScriptableObject.CreateInstance<SoftPhysicsMaterial>();
            customClothMat.BaseKind = SoftMaterialKind.ThinCloth;
            customClothMat.GravityScale = 3.2f;
            customClothMat.RootInertiaFollow = 0.2f;

            var customChainMat = ScriptableObject.CreateInstance<SoftPhysicsMaterial>();
            customChainMat.BaseKind = SoftMaterialKind.MetalChain;
            customChainMat.GravityScale = 4.1f;
            customChainMat.RootInertiaFollow = 0.05f;

            var rig = rigRoot.AddComponent<SoftAttachmentRig>();
            var profile = ScriptableObject.CreateInstance<SoftAttachmentProfile>();
            profile.Entries.Add(new SoftAttachmentEntry
            {
                ObjectId = SoftObjectId.TatteredCloak,
                SocketBone = SoftSocketBone.Chest,
                PhysicsMaterialOverride = customClothMat
            });
            profile.Entries.Add(new SoftAttachmentEntry
            {
                ObjectId = SoftObjectId.MetalChain,
                SocketBone = SoftSocketBone.RightHand,
                PhysicsMaterialOverride = customChainMat
            });

            rig.ApplyProfile(profile);
            yield return null;

            var clothComp = rig.MountedObjects[0].GetComponent<SpringBoneGroup>();
            var chainComp = rig.MountedObjects[1].GetComponent<ActiveSoftChain>();

            Assert.That(clothComp.ActiveMaterial.GravityScale, Is.EqualTo(3.2f).Within(1e-4f));
            Assert.That(clothComp.Solver.Config.GravityScale, Is.EqualTo(3.2f).Within(1e-4f));
            Assert.That(clothComp.Solver.Config.RootInertiaFollow, Is.EqualTo(0.2f).Within(1e-4f));

            Assert.That(chainComp.ActiveMaterial.GravityScale, Is.EqualTo(4.1f).Within(1e-4f));
            Assert.That(chainComp.Solver.Config.GravityScale, Is.EqualTo(4.1f).Within(1e-4f));
            Assert.That(chainComp.Solver.Config.RootInertiaFollow, Is.EqualTo(0.05f).Within(1e-4f));

            rig.UnmountAll();
            Object.Destroy(customClothMat);
            Object.Destroy(customChainMat);
            Object.Destroy(profile);
            Object.Destroy(rigRoot);
            Time.captureFramerate = 0;
        }

        [UnityTest]
        public IEnumerator MountTentacleFan_SpawnsMultipleOutOfPhaseTentaclesAndUnmountsCleanly()
        {
            Time.captureFramerate = 60;

            var rigRoot = new GameObject("TentacleBossRigRoot");
            var upperChest = new GameObject("UpperChest");
            upperChest.transform.SetParent(rigRoot.transform, false);
            upperChest.transform.localPosition = new Vector3(0f, 1.45f, 0f);

            var rig = rigRoot.AddComponent<SoftAttachmentRig>();
            var spawned = rig.MountTentacleFan(SoftSocketBone.UpperChest, 4, new Vector3(0f, 0f, -0.1f));
            Assert.That(spawned.Count, Is.EqualTo(4));
            Assert.That(rig.MountedChains.Count, Is.EqualTo(4));

            for (int i = 0; i < 15; i++)
            {
                yield return null;
            }

            Vector3 tip0 = rig.MountedChains[0].TipWorldPosition;
            Vector3 tip1 = rig.MountedChains[1].TipWorldPosition;
            Assert.That(rig.MountedChains[0].Solver.Mode, Is.EqualTo(ActiveSoftMode.TentacleSlither));
            Assert.That(rig.MountedChains[1].Solver.Mode, Is.EqualTo(ActiveSoftMode.TentacleSlither));
            Assert.That(Vector3.Distance(tip0, tip1), Is.GreaterThan(0.05f));

            rig.UnmountAll();
            yield return null;

            Assert.That(rig.MountedObjects.Count, Is.EqualTo(0));
            Assert.That(rig.MountedChains.Count, Is.EqualTo(0));

            Object.Destroy(rigRoot);
            Time.captureFramerate = 0;
        }

#if UNITY_EDITOR
        [Test]
        public void CharacterPrefabs_HaveNoAutoBoundSoftAttachmentRig()
        {
            string[] paths =
            {
                "Assets/Art/Characters/HeavyOni.prefab",
                "Assets/Art/Characters/StalkerOni.prefab",
                "Assets/Art/Characters/Survivor/Survivor.fbx"
            };

            foreach (string path in paths)
            {
                GameObject asset = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.That(asset, Is.Not.Null, $"Missing character asset at {path}");
                Assert.That(asset.GetComponentInChildren<SoftAttachmentRig>(true), Is.Null, $"{path} must remain unbound by default.");
            }
        }
#endif
    }
}

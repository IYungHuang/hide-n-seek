using System.Collections;
using System.IO;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// Non-destructive try-on studio that previews standalone soft-body attachments on
    /// <c>Survivor</c>, <c>HeavyOni</c>, and a 6-tentacle boss prototype (<c>StalkerOni</c> stand-in)
    /// without modifying any character prefab or enabling auto-binding.
    /// </summary>
    [Explicit("captures non-destructive character try-on studio frames; run by name without -nographics")]
    public class SoftAttachmentTryOnShotsTests
    {
        [TearDown]
        public void TearDown()
        {
            Time.captureFramerate = 0;
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator CaptureTryOnStudioDemo()
        {
            string folder = System.Environment.GetEnvironmentVariable("HIDENSEEK_SHOTS")
                            ?? Path.Combine("/tmp", "tryon_studio_demo", "frames");
            Directory.CreateDirectory(folder);

            Scene temp = SceneManager.CreateScene("SoftAttachmentTryOnStudio");
            SceneManager.SetActiveScene(temp);
            Time.captureFramerate = 30;

            var stage = new GameObject("StudioStage");

            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.SetParent(stage.transform);
            floor.transform.localScale = new Vector3(3f, 1f, 3f);
            floor.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Standard"))
            {
                color = new Color(0.16f, 0.18f, 0.21f)
            };

            var windObj = new GameObject("StudioBreeze");
            windObj.transform.SetParent(stage.transform);
            var wind = windObj.AddComponent<SoftWindZone>();
            wind.Direction = new Vector3(0.35f, 0.05f, -0.93f);
            wind.BaseStrength = 3.5f;
            wind.GustStrength = 2.5f;
            wind.GustFrequency = 0.7f;
            wind.TurbulenceStrength = 1.2f;

            var keyLight = new GameObject("KeyLight").AddComponent<Light>();
            keyLight.transform.SetParent(stage.transform);
            keyLight.type = LightType.Directional;
            keyLight.intensity = 1.35f;
            keyLight.transform.rotation = Quaternion.Euler(38f, 145f, 0f);

            var fillLight = new GameObject("FillLight").AddComponent<Light>();
            fillLight.transform.SetParent(stage.transform);
            fillLight.type = LightType.Directional;
            fillLight.intensity = 0.65f;
            fillLight.color = new Color(0.78f, 0.86f, 1f);
            fillLight.transform.rotation = Quaternion.Euler(22f, -40f, 0f);

            RenderSettings.ambientLight = new Color(0.45f, 0.45f, 0.48f);
            RenderSettings.fog = false;

            var camObj = new GameObject("StudioCam");
            camObj.transform.SetParent(stage.transform);
            var cam = camObj.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.11f, 0.13f, 0.16f);
            cam.fieldOfView = 36f;

            const int width = 960;
            const int height = 540;
            var rt = new RenderTexture(width, height, 24);
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            cam.targetTexture = rt;

            var probe = new GameObject("TryOnLateProbe").AddComponent<TryOnLateProbe>();
            probe.transform.SetParent(stage.transform);

            GameObject activeChar = null;
            Animator activeAnim = null;
            SoftAttachmentRig activeRig = null;
            int currentSegment = -1;
            bool whipTriggered = false;

            try
            {
                const int totalFrames = 360; // 12s @ 30fps (3 x 4s segments)
                for (int frame = 0; frame < totalFrames; frame++)
                {
                    float t = frame / 30f;
                    int seg = frame < 120 ? 0 : (frame < 240 ? 1 : 2);
                    float segT = (frame % 120) / 30f;

                    if (seg != currentSegment)
                    {
                        if (activeRig != null)
                        {
                            activeRig.UnmountAll();
                        }

                        if (activeChar != null)
                        {
                            Object.Destroy(activeChar);
                        }

                        currentSegment = seg;
                        whipTriggered = false;

                        if (seg == 0)
                        {
                            SetupSurvivorSegment(stage.transform, out activeChar, out activeAnim, out activeRig);
                        }
                        else if (seg == 1)
                        {
                            SetupHeavyOniSegment(stage.transform, out activeChar, out activeAnim, out activeRig);
                        }
                        else
                        {
                            SetupBossTentacleSegment(stage.transform, out activeChar, out activeAnim, out activeRig);
                        }
                    }

                    // Drive segment-specific animation & subtle yaw sway
                    if (seg == 0 && activeAnim != null)
                    {
                        float fwdSpeed = segT < 2.0f ? 1.8f : 4.2f;
                        var w = SurvivorLocomotion.Mix(fwdSpeed, 0f);
                        activeAnim.SetFloat("Speed", fwdSpeed);
                        activeAnim.SetFloat(SurvivorLocomotion.WeightIdle, w.Idle);
                        activeAnim.SetFloat(SurvivorLocomotion.WeightWalk, w.Walk);
                        activeAnim.SetFloat(SurvivorLocomotion.WeightRun, w.Run);
                        activeAnim.SetFloat(SurvivorLocomotion.WeightFastRun, w.FastRun);
                        activeAnim.SetFloat(SurvivorLocomotion.WeightWalkBack, w.WalkBack);
                        activeAnim.SetFloat(SurvivorLocomotion.WeightRunBack, w.RunBack);
                        activeAnim.SetFloat(SurvivorLocomotion.WeightSideRight, w.SideRight);
                        activeAnim.SetFloat(SurvivorLocomotion.WeightSideLeft, w.SideLeft);
                        activeAnim.SetFloat(SurvivorLocomotion.LocoRateParam, SurvivorLocomotion.PlaybackRate(fwdSpeed, 0f));
                        activeChar.transform.rotation = Quaternion.Euler(0f, Mathf.Sin(segT * 1.4f) * 14f, 0f);
                    }
                    else if (seg == 1 && activeAnim != null)
                    {
                        if (segT < 2.3f)
                        {
                            HeavyOniCharacterView.SetWeights(activeAnim, OniLocomotion.Mix(0f, OniLocomotion.WalkSpeed));
                            activeAnim.SetFloat("LocoRate", OniLocomotion.PlaybackRate(0f, OniLocomotion.WalkSpeed));
                        }
                        else
                        {
                            if (segT >= 2.3f && segT < 2.36f)
                            {
                                activeAnim.CrossFadeInFixedTime("Roar", 0.15f);
                            }
                        }
                    }
                    else if (seg == 2 && activeAnim != null)
                    {
                        OniLocomotion.Speeds sp = OniLocomotion.Stalker;
                        HeavyOniCharacterView.SetWeights(activeAnim, OniLocomotion.Mix(0f, sp.Walk, sp));
                        activeAnim.SetFloat("LocoRate", OniLocomotion.PlaybackRate(0f, sp.Walk, sp));
                        activeChar.transform.rotation = Quaternion.Euler(0f, Mathf.Sin(segT * 1.2f) * 18f, 0f);

                        if (!whipTriggered && segT >= 1.5f && activeRig != null)
                        {
                            whipTriggered = true;
                            for (int i = 0; i < activeRig.MountedChains.Count; i++)
                            {
                                ActiveSoftChain chain = activeRig.MountedChains[i];
                                if (chain != null && chain.Solver != null && chain.Solver.Mode == ActiveSoftMode.Passive)
                                {
                                    chain.TriggerWhipCrack(activeChar.transform.forward, Vector3.up, 0.75f, 0.45f);
                                }
                            }
                        }
                    }

                    // Orbit camera from 3/4 front -> side -> 3/4 back so front silhouette & back attachments are visible
                    float orbitDeg = Mathf.Lerp(25f, 155f, segT / 4f);
                    float orbitRad = orbitDeg * Mathf.Deg2Rad;
                    float camDist = seg == 0 ? 3.1f : (seg == 1 ? 5.4f : 4.2f);
                    float camHeight = seg == 0 ? 1.35f : (seg == 1 ? 1.85f : 1.55f);
                    float lookHeight = seg == 0 ? 0.95f : (seg == 1 ? 1.15f : 1.15f);

                    cam.transform.position = new Vector3(
                        Mathf.Sin(orbitRad) * camDist,
                        camHeight,
                        Mathf.Cos(orbitRad) * camDist);
                    cam.transform.LookAt(new Vector3(0f, lookHeight, 0f));

                    bool captured = false;
                    int fIdx = frame;
                    probe.Act = () =>
                    {
                        captured = true;
                        cam.Render();
                        RenderTexture.active = rt;
                        tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                        tex.Apply();
                        RenderTexture.active = null;
                        File.WriteAllBytes(Path.Combine(folder, $"frame_{fIdx:D4}.png"), tex.EncodeToPNG());
                    };

                    while (!captured)
                    {
                        yield return null;
                    }
                }
            }
            finally
            {
                if (activeRig != null)
                {
                    activeRig.UnmountAll();
                }

                if (activeChar != null)
                {
                    Object.Destroy(activeChar);
                }

                cam.targetTexture = null;
                Object.Destroy(rt);
                Object.Destroy(tex);
                Object.Destroy(stage);
            }
        }

        private static void SetupSurvivorSegment(
            Transform parent,
            out GameObject character,
            out Animator animator,
            out SoftAttachmentRig rig)
        {
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Characters/Survivor/Survivor.fbx");
            RuntimeAnimatorController ctrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Art/Characters/Survivor/Survivor.controller");
            character = Object.Instantiate(model, Vector3.zero, Quaternion.identity, parent);
            animator = character.GetComponentInChildren<Animator>();
            animator.runtimeAnimatorController = ctrl;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.applyRootMotion = false;

            rig = character.AddComponent<SoftAttachmentRig>();
            Transform upperChest = animator.GetBoneTransform(HumanBodyBones.UpperChest)
                                   ?? animator.GetBoneTransform(HumanBodyBones.Chest);

            // Mount in clean bind pose before Play/Update so the collar stays flush against the shoulder blades.
            Vector3 desiredWorldOrigin = character.transform.position
                                         + character.transform.forward * 0.015f
                                         + Vector3.up * 0.02f;
            Vector3 localPos = upperChest != null
                ? upperChest.InverseTransformPoint(desiredWorldOrigin)
                : Vector3.zero;
            Vector3 localEuler = upperChest != null
                ? (Quaternion.Inverse(upperChest.rotation) * character.transform.rotation).eulerAngles
                : Vector3.zero;

            rig.Mount(new SoftAttachmentEntry
            {
                ObjectId = SoftObjectId.SurvivorCape,
                SocketBone = SoftSocketBone.UpperChest,
                LocalPosition = localPos,
                LocalEulerAngles = localEuler,
                LocalScale = Vector3.one
            });
            rig.SetFloorY(0.02f);

            animator.Play("Locomotion", 0, 0f);
            animator.Update(0f);
        }

        private static void SetupHeavyOniSegment(
            Transform parent,
            out GameObject character,
            out Animator animator,
            out SoftAttachmentRig rig)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Characters/HeavyOni.prefab");
            character = Object.Instantiate(prefab, Vector3.zero, Quaternion.identity, parent);
            animator = character.GetComponentInChildren<Animator>();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.applyRootMotion = false;
            HeavyOniCharacterView.SetWeights(animator, OniLocomotion.Mix(0f, OniLocomotion.WalkSpeed));
            animator.Play("Locomotion", 0, 0f);
            animator.Update(0f);

            rig = character.AddComponent<SoftAttachmentRig>();

            MountCharacterAligned(
                rig, character.transform, animator.GetBoneTransform(HumanBodyBones.UpperChest),
                SoftObjectId.TatteredCloak, SoftSocketBone.UpperChest,
                new Vector3(0f, 0.22f, -0.45f), Quaternion.identity, Vector3.one * 1.45f);

            MountCharacterAligned(
                rig, character.transform, animator.GetBoneTransform(HumanBodyBones.Hips),
                SoftObjectId.ArmourWaistcloth, SoftSocketBone.Hips,
                new Vector3(0f, 0.02f, -0.22f), Quaternion.identity, Vector3.one * 1.2f);

            MountCharacterAligned(
                rig, character.transform, animator.GetBoneTransform(HumanBodyBones.RightHand),
                SoftObjectId.MetalChain, SoftSocketBone.RightHand,
                new Vector3(0f, -0.06f, 0f), Quaternion.identity, Vector3.one * 1.15f);

            rig.SetFloorY(0.02f);
        }

        private static void SetupBossTentacleSegment(
            Transform parent,
            out GameObject character,
            out Animator animator,
            out SoftAttachmentRig rig)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Characters/StalkerOni.prefab");
            character = Object.Instantiate(prefab, Vector3.zero, Quaternion.identity, parent);
            animator = character.GetComponentInChildren<Animator>();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.applyRootMotion = false;
            OniLocomotion.Speeds sp = OniLocomotion.Stalker;
            HeavyOniCharacterView.SetWeights(animator, OniLocomotion.Mix(0f, sp.Walk, sp));
            animator.Play("Locomotion", 0, 0f);
            animator.Update(0f);

            rig = character.AddComponent<SoftAttachmentRig>();

            Transform upperChest = animator.GetBoneTransform(HumanBodyBones.UpperChest)
                                   ?? animator.GetBoneTransform(HumanBodyBones.Chest);

            // Create a temporary character-aligned mount socket under UpperChest so the 6-tentacle fan
            // spreads symmetrically behind the boss regardless of the rig's internal bone roll.
            var fanSocket = new GameObject("BossTentacleMount");
            fanSocket.transform.SetParent(upperChest != null ? upperChest : character.transform, false);
            fanSocket.transform.position = (upperChest != null ? upperChest.position : character.transform.position)
                                           + character.transform.TransformDirection(new Vector3(0f, 0.05f, -0.16f));
            fanSocket.transform.rotation = character.transform.rotation;

            SoftClusterSlot[] slots = SoftAttachmentCatalog.BuildTentacleFanLayout(
                count: 6,
                arcSpanDeg: 145f,
                basePitchDeg: -16f,
                radiusMeters: 0.20f,
                verticalSpreadMeters: 0.16f,
                baseFrequency: 2.3f);

            for (int i = 0; i < slots.Length; i++)
            {
                SoftClusterSlot slot = slots[i];
                Quaternion charRot = Quaternion.Euler(slot.LocalPitchDeg, slot.LocalYawDeg, slot.LocalRollDeg);
                Vector3 charOffset = new Vector3(slot.LocalPosX, slot.LocalPosY, slot.LocalPosZ);

                MountCharacterAligned(
                    rig, character.transform, fanSocket.transform,
                    SoftObjectId.Tentacle, SoftSocketBone.Custom,
                    charOffset, charRot, Vector3.one * (0.95f * slot.Scale),
                    customBoneName: "BossTentacleMount",
                    autoSlither: true,
                    slitherAmp: 0.18f,
                    slitherFreq: slot.SlitherFrequency,
                    slitherPhase: slot.SlitherPhaseOffset);
            }

            MountCharacterAligned(
                rig, character.transform, animator.GetBoneTransform(HumanBodyBones.RightHand),
                SoftObjectId.Whip, SoftSocketBone.RightHand,
                new Vector3(0f, -0.02f, 0f), Quaternion.Euler(70f, 0f, 0f), Vector3.one * 0.9f);

            rig.SetFloorY(0.02f);
        }

        private static void MountCharacterAligned(
            SoftAttachmentRig rig,
            Transform characterRoot,
            Transform socket,
            SoftObjectId objectId,
            SoftSocketBone socketBone,
            Vector3 charSpaceOffset,
            Quaternion charSpaceRotation,
            Vector3 scale,
            string customBoneName = null,
            bool autoSlither = false,
            float slitherAmp = 0.16f,
            float slitherFreq = 2.4f,
            float slitherPhase = 0f)
        {
            Vector3 localPos = socket != null
                ? socket.InverseTransformVector(characterRoot.TransformDirection(charSpaceOffset))
                : charSpaceOffset;
            Vector3 localEuler = socket != null
                ? (Quaternion.Inverse(socket.rotation) * characterRoot.rotation * charSpaceRotation).eulerAngles
                : charSpaceRotation.eulerAngles;

            rig.Mount(new SoftAttachmentEntry
            {
                ObjectId = objectId,
                SocketBone = socketBone,
                CustomBoneName = customBoneName,
                LocalPosition = localPos,
                LocalEulerAngles = localEuler,
                LocalScale = scale,
                AutoSlither = autoSlither,
                SlitherAmplitude = slitherAmp,
                SlitherFrequency = slitherFreq,
                SlitherPhaseOffset = slitherPhase
            });
        }

        [DefaultExecutionOrder(11000)]
        private sealed class TryOnLateProbe : MonoBehaviour
        {
            public System.Action Act;

            private void LateUpdate()
            {
                Act?.Invoke();
                Act = null;
            }
        }
    }
}

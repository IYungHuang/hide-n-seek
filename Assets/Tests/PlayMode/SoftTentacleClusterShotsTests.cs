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
    /// Renders an 8-second 30fps showcase of <see cref="SoftTentacleClusterController"/> on a
    /// 6-tentacle boss prototype (<c>StalkerOni</c> stand-in): idle out-of-phase slither ->
    /// dynamic reach tracking &amp; alternating whip-crack strikes as a glowing orb sweeps behind
    /// the boss -> smooth return to idle slither.
    /// </summary>
    [Explicit("captures multi-tentacle boss cluster behavior demo; run by name without -nographics")]
    public class SoftTentacleClusterShotsTests
    {
        [TearDown]
        public void TearDown()
        {
            Time.captureFramerate = 0;
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator CaptureTentacleClusterBehaviorDemo()
        {
            string folder = System.Environment.GetEnvironmentVariable("HIDENSEEK_SHOTS")
                            ?? Path.Combine("/tmp", "tentacle_cluster_demo", "frames");
            Directory.CreateDirectory(folder);

            Scene temp = SceneManager.CreateScene("TentacleClusterStudio");
            SceneManager.SetActiveScene(temp);
            Time.captureFramerate = 30;

            var stage = new GameObject("StudioStage");

            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.SetParent(stage.transform);
            floor.transform.localScale = new Vector3(3f, 1f, 3f);
            floor.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Standard"))
            {
                color = new Color(0.15f, 0.17f, 0.20f)
            };

            GameObject bossPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Characters/StalkerOni.prefab");
            GameObject boss = Object.Instantiate(bossPrefab, Vector3.zero, Quaternion.identity, stage.transform);
            Animator anim = boss.GetComponentInChildren<Animator>();
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            anim.applyRootMotion = false;
            OniLocomotion.Speeds sp = OniLocomotion.Stalker;
            HeavyOniCharacterView.SetWeights(anim, OniLocomotion.Mix(0f, sp.Walk * 0.5f, sp));
            anim.Play("Locomotion", 0, 0f);
            anim.Update(0f);

            var rig = boss.AddComponent<SoftAttachmentRig>();
            Transform upperChest = anim.GetBoneTransform(HumanBodyBones.UpperChest)
                                   ?? anim.GetBoneTransform(HumanBodyBones.Chest);

            var fanSocket = new GameObject("BossTentacleMount");
            fanSocket.transform.SetParent(upperChest != null ? upperChest : boss.transform, false);
            fanSocket.transform.position = (upperChest != null ? upperChest.position : boss.transform.position)
                                           + boss.transform.TransformDirection(new Vector3(0f, 0.05f, -0.16f));
            fanSocket.transform.rotation = boss.transform.rotation;

            SoftClusterSlot[] slots = SoftAttachmentCatalog.BuildTentacleFanLayout(
                count: 6,
                arcSpanDeg: 145f,
                basePitchDeg: -16f,
                radiusMeters: 0.20f,
                verticalSpreadMeters: 0.16f,
                baseFrequency: 2.3f);

            var freqs = new float[slots.Length];
            var phases = new float[slots.Length];
            for (int i = 0; i < slots.Length; i++)
            {
                SoftClusterSlot slot = slots[i];
                freqs[i] = slot.SlitherFrequency;
                phases[i] = slot.SlitherPhaseOffset;

                Quaternion charRot = Quaternion.Euler(slot.LocalPitchDeg, slot.LocalYawDeg, slot.LocalRollDeg);
                Vector3 charOffset = new Vector3(slot.LocalPosX, slot.LocalPosY, slot.LocalPosZ);

                Vector3 localPos = fanSocket.transform.InverseTransformVector(boss.transform.TransformDirection(charOffset));
                Vector3 localEuler = (Quaternion.Inverse(fanSocket.transform.rotation) * boss.transform.rotation * charRot).eulerAngles;

                rig.Mount(new SoftAttachmentEntry
                {
                    ObjectId = SoftObjectId.Tentacle,
                    SocketBone = SoftSocketBone.Custom,
                    CustomBoneName = "BossTentacleMount",
                    LocalPosition = localPos,
                    LocalEulerAngles = localEuler,
                    LocalScale = Vector3.one * (0.95f * slot.Scale),
                    AutoSlither = true,
                    SlitherAmplitude = 0.18f,
                    SlitherFrequency = slot.SlitherFrequency,
                    SlitherPhaseOffset = slot.SlitherPhaseOffset
                });
            }

            rig.SetFloorY(0.02f);

            GameObject orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            orb.name = "TargetOrb";
            orb.transform.SetParent(stage.transform);
            orb.transform.localScale = Vector3.one * 0.32f;
            var orbMat = new Material(Shader.Find("Standard"))
            {
                color = new Color(0.15f, 0.90f, 1.0f)
            };
            orbMat.EnableKeyword("_EMISSION");
            orbMat.SetColor("_EmissionColor", new Color(0.15f, 0.95f, 1.0f) * 1.4f);
            orb.GetComponent<Renderer>().sharedMaterial = orbMat;

            var controller = boss.AddComponent<SoftTentacleClusterController>();
            controller.Target = orb.transform;
            controller.ReachRangeMeters = 2.6f;
            controller.StrikeRangeMeters = 2.0f;
            controller.MaxSimultaneousReachers = 2;
            controller.StrikeCooldownSeconds = 1.3f;
            controller.ReachStrength = 0.95f;
            controller.TargetWrapRadius = 0.17f;
            controller.BindChains(rig.MountedChains, freqs, phases);

            float hitFlashTimer = 0f;
            controller.OnTentacleStrikeHit += (_, __) => { hitFlashTimer = 0.25f; };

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
            cam.fieldOfView = 40f;

            const int width = 960;
            const int height = 540;
            var rt = new RenderTexture(width, height, 24);
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            cam.targetTexture = rt;

            var probe = new GameObject("ClusterLateProbe").AddComponent<ClusterLateProbe>();
            probe.transform.SetParent(stage.transform);

            try
            {
                const int totalFrames = 240; // 8s @ 30fps
                for (int frame = 0; frame < totalFrames; frame++)
                {
                    float t = frame / 30f;

                    Vector3 orbPos;
                    if (t < 2.0f)
                    {
                        float u = t / 2.0f;
                        orbPos = Vector3.Lerp(
                            new Vector3(-2.8f, 1.5f, -3.5f),
                            new Vector3(-0.90f, 1.45f, -1.05f),
                            Mathf.SmoothStep(0f, 1f, u * u));
                    }
                    else if (t < 4.0f)
                    {
                        // Dwell on left so paired tentacles visibly hook and coil around the orb
                        float u = (t - 2.0f) / 2.0f;
                        orbPos = new Vector3(
                            -0.90f + Mathf.Sin(u * Mathf.PI) * 0.15f,
                            1.45f + Mathf.Sin(u * Mathf.PI * 2f) * 0.08f,
                            -1.05f);
                    }
                    else if (t < 4.5f)
                    {
                        // Sweep across behind boss from left to right
                        float u = (t - 4.0f) / 0.5f;
                        orbPos = Vector3.Lerp(
                            new Vector3(-0.90f, 1.45f, -1.05f),
                            new Vector3(0.90f, 1.48f, -1.05f),
                            Mathf.SmoothStep(0f, 1f, u));
                    }
                    else if (t < 6.5f)
                    {
                        // Dwell on right so opposite tentacles hand off, hook, and coil around the orb
                        float u = (t - 4.5f) / 2.0f;
                        orbPos = new Vector3(
                            0.90f - Mathf.Sin(u * Mathf.PI) * 0.15f,
                            1.48f + Mathf.Sin(u * Mathf.PI * 2f) * 0.08f,
                            -1.05f);
                    }
                    else
                    {
                        float u = (t - 6.5f) / 1.5f;
                        orbPos = Vector3.Lerp(
                            new Vector3(0.90f, 1.48f, -1.05f),
                            new Vector3(2.8f, 1.6f, -3.5f),
                            Mathf.SmoothStep(0f, 1f, u));
                    }

                    orb.transform.position = orbPos;

                    if (hitFlashTimer > 0f)
                    {
                        hitFlashTimer -= 1f / 30f;
                        orbMat.color = new Color(1.0f, 0.25f, 0.15f);
                        orbMat.SetColor("_EmissionColor", new Color(1.0f, 0.35f, 0.15f) * 2.4f);
                    }
                    else
                    {
                        orbMat.color = new Color(0.15f, 0.90f, 1.0f);
                        orbMat.SetColor("_EmissionColor", new Color(0.15f, 0.95f, 1.0f) * 1.4f);
                    }

                    cam.transform.position = new Vector3(0.35f + Mathf.Sin(t * 0.6f) * 0.35f, 2.15f, -4.3f);
                    cam.transform.LookAt(new Vector3(0f, 1.25f, -0.5f));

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
                rig.UnmountAll();
                cam.targetTexture = null;
                Object.Destroy(rt);
                Object.Destroy(tex);
                Object.Destroy(orbMat);
                Object.Destroy(stage);
            }
        }

        [DefaultExecutionOrder(11000)]
        private sealed class ClusterLateProbe : MonoBehaviour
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

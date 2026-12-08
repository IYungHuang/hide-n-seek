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
    /// Renders an 8-second 30fps narrow-corridor collision showcase:
    /// a 6-tentacle + right-hand <c>MetalChain</c> boss prototype (<c>StalkerOni</c> stand-in)
    /// walks past left/right corridor walls and a central pillar, brushing and turning near them
    /// while <see cref="SoftObstacleCollider"/> + host body capsules prevent clipping.
    /// </summary>
    [Explicit("captures narrow corridor soft-body collision demo; run by name without -nographics")]
    public class SoftObstacleCorridorShotsTests
    {
        [TearDown]
        public void TearDown()
        {
            Time.captureFramerate = 0;
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator CaptureCorridorCollisionDemo()
        {
            string folder = System.Environment.GetEnvironmentVariable("HIDENSEEK_SHOTS")
                            ?? Path.Combine("/tmp", "corridor_collision_demo", "frames");
            Directory.CreateDirectory(folder);

            Scene temp = SceneManager.CreateScene("CorridorCollisionStudio");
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

            // Corridor walls (low-cutaway visual height 1.55m so camera sees inside, tall 2.6m collider)
            Material wallMat = new Material(Shader.Find("Standard"))
            {
                color = new Color(0.28f, 0.33f, 0.39f)
            };

            CreateCorridorWall(stage.transform, "LeftWall", new Vector3(-0.92f, 0f, 0.5f), new Vector3(0.20f, 1.45f, 6.0f), 2.6f, wallMat);
            CreateCorridorWall(stage.transform, "RightWall", new Vector3(0.92f, 0f, 0.5f), new Vector3(0.20f, 1.45f, 6.0f), 2.6f, wallMat);

            // Central pillar obstacle
            GameObject pillar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pillar.name = "CorridorPillar";
            pillar.transform.SetParent(stage.transform);
            pillar.transform.position = new Vector3(0.22f, 1.1f, 0.85f);
            pillar.transform.localScale = new Vector3(0.52f, 1.1f, 0.52f);
            pillar.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Standard"))
            {
                color = new Color(0.45f, 0.34f, 0.26f)
            };
            var pillarObs = pillar.AddComponent<SoftObstacleCollider>();
            pillarObs.Shape = SoftObstacleShape.Capsule;

            // Load StalkerOni stand-in (never modified on disk)
            GameObject bossPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Characters/StalkerOni.prefab");
            GameObject boss = Object.Instantiate(bossPrefab, new Vector3(0f, 0f, -1.2f), Quaternion.identity, stage.transform);
            Animator anim = boss.GetComponentInChildren<Animator>();
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            anim.applyRootMotion = false;
            OniLocomotion.Speeds sp = OniLocomotion.Stalker;
            HeavyOniCharacterView.SetWeights(anim, OniLocomotion.Mix(0f, sp.Walk, sp));
            anim.Play("Locomotion", 0, 0f);
            anim.Update(0f);

            var rig = boss.AddComponent<SoftAttachmentRig>();
            rig.EnableBodyColliders = true;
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

            for (int i = 0; i < slots.Length; i++)
            {
                SoftClusterSlot slot = slots[i];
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
                    SlitherAmplitude = 0.22f,
                    SlitherFrequency = slot.SlitherFrequency,
                    SlitherPhaseOffset = slot.SlitherPhaseOffset
                });
            }

            // Also mount MetalChain on RightHand to verify iron chain collision against walls & pillar
            Transform rightHand = anim.GetBoneTransform(HumanBodyBones.RightHand);
            if (rightHand != null)
            {
                rig.Mount(new SoftAttachmentEntry
                {
                    ObjectId = SoftObjectId.MetalChain,
                    SocketBone = SoftSocketBone.RightHand,
                    LocalPosition = rightHand.InverseTransformVector(boss.transform.TransformDirection(new Vector3(0f, -0.04f, 0f))),
                    LocalEulerAngles = (Quaternion.Inverse(rightHand.rotation) * boss.transform.rotation).eulerAngles,
                    LocalScale = Vector3.one
                });
            }

            rig.SetFloorY(0.02f);

            var keyLight = new GameObject("KeyLight").AddComponent<Light>();
            keyLight.transform.SetParent(stage.transform);
            keyLight.type = LightType.Directional;
            keyLight.intensity = 1.35f;
            keyLight.transform.rotation = Quaternion.Euler(45f, 145f, 0f);

            var fillLight = new GameObject("FillLight").AddComponent<Light>();
            fillLight.transform.SetParent(stage.transform);
            fillLight.type = LightType.Directional;
            fillLight.intensity = 0.65f;
            fillLight.color = new Color(0.78f, 0.86f, 1f);
            fillLight.transform.rotation = Quaternion.Euler(25f, -45f, 0f);

            RenderSettings.ambientLight = new Color(0.45f, 0.45f, 0.48f);
            RenderSettings.fog = false;

            var camObj = new GameObject("StudioCam");
            camObj.transform.SetParent(stage.transform);
            var cam = camObj.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.11f, 0.13f, 0.16f);
            cam.fieldOfView = 42f;

            const int width = 960;
            const int height = 540;
            var rt = new RenderTexture(width, height, 24);
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            cam.targetTexture = rt;

            var probe = new GameObject("CorridorLateProbe").AddComponent<CorridorLateProbe>();
            probe.transform.SetParent(stage.transform);

            try
            {
                const int totalFrames = 240; // 8s @ 30fps
                for (int frame = 0; frame < totalFrames; frame++)
                {
                    float t = frame / 30f;

                    // Walk down the corridor, brush past the pillar & right wall, then turn left near the wall
                    float z = Mathf.Lerp(-1.1f, 1.7f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 6.5f)));
                    float x = Mathf.Sin(t * 0.9f) * 0.28f - 0.12f;
                    float yaw = Mathf.Sin(t * 1.15f) * 55f;

                    boss.transform.position = new Vector3(x, 0f, z);
                    boss.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

                    cam.transform.position = new Vector3(0.05f, 3.65f, z - 3.05f);
                    cam.transform.LookAt(new Vector3(0f, 1.15f, z + 0.25f));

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
                Object.Destroy(wallMat);
                Object.Destroy(stage);
            }
        }

        private static void CreateCorridorWall(
            Transform parent,
            string name,
            Vector3 centerBottom,
            Vector3 visualSize,
            float colliderHeight,
            Material mat)
        {
            GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visual.name = name;
            visual.transform.SetParent(parent);
            visual.transform.position = centerBottom + new Vector3(0f, visualSize.y * 0.5f, 0f);
            visual.transform.localScale = visualSize;
            visual.GetComponent<Renderer>().sharedMaterial = mat;

            // Replace default BoxCollider with full-height SoftObstacleCollider
            BoxCollider col = visual.GetComponent<BoxCollider>();
            col.center = new Vector3(0f, (colliderHeight - visualSize.y) * 0.5f / visualSize.y, 0f);
            col.size = new Vector3(1f, colliderHeight / visualSize.y, 1f);
            visual.AddComponent<SoftObstacleCollider>();
        }

        [DefaultExecutionOrder(11000)]
        private sealed class CorridorLateProbe : MonoBehaviour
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

using System.Collections;
using System.IO;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// Renders an 8-second 30fps standalone studio showcase of <c>Whip</c> (left) and <c>Tentacle</c> (right)
    /// with NO character binding, writing frames to <c>HIDENSEEK_SHOTS</c>.
    /// </summary>
    [Explicit("captures standalone whip & tentacle studio frames; run by name without -nographics")]
    public class SoftObjectsShotsTests
    {
        [TearDown]
        public void TearDown()
        {
            Time.captureFramerate = 0;
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator CaptureWhipAndTentacleStudioDemo()
        {
            string folder = System.Environment.GetEnvironmentVariable("HIDENSEEK_SHOTS")
                            ?? Path.Combine("/tmp", "soft_objects_demo", "frames");
            Directory.CreateDirectory(folder);

            Scene temp = SceneManager.CreateScene("SoftObjectsStudio");
            SceneManager.SetActiveScene(temp);
            Time.captureFramerate = 30;

            var stage = new GameObject("StudioStage");

            // Studio floor + pedestals
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.SetParent(stage.transform);
            floor.transform.localScale = new Vector3(2f, 1f, 2f);
            floor.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Standard"))
            {
                color = new Color(0.18f, 0.20f, 0.22f)
            };

            GameObject whipStand = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            whipStand.transform.SetParent(stage.transform);
            whipStand.transform.position = new Vector3(-1.05f, 0.75f, 0f);
            whipStand.transform.localScale = new Vector3(0.08f, 0.75f, 0.08f);

            GameObject tentaclePedestal = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            tentaclePedestal.transform.SetParent(stage.transform);
            tentaclePedestal.transform.position = new Vector3(1.05f, 0.15f, 0f);
            tentaclePedestal.transform.localScale = new Vector3(0.32f, 0.15f, 0.32f);

            // Glowing reach target orb for the tentacle
            GameObject orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            orb.transform.SetParent(stage.transform);
            orb.transform.localScale = Vector3.one * 0.14f;
            var orbMat = new Material(Shader.Find("Standard")) { color = new Color(1f, 0.65f, 0.15f) };
            orbMat.EnableKeyword("_EMISSION");
            orbMat.SetColor("_EmissionColor", new Color(1f, 0.55f, 0.1f) * 1.8f);
            orb.GetComponent<Renderer>().sharedMaterial = orbMat;
            orb.SetActive(false);

            // Lighting
            var keyLight = new GameObject("KeyLight").AddComponent<Light>();
            keyLight.transform.SetParent(stage.transform);
            keyLight.type = LightType.Directional;
            keyLight.intensity = 1.15f;
            keyLight.transform.rotation = Quaternion.Euler(48f, -32f, 0f);

            var fillLight = new GameObject("FillLight").AddComponent<Light>();
            fillLight.transform.SetParent(stage.transform);
            fillLight.type = LightType.Directional;
            fillLight.intensity = 0.45f;
            fillLight.transform.rotation = Quaternion.Euler(20f, 140f, 0f);
            RenderSettings.ambientLight = new Color(0.30f, 0.32f, 0.36f);

            // Spawn standalone Whip (left) & Tentacle (right)
            var whipMount = new GameObject("WhipMount");
            whipMount.transform.SetParent(stage.transform);
            whipMount.transform.position = new Vector3(-1.05f, 1.50f, 0f);
            ActiveSoftChain whip = ActiveSoftChain.Spawn(
                "SoftObjects/Whip", "SoftObjects/Mat_Whip", whipMount.transform, SoftMaterialKind.RubberWhip);
            whip.SetFloorY(0f);

            var tentacleMount = new GameObject("TentacleMount");
            tentacleMount.transform.SetParent(stage.transform);
            tentacleMount.transform.position = new Vector3(1.05f, 0.30f, 0f);
            ActiveSoftChain tentacle = ActiveSoftChain.Spawn(
                "SoftObjects/Tentacle", "SoftObjects/Mat_Tentacle", tentacleMount.transform, SoftMaterialKind.Leather,
                Vector3.zero, Quaternion.Euler(-78f, 0f, 0f));
            tentacle.SetFloorY(0f);
            tentacle.SetTentacleSlither(true, 0.18f, 2.8f, 1.6f);

            var camObj = new GameObject("StudioCam");
            camObj.transform.SetParent(stage.transform);
            Camera cam = camObj.AddComponent<Camera>();
            cam.fieldOfView = 45f;
            cam.backgroundColor = new Color(0.10f, 0.11f, 0.13f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.transform.position = new Vector3(0f, 1.65f, 3.85f);
            cam.transform.LookAt(new Vector3(0f, 0.95f, 0.35f), Vector3.up);

            var probe = new GameObject("StudioProbe").AddComponent<StudioLateProbe>();
            probe.transform.SetParent(stage.transform);

            const int width = 1280;
            const int height = 720;
            var rt = new RenderTexture(width, height, 24);
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            cam.targetTexture = rt;

            try
            {
                const int totalFrames = 240; // 8s @ 30fps
                for (int frame = 0; frame < totalFrames; frame++)
                {
                    if (frame == 20)
                    {
                        whip.TriggerWhipCrack(Vector3.forward, Vector3.up, 0.65f, 0.48f);
                    }
                    else if (frame == 110)
                    {
                        whip.TriggerWhipCrack((Vector3.forward + Vector3.right * 0.45f).normalized, Vector3.up, 0.65f, 0.52f);
                    }

                    if (frame >= 75 && frame < 195)
                    {
                        orb.SetActive(true);
                        float t = (frame - 75) / 120f;
                        float angle = t * Mathf.PI * 1.8f;
                        Vector3 orbPos = new Vector3(1.05f + Mathf.Sin(angle) * 0.55f, 1.35f + Mathf.Cos(angle * 2f) * 0.25f, 0.65f + Mathf.Cos(angle) * 0.35f);
                        orb.transform.position = orbPos;
                        tentacle.SetReachTarget(orbPos, 0.90f);
                    }
                    else
                    {
                        orb.SetActive(false);
                        tentacle.SetReachTarget(null);
                    }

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
                cam.targetTexture = null;
                Object.Destroy(rt);
                Object.Destroy(tex);
                Object.Destroy(stage);
            }
        }

        [DefaultExecutionOrder(11000)]
        private sealed class StudioLateProbe : MonoBehaviour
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

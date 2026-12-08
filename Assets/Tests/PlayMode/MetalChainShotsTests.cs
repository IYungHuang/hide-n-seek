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
    /// Renders a 6-second 30fps standalone studio showcase of <c>MetalChain</c> (swinging,
    /// lowering to drag/pile on the floor, and lifting back up) with NO character binding,
    /// writing frames to <c>HIDENSEEK_SHOTS</c>.
    /// </summary>
    [Explicit("captures standalone metal chain studio frames; run by name without -nographics")]
    public class MetalChainShotsTests
    {
        [TearDown]
        public void TearDown()
        {
            Time.captureFramerate = 0;
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator CaptureMetalChainStudioDemo()
        {
            string folder = System.Environment.GetEnvironmentVariable("HIDENSEEK_SHOTS")
                            ?? Path.Combine("/tmp", "metal_chain_demo", "frames");
            Directory.CreateDirectory(folder);

            Scene temp = SceneManager.CreateScene("MetalChainStudio");
            SceneManager.SetActiveScene(temp);
            Time.captureFramerate = 30;

            var stage = new GameObject("StudioStage");

            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.SetParent(stage.transform);
            floor.transform.localScale = new Vector3(2f, 1f, 2f);
            floor.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Standard"))
            {
                color = new Color(0.18f, 0.20f, 0.22f)
            };

            GameObject shackleMount = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            shackleMount.transform.SetParent(stage.transform);
            shackleMount.transform.localScale = Vector3.one * 0.12f;

            var chainAnchor = new GameObject("MetalChainAnchor");
            chainAnchor.transform.SetParent(stage.transform);
            chainAnchor.transform.position = new Vector3(0f, 1.55f, 0f);
            shackleMount.transform.position = chainAnchor.transform.position;

            ActiveSoftChain chain = ActiveSoftChain.Spawn(
                "SoftObjects/MetalChain",
                "SoftObjects/Mat_MetalChain",
                chainAnchor.transform,
                SoftMaterialKind.MetalChain);
            Assert.That(chain, Is.Not.Null);
            chain.SetFloorY(0.02f);

            var keyLight = new GameObject("KeyLight").AddComponent<Light>();
            keyLight.transform.SetParent(stage.transform);
            keyLight.type = LightType.Directional;
            keyLight.intensity = 1.4f;
            keyLight.transform.rotation = Quaternion.Euler(40f, -30f, 0f);

            var fillLight = new GameObject("FillLight").AddComponent<Light>();
            fillLight.transform.SetParent(stage.transform);
            fillLight.type = LightType.Directional;
            fillLight.intensity = 0.7f;
            fillLight.color = new Color(0.80f, 0.88f, 1f);
            fillLight.transform.rotation = Quaternion.Euler(20f, 145f, 0f);

            var camObj = new GameObject("StudioCam");
            camObj.transform.SetParent(stage.transform);
            var cam = camObj.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.11f, 0.13f, 0.16f);
            cam.transform.position = new Vector3(0.8f, 1.15f, 2.5f);
            cam.transform.LookAt(new Vector3(0f, 0.70f, 0f));

            const int width = 960;
            const int height = 540;
            var rt = new RenderTexture(width, height, 24);
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            cam.targetTexture = rt;

            var probe = new GameObject("LateProbe").AddComponent<StudioLateProbe>();
            probe.transform.SetParent(stage.transform);

            try
            {
                const int totalFrames = 180; // 6s @ 30fps
                for (int frame = 0; frame < totalFrames; frame++)
                {
                    float t = frame / 30f;

                    // 0..1.6s: deliberate heavy carry (0.55 Hz); 1.6..2.2s: abrupt stop & pendulum swing
                    // 2.2..4.4s: lower to floor and drag laterally with heavy friction; 4.4..6.0s: lift & hang plumb
                    float x = 0f;
                    float y = 1.55f;
                    float z = 0f;

                    if (t < 1.6f)
                    {
                        float p = t * 0.55f * Mathf.PI * 2.0f;
                        x = Mathf.Sin(p) * 0.45f;
                        z = Mathf.Cos(p * 0.5f) * 0.12f;
                    }
                    else if (t < 2.2f)
                    {
                        float u = (t - 1.6f) / 0.6f;
                        float startX = Mathf.Sin(1.6f * 0.55f * Mathf.PI * 2.0f) * 0.45f;
                        x = Mathf.Lerp(startX, 0f, Mathf.SmoothStep(0f, 1f, u));
                    }
                    else if (t < 4.4f)
                    {
                        float u = (t - 2.2f) / 2.2f;
                        y = Mathf.Lerp(1.55f, 0.40f, Mathf.Clamp01(u * 2.5f));
                        x = Mathf.Sin(u * Mathf.PI * 1.5f) * 0.55f;
                    }
                    else
                    {
                        float u = (t - 4.4f) / 1.6f;
                        y = Mathf.Lerp(0.40f, 1.55f, Mathf.SmoothStep(0f, 1f, u));
                        x = Mathf.Lerp(-0.55f, 0f, Mathf.SmoothStep(0f, 1f, u));
                    }

                    chainAnchor.transform.position = new Vector3(x, y, z);
                    shackleMount.transform.position = chainAnchor.transform.position;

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

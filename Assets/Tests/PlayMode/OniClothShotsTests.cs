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
    /// Renders a 6-second 30fps standalone studio showcase of <c>TatteredCloak</c> (ThinCloth, left)
    /// vs <c>ArmourWaistcloth</c> (Leather, right) with NO character binding, writing frames to <c>HIDENSEEK_SHOTS</c>.
    /// </summary>
    [Explicit("captures standalone oni cloth studio frames; run by name without -nographics")]
    public class OniClothShotsTests
    {
        [TearDown]
        public void TearDown()
        {
            Time.captureFramerate = 0;
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator CaptureTatteredCloakAndArmourWaistclothStudioDemo()
        {
            string folder = System.Environment.GetEnvironmentVariable("HIDENSEEK_SHOTS")
                            ?? Path.Combine("/tmp", "oni_cloth_demo", "frames");
            Directory.CreateDirectory(folder);

            Scene temp = SceneManager.CreateScene("OniClothStudio");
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

            // Left rack: TatteredCloak (ThinCloth)
            GameObject leftBar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            leftBar.transform.SetParent(stage.transform);
            leftBar.transform.localScale = new Vector3(0.04f, 0.30f, 0.04f);
            leftBar.transform.rotation = Quaternion.Euler(0f, 0f, 90f);

            var leftAnchor = new GameObject("TatteredCloakAnchor");
            leftAnchor.transform.SetParent(stage.transform);
            leftAnchor.transform.position = new Vector3(-0.75f, 1.50f, 0f);
            leftBar.transform.position = leftAnchor.transform.position;

            SpringBoneGroup cloak = SpringBoneGroup.SpawnStandalone(
                "SoftObjects/TatteredCloak",
                "SoftObjects/Mat_TatteredCloak",
                leftAnchor.transform,
                SoftMaterialKind.ThinCloth);

            // Right rack: ArmourWaistcloth (Leather)
            GameObject rightBar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            rightBar.transform.SetParent(stage.transform);
            rightBar.transform.localScale = new Vector3(0.05f, 0.32f, 0.05f);
            rightBar.transform.rotation = Quaternion.Euler(0f, 0f, 90f);

            var rightAnchor = new GameObject("ArmourWaistclothAnchor");
            rightAnchor.transform.SetParent(stage.transform);
            rightAnchor.transform.position = new Vector3(0.75f, 1.40f, 0f);
            rightBar.transform.position = rightAnchor.transform.position;

            SpringBoneGroup waist = SpringBoneGroup.SpawnStandalone(
                "SoftObjects/ArmourWaistcloth",
                "SoftObjects/Mat_ArmourWaistcloth",
                rightAnchor.transform,
                SoftMaterialKind.Leather);

            Assert.That(cloak, Is.Not.Null);
            Assert.That(waist, Is.Not.Null);

            // Studio key & fill lights
            var keyLight = new GameObject("KeyLight").AddComponent<Light>();
            keyLight.transform.SetParent(stage.transform);
            keyLight.type = LightType.Directional;
            keyLight.intensity = 1.3f;
            keyLight.transform.rotation = Quaternion.Euler(40f, -30f, 0f);

            var fillLight = new GameObject("FillLight").AddComponent<Light>();
            fillLight.transform.SetParent(stage.transform);
            fillLight.type = LightType.Directional;
            fillLight.intensity = 0.6f;
            fillLight.color = new Color(0.78f, 0.86f, 1f);
            fillLight.transform.rotation = Quaternion.Euler(20f, 145f, 0f);

            // Camera 3/4 front view
            var camObj = new GameObject("StudioCam");
            camObj.transform.SetParent(stage.transform);
            var cam = camObj.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.11f, 0.13f, 0.16f);
            cam.transform.position = new Vector3(0f, 1.35f, 3.0f);
            cam.transform.LookAt(new Vector3(0f, 0.90f, 0f));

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

                    // 0..2s: lateral sway; 2..4s: wind gust from front-left; 4..6s: spin + settle
                    Vector3 sway = Vector3.zero;
                    float yaw = 0f;
                    Vector3 wind = Vector3.zero;

                    if (t < 2.0f)
                    {
                        float p = t * Mathf.PI * 2f;
                        sway = new Vector3(Mathf.Sin(p) * 0.25f, Mathf.Abs(Mathf.Sin(p * 2f)) * 0.08f, Mathf.Cos(p) * 0.15f);
                    }
                    else if (t < 4.0f)
                    {
                        float gust = Mathf.Sin((t - 2.0f) * Mathf.PI * 0.5f);
                        wind = new Vector3(gust * 6f, 0f, -gust * 12f);
                    }
                    else
                    {
                        yaw = Mathf.Sin((t - 4.0f) * Mathf.PI) * 35f;
                    }

                    leftAnchor.transform.position = new Vector3(-0.75f, 1.50f, 0f) + sway;
                    leftAnchor.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                    leftBar.transform.position = leftAnchor.transform.position;
                    leftBar.transform.rotation = leftAnchor.transform.rotation * Quaternion.Euler(0f, 0f, 90f);

                    rightAnchor.transform.position = new Vector3(0.75f, 1.40f, 0f) + sway;
                    rightAnchor.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                    rightBar.transform.position = rightAnchor.transform.position;
                    rightBar.transform.rotation = rightAnchor.transform.rotation * Quaternion.Euler(0f, 0f, 90f);

                    cloak.SetExternalWind(wind);
                    waist.SetExternalWind(wind);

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

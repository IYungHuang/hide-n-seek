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
    /// Renders an 8-second 30fps audio+video showcase of <see cref="SoftWindZone"/> and all 4
    /// <see cref="SoftBodyAudio"/> foley sounds (<c>ClothFlutter</c>, <c>LeatherCreak</c>,
    /// <c>WhipCrack</c>, <c>MetalClank</c>), writing frames and <c>audio.wav</c> to <c>HIDENSEEK_SHOTS</c>.
    /// </summary>
    [Explicit("captures wind & physics foley audio+video demo; run by name without -nographics")]
    public class SoftWindAndAudioShotsTests
    {
        private const int SampleRate = 44100;
        private const int Fps = 30;
        private const int TotalFrames = 240; // 8s @ 30fps

        [TearDown]
        public void TearDown()
        {
            Time.captureFramerate = 0;
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator CaptureWindAndFoleyAudioDemo()
        {
            string baseDir = System.Environment.GetEnvironmentVariable("HIDENSEEK_SHOTS")
                             ?? Path.Combine("/tmp", "wind_audio_demo");
            string framesDir = Path.Combine(baseDir, "frames");
            Directory.CreateDirectory(framesDir);

            Scene temp = SceneManager.CreateScene("WindAudioStudio");
            SceneManager.SetActiveScene(temp);
            Time.captureFramerate = Fps;

            var stage = new GameObject("StudioStage");

            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.SetParent(stage.transform);
            floor.transform.localScale = new Vector3(3f, 1f, 2f);
            floor.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Standard"))
            {
                color = new Color(0.17f, 0.19f, 0.22f)
            };

            var windZoneObj = new GameObject("StudioWindZone");
            windZoneObj.transform.SetParent(stage.transform);
            var windZone = windZoneObj.AddComponent<SoftWindZone>();
            windZone.Direction = new Vector3(0.45f, 0.08f, -0.9f);
            windZone.BaseStrength = 0f;
            windZone.GustStrength = 0f;
            windZone.TurbulenceStrength = 0f;
            windZone.Radius = 0f;

            // 1) Left: TatteredCloak (ThinCloth -> ClothFlutter)
            var cloakAnchor = new GameObject("CloakAnchor");
            cloakAnchor.transform.SetParent(stage.transform);
            cloakAnchor.transform.position = new Vector3(-1.55f, 1.50f, 0f);
            SpringBoneGroup cloak = SpringBoneGroup.SpawnStandalone(
                "SoftObjects/TatteredCloak",
                "SoftObjects/Mat_TatteredCloak",
                cloakAnchor.transform,
                SoftMaterialKind.ThinCloth);
            var cloakAudio = cloak.gameObject.AddComponent<SoftBodyAudio>();

            // 2) Mid-Left: ArmourWaistcloth (Leather -> LeatherCreak)
            var waistAnchor = new GameObject("WaistAnchor");
            waistAnchor.transform.SetParent(stage.transform);
            waistAnchor.transform.position = new Vector3(-0.55f, 1.42f, 0f);
            SpringBoneGroup waist = SpringBoneGroup.SpawnStandalone(
                "SoftObjects/ArmourWaistcloth",
                "SoftObjects/Mat_ArmourWaistcloth",
                waistAnchor.transform,
                SoftMaterialKind.Leather);
            var waistAudio = waist.gameObject.AddComponent<SoftBodyAudio>();

            // 3) Mid-Right: Whip (RubberWhip -> WhipCrack)
            var whipAnchor = new GameObject("WhipAnchor");
            whipAnchor.transform.SetParent(stage.transform);
            whipAnchor.transform.position = new Vector3(0.55f, 1.45f, 0f);
            ActiveSoftChain whip = ActiveSoftChain.Spawn(
                "SoftObjects/Whip",
                "SoftObjects/Mat_Whip",
                whipAnchor.transform,
                SoftMaterialKind.RubberWhip);
            whip.SetFloorY(0.02f);
            var whipAudio = whip.gameObject.AddComponent<SoftBodyAudio>();

            // 4) Right: MetalChain (MetalChain -> MetalClank)
            var chainAnchor = new GameObject("ChainAnchor");
            chainAnchor.transform.SetParent(stage.transform);
            chainAnchor.transform.position = new Vector3(1.55f, 1.55f, 0f);
            ActiveSoftChain chain = ActiveSoftChain.Spawn(
                "SoftObjects/MetalChain",
                "SoftObjects/Mat_MetalChain",
                chainAnchor.transform,
                SoftMaterialKind.MetalChain);
            chain.SetFloorY(0.02f);
            var chainAudio = chain.gameObject.AddComponent<SoftBodyAudio>();

            var keyLight = new GameObject("KeyLight").AddComponent<Light>();
            keyLight.transform.SetParent(stage.transform);
            keyLight.type = LightType.Directional;
            keyLight.intensity = 1.35f;
            keyLight.transform.rotation = Quaternion.Euler(40f, -25f, 0f);

            var fillLight = new GameObject("FillLight").AddComponent<Light>();
            fillLight.transform.SetParent(stage.transform);
            fillLight.type = LightType.Directional;
            fillLight.intensity = 0.65f;
            fillLight.color = new Color(0.8f, 0.88f, 1f);
            fillLight.transform.rotation = Quaternion.Euler(20f, 145f, 0f);

            var camObj = new GameObject("StudioCam");
            camObj.transform.SetParent(stage.transform);
            var cam = camObj.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.11f, 0.13f, 0.16f);
            cam.transform.position = new Vector3(0f, 1.28f, 3.65f);
            cam.transform.LookAt(new Vector3(0f, 0.85f, 0f));

            const int width = 960;
            const int height = 540;
            var rt = new RenderTexture(width, height, 24);
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            cam.targetTexture = rt;

            var probe = new GameObject("LateProbe").AddComponent<StudioLateProbe>();
            probe.transform.SetParent(stage.transform);

            float[] mixBuffer = new float[SampleRate * 8];
            var audioSources = new[] { cloakAudio, waistAudio, whipAudio, chainAudio };
            var prevCounts = new int[audioSources.Length];

            try
            {
                for (int frame = 0; frame < TotalFrames; frame++)
                {
                    float t = frame / (float)Fps;

                    // Phase A (0.0..2.8s): Sharp wind gust & cloth/leather sway
                    if (t < 2.8f)
                    {
                        float env = Mathf.Sin(Mathf.Clamp01(t / 2.8f) * Mathf.PI);
                        windZone.BaseStrength = 24f * env;
                        windZone.GustStrength = 18f * env;
                        windZone.GustFrequency = 2.4f;
                        windZone.TurbulenceStrength = 6f * env;

                        // Energetic runner/wind sway so both ClothFlutter and LeatherCreak trigger clearly
                        float cSway = Mathf.Sin(t * 10f) * 0.32f * env;
                        cloakAnchor.transform.position = new Vector3(-1.55f + cSway, 1.50f, 0f);

                        if (t >= 1.4f)
                        {
                            float s = Mathf.Sin((t - 1.4f) * 14f) * 0.34f;
                            waistAnchor.transform.position = new Vector3(-0.55f + s, 1.42f, 0f);
                        }
                    }
                    else
                    {
                        windZone.BaseStrength = 0f;
                        windZone.GustStrength = 0f;
                        windZone.TurbulenceStrength = 0f;
                        cloakAnchor.transform.position = new Vector3(-1.55f, 1.50f, 0f);
                        waistAnchor.transform.position = new Vector3(-0.55f, 1.42f, 0f);
                    }

                    // Phase B (2.8..5.2s): Whip cracks at t=3.1s and t=4.2s
                    if (frame == (int)(3.1f * Fps))
                    {
                        whip.TriggerWhipCrack(new Vector3(-0.2f, 0.1f, 1f).normalized, Vector3.up, 0.65f, 0.45f);
                    }
                    else if (frame == (int)(4.2f * Fps))
                    {
                        whip.TriggerWhipCrack(new Vector3(0.2f, 0.15f, 1f).normalized, Vector3.up, 0.60f, 0.48f);
                    }

                    // Phase C (5.2..8.0s): MetalChain drops onto floor, drags, lifts, and drops again
                    if (t >= 5.2f)
                    {
                        float u = t - 5.2f;
                        float cy = 1.55f;
                        float cx = 1.55f;
                        if (u < 0.7f)
                        {
                            cy = Mathf.Lerp(1.55f, 0.70f, u / 0.7f);
                        }
                        else if (u < 1.3f)
                        {
                            cy = 0.70f;
                            cx = 1.55f + Mathf.Sin((u - 0.7f) * 6f) * 0.35f;
                        }
                        else if (u < 1.8f)
                        {
                            cy = Mathf.Lerp(0.70f, 1.55f, (u - 1.3f) / 0.5f);
                        }
                        else if (u < 2.3f)
                        {
                            cy = Mathf.Lerp(1.55f, 0.68f, (u - 1.8f) / 0.5f);
                        }
                        else
                        {
                            cy = 0.68f;
                        }

                        chainAnchor.transform.position = new Vector3(cx, cy, 0f);
                    }

                    bool captured = false;
                    int fIdx = frame;
                    float frameTime = t;
                    probe.Act = () =>
                    {
                        captured = true;

                        for (int a = 0; a < audioSources.Length; a++)
                        {
                            SoftBodyAudio sba = audioSources[a];
                            if (sba.TriggerCount > prevCounts[a])
                            {
                                prevCounts[a] = sba.TriggerCount;
                                MixTrigger(mixBuffer, frameTime, sba.LastTrigger);
                            }
                        }

                        cam.Render();
                        RenderTexture.active = rt;
                        tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                        tex.Apply();
                        RenderTexture.active = null;
                        File.WriteAllBytes(Path.Combine(framesDir, $"frame_{fIdx:D4}.png"), tex.EncodeToPNG());
                    };

                    while (!captured)
                    {
                        yield return null;
                    }
                }

                WriteWav(Path.Combine(baseDir, "audio.wav"), mixBuffer, SampleRate);

                Assert.That(cloakAudio.TriggerCount, Is.GreaterThanOrEqualTo(1), "TatteredCloak should trigger ClothFlutter.");
                Assert.That(waistAudio.TriggerCount, Is.GreaterThanOrEqualTo(1), "ArmourWaistcloth should trigger LeatherCreak.");
                Assert.That(whipAudio.TriggerCount, Is.GreaterThanOrEqualTo(1), "Whip should trigger WhipCrack.");
                Assert.That(chainAudio.TriggerCount, Is.GreaterThanOrEqualTo(1), "MetalChain should trigger MetalClank.");
            }
            finally
            {
                cam.targetTexture = null;
                Object.Destroy(rt);
                Object.Destroy(tex);
                Object.Destroy(stage);
            }
        }

        private static void MixTrigger(float[] mixBuffer, float startTimeSec, SoftAcousticTrigger trigger)
        {
            float[] src = SoftBodyAudio.SynthesizeSamples(trigger.Kind);
            int startSample = Mathf.Clamp((int)(startTimeSec * SampleRate), 0, mixBuffer.Length - 1);
            float pitch = Mathf.Max(0.5f, trigger.Pitch);
            int outLen = Mathf.FloorToInt(src.Length / pitch);

            for (int i = 0; i < outLen; i++)
            {
                int dst = startSample + i;
                if (dst >= mixBuffer.Length)
                {
                    break;
                }

                float srcPos = i * pitch;
                int s0 = Mathf.Min(src.Length - 1, (int)srcPos);
                int s1 = Mathf.Min(src.Length - 1, s0 + 1);
                float frac = srcPos - s0;
                float sample = Mathf.Lerp(src[s0], src[s1], frac);
                mixBuffer[dst] = Mathf.Clamp(mixBuffer[dst] + sample * trigger.Volume, -0.98f, 0.98f);
            }
        }

        private static void WriteWav(string path, float[] samples, int sampleRate)
        {
            using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
            using (var bw = new BinaryWriter(fs))
            {
                int dataBytes = samples.Length * 2;
                bw.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
                bw.Write(36 + dataBytes);
                bw.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
                bw.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
                bw.Write(16);
                bw.Write((short)1); // PCM
                bw.Write((short)1); // Mono
                bw.Write(sampleRate);
                bw.Write(sampleRate * 2);
                bw.Write((short)2);
                bw.Write((short)16);
                bw.Write(System.Text.Encoding.ASCII.GetBytes("data"));
                bw.Write(dataBytes);
                for (int i = 0; i < samples.Length; i++)
                {
                    short s = (short)Mathf.Clamp(Mathf.RoundToInt(samples[i] * 32767f), -32767, 32767);
                    bw.Write(s);
                }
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

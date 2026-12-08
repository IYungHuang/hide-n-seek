using System.Collections;
using System.IO;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// Renders a 14-second 30fps third-person multi-action showcase of <c>SurvivorCape</c> in Unity PlayMode:
    /// Idle/Walk, Standing &amp; Running Jump, Sprint + Hard Brake, Running Slide, Crouch, Strafe + 360 Spin, Lean L/R, and Backward Walk.
    /// </summary>
    [Explicit("captures cape showcase frames; run by name without -nographics")]
    public class SurvivorCapeShotsTests
    {
        private PlayerRig rig;
        private ScriptedPlayerInput input;
        private string folder;

        [TearDown]
        public void TearDown()
        {
            PlayerBodyView.CapeEnabled = false;
            GrayboxBootstrap.PlayerCount = 1;
            Time.captureFramerate = 0;
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator CaptureCapeDemoSequence()
        {
            PlayerBodyView.CapeEnabled = true;
            folder = System.Environment.GetEnvironmentVariable("HIDENSEEK_SHOTS")
                     ?? Path.Combine("/tmp", "survivor_cape_demo", "frames");
            Directory.CreateDirectory(folder);

            GrayboxBootstrap.PlayerCount = 2;
            GrayboxBootstrap.StartDifficulty = DifficultyCatalog.Default;
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;

            foreach (OniController oni in Object.FindObjectsOfType<OniController>())
            {
                oni.enabled = false;
            }

            GameObject sun = new GameObject("DemoSun");
            Light light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 0.85f;
            light.transform.rotation = Quaternion.Euler(50f, 35f, 0f);
            RenderSettings.ambientLight = new Color(0.38f, 0.40f, 0.44f);
            RenderSettings.fog = false;

            rig = GrayboxGame.Instance.Players[0];
            rig.Pressure.SetSafeSeconds(100000f);
            input = new ScriptedPlayerInput();
            rig.Controller.InputSource = input;
            Time.captureFramerate = 30;

            Room room = GrayboxGame.Instance.Map.Nearest(rig.transform.position);
            // Move Player 1 out of the starting room so they never walk into the showcase shot.
            if (GrayboxGame.Instance.Players.Count > 1)
            {
                PlayerRig p2 = GrayboxGame.Instance.Players[1];
                p2.Controller.Teleport(room.Center + Vector3.right * 40f);
            }

            Vector3 across = Vector3.forward;
            Vector3 runwayStart = new Vector3(room.Center.x, rig.transform.position.y, room.Center.z) - across * 2.5f + Vector3.up * 0.05f;
            Vector3 centerSpot = new Vector3(room.Center.x, rig.transform.position.y, room.Center.z) + Vector3.up * 0.05f;

            void ResetTo(Vector3 pos)
            {
                rig.Controller.Teleport(pos);
                rig.transform.rotation = Quaternion.LookRotation(across, Vector3.up);
                Physics.SyncTransforms();
                rig.BodyView.CapeSpringBones?.SnapToRest();
            }

            ResetTo(runwayStart);
            for (int s = 0; s < 12; s++)
            {
                yield return null;
            }

            var camObj = new GameObject("CapeDemoCam");
            Camera cam = camObj.AddComponent<Camera>();
            cam.fieldOfView = 52f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 60f;
            int mask = ~0;
            mask &= ~(1 << GrayboxLayers.MapWall);
            for (int i = 0; i < 2; i++)
            {
                mask &= ~(1 << (GrayboxLayers.SelfBody + i));
                mask &= ~(1 << (GrayboxLayers.SelfHands + i));
            }
            cam.cullingMask = mask;

            var probeObj = new GameObject("DemoLateProbe");
            var probe = probeObj.AddComponent<DemoLateProbe>();

            const int width = 1280;
            const int height = 720;
            var rt = new RenderTexture(width, height, 24);
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            cam.targetTexture = rt;

            Transform hips = rig.BodyView.Hips;
            Vector3 smoothedCamPos = rig.transform.position - across * 1.95f + rig.transform.right * 1.05f + Vector3.up * 1.25f;

            try
            {
                const int totalFrames = 420;
                for (int frame = 0; frame < totalFrames; frame++)
                {
                    bool snapCam = false;
                    input.Current = default;

                    if (frame == 96 || frame == 156)
                    {
                        ResetTo(runwayStart);
                        snapCam = true;
                    }
                    else if (frame == 216 || frame == 270)
                    {
                        ResetTo(centerSpot);
                        snapCam = true;
                    }

                    // 1. 0..44 (0.0-1.5s): Idle + Slow Walk
                    if (frame < 21)
                    {
                        // Idle
                    }
                    else if (frame < 45)
                    {
                        input.Current.MoveY = 1f;
                        input.Current.Walk = true;
                    }
                    // 2. 45..95 (1.5-3.2s): Standing Jump + Running Jump
                    else if (frame < 66)
                    {
                        input.Current.Jump = frame == 48;
                    }
                    else if (frame < 96)
                    {
                        input.Current.MoveY = 1f;
                        input.Current.Sprint = true;
                        input.Current.Jump = frame == 72;
                    }
                    // 3. 96..155 (3.2-5.2s): Full Sprint + Hard Brake & Settle
                    else if (frame < 129)
                    {
                        input.Current.MoveY = 1f;
                        input.Current.Sprint = true;
                    }
                    else if (frame < 156)
                    {
                        // Hard brake
                    }
                    // 4. 156..215 (5.2-7.2s): Sprint -> Running Slide
                    else if (frame < 181)
                    {
                        input.Current.MoveY = 1f;
                        input.Current.Sprint = true;
                    }
                    else if (frame == 181)
                    {
                        input.Current.MoveY = 1f;
                        input.Current.Sprint = true;
                        input.Current.Crouch = true;
                    }
                    else if (frame < 216)
                    {
                        input.Current.MoveY = 1f;
                    }
                    // 5. 216..269 (7.2-9.0s): Crouch Idle + Crouch Walk
                    else if (frame < 236)
                    {
                        if (frame == 217 && rig.Controller.Posture != Posture.Crouch)
                        {
                            input.Current.Crouch = true;
                        }
                    }
                    else if (frame < 270)
                    {
                        input.Current.MoveY = 1f;
                    }
                    // 6. 270..332 (9.0-11.1s): Stand (9 frames) + Strafe L (18f) + Strafe R (18f) + 360 Spin (18f)
                    else if (frame < 279)
                    {
                        if (frame == 271 && rig.Controller.Posture != Posture.Stand)
                        {
                            input.Current.Crouch = true;
                        }
                    }
                    else if (frame < 297)
                    {
                        input.Current.MoveX = -1f;
                    }
                    else if (frame < 315)
                    {
                        input.Current.MoveX = 1f;
                    }
                    else if (frame < 333)
                    {
                        input.Current.LookX = 20f;
                    }
                    // 7. 333..375 (11.1-12.5s): Lean Left + Lean Right
                    else if (frame < 354)
                    {
                        input.Current.LeanLeft = true;
                    }
                    else if (frame < 376)
                    {
                        input.Current.LeanRight = true;
                    }
                    // 8. 376..419 (12.5-14.0s): Backward Walk
                    else
                    {
                        input.Current.MoveY = -1f;
                    }

                    bool captured = false;
                    int fIdx = frame;
                    bool forceSnap = snapCam;
                    probe.Act = () =>
                    {
                        captured = true;
                        Vector3 targetLook = (hips != null ? hips.position : rig.transform.position + Vector3.up * 0.9f) + Vector3.up * 0.12f;
                        Vector3 desiredCamPos = rig.transform.position
                                                - rig.transform.forward * 1.95f
                                                + rig.transform.right * 1.05f
                                                + Vector3.up * 1.25f;
                        smoothedCamPos = forceSnap ? desiredCamPos : Vector3.Lerp(smoothedCamPos, desiredCamPos, 0.22f);
                        cam.transform.position = smoothedCamPos;
                        cam.transform.LookAt(targetLook, Vector3.up);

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
                Object.Destroy(camObj);
                Object.Destroy(probeObj);
                Object.Destroy(sun);
            }
        }

        [DefaultExecutionOrder(11000)]
        private sealed class DemoLateProbe : MonoBehaviour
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

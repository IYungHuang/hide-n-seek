using System.Collections;
using System.IO;
using HideNSeek;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HideNSeek.EditorTools
{
    public static class CaptureOniInGame
    {
        public const string OutPath = "/Users/appgongyong/.gemini/antigravity/brain/1dd0a1ec-cb59-4678-ad42-96470a821577/HeavyOni_InGame_Preview.png";

        public static void Capture()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Graybox.unity");
            GrayboxBootstrap.SkipMenu = true;
            GrayboxBootstrap.PropsEnabled = true;

            // Find bootstrap and start it
            GrayboxBootstrap bootstrap = Object.FindObjectOfType<GrayboxBootstrap>();
            if (bootstrap == null)
            {
                Debug.LogError("No GrayboxBootstrap found!");
                return;
            }

            // Spawn the game
            var method = typeof(GrayboxBootstrap).GetMethod("Build", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (method != null)
            {
                method.Invoke(bootstrap, null);
            }

            OniController oni = Object.FindObjectOfType<OniController>();
            if (oni == null)
            {
                Debug.LogError("No OniController found after build!");
                return;
            }

            // Position a camera in front of the Oni
            GameObject camObj = new GameObject("CaptureCam");
            Camera cam = camObj.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Color;
            cam.backgroundColor = new Color(0.08f, 0.09f, 0.12f);
            cam.fieldOfView = 50f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;
            cam.cullingMask = ~0; // Render everything

            // Stand 5.2m in front of the Oni, framing the entire 2.18m figure from helmet to boots
            Vector3 oniCenter = oni.transform.position + Vector3.up * 1.0f;
            Vector3 camPos = oni.transform.position + oni.transform.forward * 5.2f + Vector3.up * 1.3f;
            cam.transform.position = camPos;
            cam.transform.LookAt(oniCenter);

            // Add lighting
            GameObject lightObj = new GameObject("CaptureLight");
            Light light = lightObj.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.95f, 0.88f);
            light.intensity = 1.3f;
            light.transform.rotation = Quaternion.Euler(35f, 40f, 0f);

            // Render to texture
            int width = 1280;
            int height = 720;
            RenderTexture rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();

            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();

            byte[] bytes = tex.EncodeToPNG();
            File.WriteAllBytes(OutPath, bytes);
            Debug.Log($"[CaptureOniInGame] Saved in-game screenshot to: {OutPath}");

            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(camObj);
            Object.DestroyImmediate(lightObj);
        }
    }
}

using System.IO;
using HideNSeek;
using HideNSeek.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HideNSeek.EditorTools
{
    public static class CaptureDualOniInGame
    {
        public const string StalkerOutPath = "/Users/appgongyong/.gemini/antigravity/brain/1dd0a1ec-cb59-4678-ad42-96470a821577/StalkerOni_InGame_Preview.png";

        public static void Capture()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Graybox.unity");
            GrayboxBootstrap.SkipMenu = true;
            GrayboxBootstrap.PropsEnabled = true;
            GrayboxBootstrap.ArchetypesEnabled = true;

            GrayboxBootstrap bootstrap = Object.FindObjectOfType<GrayboxBootstrap>();
            if (bootstrap == null)
            {
                Debug.LogError("No GrayboxBootstrap found!");
                return;
            }

            var method = typeof(GrayboxBootstrap).GetMethod("Build", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (method != null)
            {
                method.Invoke(bootstrap, null);
            }

            OniController[] onis = Object.FindObjectsOfType<OniController>();
            OniController stalker = null;
            foreach (var oni in onis)
            {
                if (oni.Archetype == OniArchetype.Stalker)
                {
                    stalker = oni;
                    break;
                }
            }

            if (stalker == null && onis.Length > 0)
            {
                stalker = onis[0];
            }

            if (stalker == null)
            {
                Debug.LogError("No Stalker controller found!");
                return;
            }

            GameObject camObj = new GameObject("CaptureCam");
            Camera cam = camObj.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Color;
            cam.backgroundColor = new Color(0.06f, 0.08f, 0.10f);
            cam.fieldOfView = 48f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;
            cam.cullingMask = ~0;

            Vector3 oniCenter = stalker.transform.position + Vector3.up * 0.95f;
            Vector3 camPos = stalker.transform.position + stalker.transform.forward * 3.8f + Vector3.up * 1.15f;
            cam.transform.position = camPos;
            cam.transform.LookAt(oniCenter);

            GameObject lightObj = new GameObject("CaptureLight");
            Light light = lightObj.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(0.95f, 1.0f, 0.95f);
            light.intensity = 1.4f;
            light.transform.rotation = Quaternion.Euler(30f, 45f, 0f);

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
            File.WriteAllBytes(StalkerOutPath, bytes);
            Debug.Log($"[CaptureDualOni] Saved Stalker in-game screenshot to: {StalkerOutPath}");

            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(camObj);
            Object.DestroyImmediate(lightObj);
        }
    }
}

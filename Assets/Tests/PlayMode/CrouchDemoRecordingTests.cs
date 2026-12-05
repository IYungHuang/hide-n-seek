using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// Demo recording of Survivor crouch idle, crouch-walk, crouch-strafe, and lean-peek:
    /// left half is first-person view, right half is a third-person 3/4 side-front camera.
    /// </summary>
    public class CrouchDemoRecordingTests
    {
        public const int Fps = 30;
        private const int W = 640, H = 360;

        private string folder;
        private int frame;
        private PlayerRig rig;
        private PlayerController player;
        private ScriptedPlayerInput scripted;
        private Camera outside;
        private RenderTexture left, right;
        private Texture2D image;
        private Shooter shooter;
        private SkinnedMeshRenderer bodyHead;
        private readonly MaterialPropertyBlock noHole = new MaterialPropertyBlock();

        [TearDown]
        public void TearDown()
        {
            Time.captureFramerate = 0;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (shooter != null) Object.Destroy(shooter.gameObject);
            if (outside != null) Object.Destroy(outside.gameObject);
            if (image != null) Object.Destroy(image);
            left?.Release();
            right?.Release();
        }

        [DefaultExecutionOrder(11000)]
        private sealed class Shooter : MonoBehaviour
        {
            public System.Action Shoot;

            private void LateUpdate()
            {
                System.Action shoot = Shoot;
                Shoot = null;
                shoot?.Invoke();
            }
        }

        private IEnumerator Frame()
        {
            shooter.Shoot = ShootNow;
            yield return null;
        }

        private IEnumerator Hold(float seconds)
        {
            int count = Mathf.RoundToInt(seconds * Fps);
            for (int i = 0; i < count; i++)
            {
                yield return Frame();
            }
        }

        private void ShootNow()
        {
            Camera eyes = rig.Camera;
            bool headWasEnabled = bodyHead != null && bodyHead.enabled;
            if (bodyHead != null)
            {
                bodyHead.enabled = false;
            }

            RenderTexture previous = eyes.targetTexture;
            eyes.targetTexture = left;
            eyes.Render();
            eyes.targetTexture = previous;

            if (bodyHead != null)
            {
                bodyHead.enabled = true;
            }

            if (rig.BodyView != null)
            {
                foreach (SkinnedMeshRenderer skinned in rig.BodyView.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (skinned.name == "Body" || skinned.name == "Body_Arms")
                    {
                        skinned.GetPropertyBlock(noHole);
                        noHole.SetFloat("_EyeClip", 0f);
                        skinned.SetPropertyBlock(noHole);
                    }
                }
            }

            Vector3 p = player.transform.position;
            outside.transform.position = p + player.transform.right * 2.1f + player.transform.forward * 1.5f + Vector3.up * 1.35f;
            outside.transform.LookAt(p + Vector3.up * 0.85f);
            outside.targetTexture = right;
            outside.Render();
            outside.targetTexture = null;

            if (bodyHead != null)
            {
                bodyHead.enabled = headWasEnabled;
            }

            RenderTexture.active = left;
            image.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            RenderTexture.active = right;
            image.ReadPixels(new Rect(0, 0, W, H), W, 0);
            RenderTexture.active = null;
            image.Apply();
            File.WriteAllBytes(Path.Combine(folder, $"frame_{frame++:00000}.jpg"), image.EncodeToJPG(88));
        }

        [UnityTest, Explicit("records crouch & lean demo frames; run by name with graphics"), Timeout(300000)]
        public IEnumerator RecordCrouchDemo()
        {
            folder = "/tmp/crouch_demo_frames";
            Directory.CreateDirectory(folder);
            foreach (string old in Directory.GetFiles(folder, "frame_*.jpg"))
            {
                File.Delete(old);
            }

            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;

            foreach (OniController oni in Object.FindObjectsByType<OniController>(FindObjectsSortMode.None))
            {
                oni.enabled = false;
            }

            rig = Object.FindFirstObjectByType<PlayerRig>();
            Assert.IsNotNull(rig, "PlayerRig found");
            player = rig.Controller;
            Assert.IsNotNull(player, "PlayerController found");
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            scripted = new ScriptedPlayerInput();
            player.InputSource = scripted;

            if (rig.BodyView != null)
            {
                foreach (SkinnedMeshRenderer skinned in rig.BodyView.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (skinned.name == "Body_Head")
                    {
                        bodyHead = skinned;
                        break;
                    }
                }
            }

            outside = new GameObject("DemoCamera").AddComponent<Camera>();
            outside.enabled = false;
            outside.fieldOfView = 55f;
            outside.cullingMask = ~((1 << GrayboxLayers.MapWall) | (1 << GrayboxLayers.FirstViewmodel) | (1 << (GrayboxLayers.FirstViewmodel + 1))
                | (1 << GrayboxLayers.SelfHands) | (1 << (GrayboxLayers.SelfHands + 1)));

            left = new RenderTexture(W, H, 24);
            right = new RenderTexture(W, H, 24);
            image = new Texture2D(W * 2, H, TextureFormat.RGB24, false);
            shooter = new GameObject("DemoShooter").AddComponent<Shooter>();
            frame = 0;
            Time.captureFramerate = Fps;

            // 1. Stand idle
            yield return Hold(0.5f);

            // 2. Crouch idle
            scripted.Current.Crouch = true;
            yield return Hold(1.2f);

            // 3. Crouch walk forward
            scripted.Current.MoveY = 1f;
            yield return Hold(2.0f);

            // 4. Crouch strafe right
            scripted.Current.MoveY = 0f;
            scripted.Current.MoveX = 1f;
            yield return Hold(1.2f);

            // 5. Stop & stand back up
            scripted.Current.MoveX = 0f;
            yield return Hold(0.5f);
            scripted.Current.Crouch = true;
            yield return Hold(0.6f);

            // 6. Lean left & right peek
            scripted.Current.LeanLeft = true;
            yield return Hold(0.6f);
            scripted.Current.LeanLeft = false;
            scripted.Current.LeanRight = true;
            yield return Hold(0.6f);
            scripted.Current.LeanRight = false;
            yield return Hold(0.3f);
        }
    }
}

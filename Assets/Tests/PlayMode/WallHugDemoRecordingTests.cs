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
    /// Demo recording of the Survivor wall-hug mode: left half is first-person view, right half is an external camera
    /// showing full-body shuffle, mirror left/right, and head look.
    /// </summary>
    public class WallHugDemoRecordingTests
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

            outside.transform.LookAt(player.transform.position + Vector3.up * 1.0f);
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

        [UnityTest, Explicit("records wall-hug demo frames; run by name with graphics"), Timeout(300000)]
        public IEnumerator RecordWallHugDemo()
        {
            string root = System.Environment.GetEnvironmentVariable("HIDENSEEK_SHOTS");
            if (string.IsNullOrEmpty(root))
            {
                root = "/tmp/wall_hug_demo_frames";
            }

            folder = root;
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

            foreach (OniController oni in Object.FindObjectsOfType<OniController>())
            {
                oni.enabled = false;
            }

            rig = Object.FindObjectOfType<PlayerRig>();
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

            Vector3 origin = player.transform.position + Vector3.up * 0.95f;
            float best = float.MaxValue;
            Vector3 wallNormal = Vector3.forward;
            Vector3 wallPoint = player.transform.position;
            for (int i = 0; i < 8; i++)
            {
                Vector3 direction = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward;
                if (Physics.Raycast(origin, direction, out RaycastHit hit, 30f, GrayboxLayers.Queries, QueryTriggerInteraction.Ignore)
                    && hit.rigidbody == null && Mathf.Abs(hit.normal.y) < 0.1f && hit.distance < best)
                {
                    best = hit.distance;
                    wallNormal = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized;
                    wallPoint = hit.point;
                }
            }

            Assert.Less(best, 30f, "a wall was found");
            Vector3 tangent = Vector3.Cross(Vector3.up, wallNormal);
            Vector3 spot = wallPoint + wallNormal * (player.Body.Radius + 0.15f);
            spot.y = player.transform.position.y;
            player.Rigid.position = spot;
            player.transform.position = spot;
            player.transform.rotation = Quaternion.LookRotation(tangent);
            Physics.SyncTransforms();

            outside = new GameObject("DemoCamera").AddComponent<Camera>();
            outside.enabled = false;
            outside.fieldOfView = 55f;
            outside.cullingMask = ~((1 << GrayboxLayers.MapWall) | (1 << GrayboxLayers.FirstViewmodel) | (1 << (GrayboxLayers.FirstViewmodel + 1))
                | (1 << GrayboxLayers.SelfHands) | (1 << (GrayboxLayers.SelfHands + 1)));
            outside.transform.position = spot + wallNormal * 2.4f + tangent * 0.9f + Vector3.up * 1.55f;
            outside.transform.LookAt(spot + Vector3.up * 1.0f);

            left = new RenderTexture(W, H, 24);
            right = new RenderTexture(W, H, 24);
            image = new Texture2D(W * 2, H, TextureFormat.RGB24, false);
            shooter = new GameObject("DemoShooter").AddComponent<Shooter>();
            frame = 0;
            Time.captureFramerate = Fps;

            // 1. Stand next to wall
            yield return Hold(0.5f);

            // 2. Enter wall-hug mode
            scripted.Current.WallHug = true;
            yield return Hold(0.8f);

            // 3. Shuffle right
            scripted.Current.MoveX = 1f;
            yield return Hold(1.6f);

            // 4. Stop
            scripted.Current.MoveX = 0f;
            yield return Hold(0.4f);

            // 5. Look right (+100 deg)
            scripted.Current.LookX = 2.5f;
            yield return Hold(1.0f);
            scripted.Current.LookX = 0f;
            yield return Hold(0.4f);

            // 6. Look left (-100 deg)
            scripted.Current.LookX = -3.0f;
            yield return Hold(1.4f);
            scripted.Current.LookX = 0f;
            yield return Hold(0.4f);

            // 7. Return near center
            scripted.Current.LookX = 2.5f;
            yield return Hold(0.6f);
            scripted.Current.LookX = 0f;
            yield return Hold(0.3f);

            // 8. Shuffle left (mirrored)
            scripted.Current.MoveX = -1f;
            yield return Hold(1.6f);

            // 9. Stop & exit wall-hug
            scripted.Current.MoveX = 0f;
            yield return Hold(0.3f);
            scripted.Current.WallHug = true;
            yield return Hold(0.6f);
        }
    }
}

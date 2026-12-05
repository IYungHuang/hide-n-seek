using System.Collections;
using System.IO;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// Demo recordings of a cracked wall being broken (D-082): <c>RecordAKickThrough</c> the player kicks out of a dead end and walks through,
    /// <c>RecordABreakerBashing</c> a Breaker breaks out toward a player watching from the room across. Each frame is the player's eyes (left)
    /// beside a camera standing in the room (right), JPG at <see cref="Fps"/>. Needs a graphics device (no -nographics); folder in env
    /// HIDENSEEK_SHOTS (one subfolder per test); run by name.
    /// </summary>
    public class CrackDemoRecordingTests : CrackArenaTests
    {
        public const int Fps = 30;
        private const int W = 640, H = 360;

        private string folder;
        private int frame;
        private Camera outside;
        private RenderTexture left, right;
        private Texture2D image;
        private ScriptedPlayerInput scripted;
        private Shooter shooter;
        private readonly MaterialPropertyBlock noHole = new MaterialPropertyBlock();

        [TearDown]
        public void DemoTearDown()
        {
            Time.captureFramerate = 0;
            if (shooter != null) Object.Destroy(shooter.gameObject);
            if (outside != null) Object.Destroy(outside.gameObject);
            if (image != null) Object.Destroy(image);
            left?.Release();
            right?.Release();
        }

        /// <summary>Shoots after every look has been written this frame (the body view, the bob, the onis' bones).</summary>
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

        private void Begin(string name, Vector3 cameraAt, Vector3 lookAt)
        {
            string root = System.Environment.GetEnvironmentVariable("HIDENSEEK_SHOTS");
            Assert.IsFalse(string.IsNullOrEmpty(root), "set HIDENSEEK_SHOTS");
            folder = Path.Combine(root, name);
            Directory.CreateDirectory(folder);
            foreach (string old in Directory.GetFiles(folder, "frame_*.jpg"))
            {
                File.Delete(old);
            }

            frame = 0;
            scripted = new ScriptedPlayerInput();
            player.Controller.InputSource = scripted;
            game.Run.MarkGrabbed();
            if (player.BodyView != null)
            {
                foreach (SkinnedMeshRenderer skinned in player.BodyView.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (skinned.name == "Body_Head")
                    {
                        skinned.enabled = true;
                    }
                }
            }

            outside = new GameObject("DemoCamera").AddComponent<Camera>();
            outside.enabled = false;
            outside.fieldOfView = 60f;
            outside.cullingMask = ~((1 << GrayboxLayers.MapWall) | (1 << GrayboxLayers.FirstViewmodel) | (1 << (GrayboxLayers.FirstViewmodel + 1))
                | (1 << GrayboxLayers.SelfHands) | (1 << (GrayboxLayers.SelfHands + 1)));
            outside.transform.position = cameraAt;
            outside.transform.LookAt(lookAt);
            left = new RenderTexture(W, H, 24);
            right = new RenderTexture(W, H, 24);
            image = new Texture2D(W * 2, H, TextureFormat.RGB24, false);
            shooter = new GameObject("DemoShooter").AddComponent<Shooter>();
            Time.captureFramerate = Fps;
        }

        private IEnumerator Frame()
        {
            shooter.Shoot = ShootNow;
            yield return null;
        }

        private void ShootNow()
        {
            Camera eyes = player.Camera;
            RenderTexture previous = eyes.targetTexture;
            eyes.targetTexture = left;
            eyes.Render();
            eyes.targetTexture = previous;
            // The owner's body has a hole cut around the lens for the view from inside the head; seen from out here it has none.
            if (player.BodyView != null)
            {
                foreach (SkinnedMeshRenderer skinned in player.BodyView.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (skinned.name == "Body" || skinned.name == "Body_Arms")
                    {
                        skinned.GetPropertyBlock(noHole);
                        noHole.SetFloat("_EyeClip", 0f);
                        skinned.SetPropertyBlock(noHole);
                    }
                }
            }

            outside.targetTexture = right;
            outside.Render();
            outside.targetTexture = null;
            RenderTexture.active = left;
            image.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            RenderTexture.active = right;
            image.ReadPixels(new Rect(0, 0, W, H), W, 0);
            RenderTexture.active = null;
            image.Apply();
            File.WriteAllBytes(Path.Combine(folder, $"frame_{frame++:00000}.jpg"), image.EncodeToJPG(88));
        }

        private IEnumerator Hold(float seconds)
        {
            int count = Mathf.RoundToInt(seconds * Fps);
            for (int i = 0; i < count; i++)
            {
                yield return Frame();
            }
        }

        private void Stand(Vector3 at, Vector3 facing)
        {
            Teleport(player.Controller, new Vector3(at.x, 0.1f, at.z));
            facing.y = 0f;
            player.transform.rotation = Quaternion.LookRotation(facing.normalized);
            player.Camera.transform.localEulerAngles = new Vector3(8f, 0f, 0f);
            Physics.SyncTransforms();
        }

        [UnityTest, Explicit("records about 14 s of frames; run by name with graphics"), Timeout(900000)]
        public IEnumerator RecordAKickThrough()
        {
            OniController shut = null;
            CrackedWall crack = null;
            yield return ShutIn(OniArchetype.Standard, (o, c, a, b) => { shut = o; crack = c; });
            shut.gameObject.SetActive(false);
            Vector3 n = crack.Normal;
            Vector3 along = Vector3.Cross(Vector3.up, n);
            Stand(crack.Midpoint - n * 3f, n);
            Begin("crack-kick", crack.Midpoint - n * 4.2f + along * 1.2f + Vector3.up * 4.6f, crack.Midpoint + n * 0.3f + Vector3.up * 0.2f);
            yield return Hold(1f);

            // Walk up to it, then hold the key: the body steps to its spot and kicks until the wall gives.
            scripted.Current = new PlayerInputFrame { MoveY = 1f, Walk = true };
            float start = Time.time;
            while (Time.time - start < 3f && crack.TryAlong(player.Controller.PhysicalPosition, n, out float now) && now > CrackRules.KickReach + 0.05f)
            {
                yield return Frame();
            }

            scripted.Current = new PlayerInputFrame { Peek = true };
            start = Time.time;
            while (Time.time - start < 12f && !crack.IsBroken)
            {
                yield return Frame();
            }

            Assert.IsTrue(crack.IsBroken, "the kicks broke the wall (landed " + player.Kick.Landed + ")");
            scripted.Current = new PlayerInputFrame();
            yield return Hold(1.2f);
            scripted.Current = new PlayerInputFrame { MoveY = 1f, Walk = true };
            yield return Hold(3f);
            scripted.Current = new PlayerInputFrame();
            yield return Hold(0.5f);
            Debug.Log($"CRACKDEMO kick frames {frame}");
        }

        [UnityTest, Explicit("records about 20 s of frames; run by name with graphics"), Timeout(1800000)]
        public IEnumerator RecordABreakerBashing()
        {
            OniController shut = null;
            CrackedWall crack = null;
            yield return ShutIn(OniArchetype.Breaker, (o, c, a, b) => { shut = o; crack = c; }, realLook: true);
            Vector3 n = crack.Normal;
            Vector3 along = Vector3.Cross(Vector3.up, n);
            // The player watches from the room across, out of the punch's reach.
            Stand(crack.Midpoint + n * 4.5f + along * 0.8f, -n);
            player.Camera.transform.localEulerAngles = new Vector3(-2f, 0f, 0f);
            Begin("crack-breaker", crack.Midpoint + n * 5.8f - along * 2.0f + Vector3.up * 2.2f, crack.Midpoint + Vector3.up * 1.1f);
            float start = Time.time;
            while (Time.time - start < 45f && !crack.IsBroken)
            {
                yield return Frame();
            }

            Assert.IsTrue(crack.IsBroken, "the Breaker broke the wall (blows " + shut.CrackBlows + ")");
            yield return Hold(3.5f);
            Debug.Log($"CRACKDEMO breaker frames {frame} blows {shut.CrackBlows}");
        }
    }
}

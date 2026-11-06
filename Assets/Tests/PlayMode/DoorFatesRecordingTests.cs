using System.Collections;
using System.IO;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// Records what a move does to the special doors (D-081): <c>RecordACollapse</c> a turnstile falling, <c>RecordAJam</c> a grate and a
    /// bulkhead door that open with the alarm, try to close and jam open. Each frame is the player's eyes (left) beside a camera from the
    /// side (right), JPG at <see cref="Fps"/>. Needs a graphics device (no -nographics); folder in env HIDENSEEK_SHOTS (one subfolder per
    /// test); run by name.
    /// </summary>
    public class DoorFatesRecordingTests : GrabArenaTests
    {
        public const int Fps = 30;
        private const int W = 640, H = 360;

        private static readonly Vector3 Mid = new Vector3(60f, 0f, 60f);

        private string folder;
        private int frame;
        private Camera side;
        private RenderTexture left, right;
        private Texture2D image;
        private GameObject floor;
        private GameObject doorObject;
        private Door door;
        private PlayerController player;

        [TearDown]
        public void RecordingTearDown()
        {
            Time.captureFramerate = 0;
            Object.Destroy(floor);
            Object.Destroy(doorObject);
        }

        private IEnumerator Begin(string name)
        {
            string root = System.Environment.GetEnvironmentVariable("HIDENSEEK_SHOTS");
            Assert.IsFalse(string.IsNullOrEmpty(root), "set HIDENSEEK_SHOTS");
            folder = Path.Combine(root, name);
            Directory.CreateDirectory(folder);
            frame = 0;
            yield return Load(1);
            game = GrayboxGame.Instance;
            foreach (OniController each in Object.FindObjectsOfType<OniController>())
            {
                each.gameObject.SetActive(false);
            }

            rig = game.Players[0];
            player = rig.Controller;
            player.InputSource = new ScriptedPlayerInput();
            game.Run.MarkGrabbed();
            rig.Pressure.SetSafeSeconds(100000f);
            floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.position = Mid;
            floor.transform.localScale = new Vector3(2f, 1f, 2f);
            GameObject cameraObject = new GameObject("SideCamera");
            side = cameraObject.AddComponent<Camera>();
            side.transform.position = Mid + new Vector3(6f, 2.2f, -1.5f);
            side.transform.LookAt(Mid + Vector3.up * 1.3f);
            side.enabled = false;
            left = new RenderTexture(W, H, 24);
            right = new RenderTexture(W, H, 24);
            image = new Texture2D(W * 2, H, TextureFormat.RGB24, false);
            Time.captureFramerate = Fps;
        }

        private void Finish()
        {
            Time.captureFramerate = 0;
            Object.Destroy(image);
            left.Release();
            right.Release();
            Object.Destroy(side.gameObject);
        }

        private IEnumerator Frame()
        {
            yield return new WaitForEndOfFrame();
            Camera eyes = rig.Camera;
            RenderTexture previous = eyes.targetTexture;
            eyes.targetTexture = left;
            eyes.Render();
            eyes.targetTexture = previous;
            side.targetTexture = right;
            side.Render();
            RenderTexture.active = left;
            image.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            RenderTexture.active = right;
            image.ReadPixels(new Rect(0, 0, W, H), W, 0);
            RenderTexture.active = null;
            image.Apply();
            File.WriteAllBytes(Path.Combine(folder, $"frame_{frame++:00000}.jpg"), image.EncodeToJPG(85));
        }

        private IEnumerator Hold(float seconds)
        {
            int count = Mathf.RoundToInt(seconds * Fps);
            for (int i = 0; i < count; i++)
            {
                yield return Frame();
            }
        }

        private void Stand(Vector3 at, Vector3 lookAt)
        {
            Teleport(player, new Vector3(at.x, 0.05f, at.z));
            Vector3 toward = lookAt - at;
            toward.y = 0f;
            rig.transform.rotation = Quaternion.LookRotation(toward.normalized);
            rig.Camera.transform.localEulerAngles = new Vector3(5f, 0f, 0f);
            Physics.SyncTransforms();
        }

        [UnityTest, Explicit("records about 10 s of frames; run by name with graphics"), Timeout(900000)]
        public IEnumerator RecordACollapse()
        {
            yield return Begin("collapse");
            doorObject = new GameObject("CollapseDoor");
            door = doorObject.AddComponent<Door>();
            door.BuildTurnstile(new DoorDefinition { OpeningWidth = 1.9f }, new RoomId(1, 0), new RoomId(1, 1), Mid, Vector3.Cross(Vector3.up, Vector3.forward),
                Vector3.forward, 2.7f, game.Map.NoiseLog, 0.3f);
            Stand(Mid + new Vector3(0f, 0f, 4.5f), Mid);
            yield return Hold(1f);
            door.StartCollapseWarning();
            yield return Hold(3f);
            door.Collapse(false);
            yield return Hold(5f);
            Finish();
        }

        [UnityTest, Explicit("records about 14 s of frames per door; run by name with graphics"), Timeout(900000)]
        public IEnumerator RecordAJam()
        {
            foreach (DoorKind kind in new[] { DoorKind.RollupGrate, DoorKind.BulkheadDoor })
            {
                yield return Begin("jam-" + kind);
                doorObject = new GameObject("JamDoor");
                door = doorObject.AddComponent<Door>();
                DoorDefinition def = new DoorDefinition { OpeningWidth = 1.9f };
                if (kind == DoorKind.RollupGrate)
                {
                    door.BuildRollupGrate(def, new RoomId(1, 0), new RoomId(1, 1), Mid, Vector3.right, Vector3.forward, 2.7f, game.Map.NoiseLog);
                }
                else
                {
                    door.BuildBulkheadDoor(def, new RoomId(1, 0), new RoomId(1, 1), Mid, Vector3.right, Vector3.forward, 2.7f, game.Map.NoiseLog);
                }

                Stand(Mid + new Vector3(0f, 0f, -4.5f), Mid);
                yield return Hold(1f);
                door.BeginAutoOpen();
                yield return Hold(4f);
                door.JamOpen();
                yield return Hold(5f);
                Finish();
                Object.Destroy(floor);
                Object.Destroy(doorObject);
                yield return null;
            }
        }
    }
}

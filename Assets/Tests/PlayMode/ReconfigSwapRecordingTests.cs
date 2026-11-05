using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// Records a floor that really changes places (moving rooms, D-080): the whole move seen from straight above (right) beside the
    /// eyes of a player (left), JPG at <see cref="Fps"/>. <c>RecordTheWholeSwap</c> is floor 6 (rings, slides and turns);
    /// <c>RecordStandingOnATurningRoom</c> puts the player on a room that turns, to see the view turn with the floor (the user wants
    /// to look at that before it counts as accepted). Needs a graphics device (no -nographics); folder in env HIDENSEEK_SHOTS (one
    /// subfolder per test); run by name.
    /// </summary>
    public class ReconfigSwapRecordingTests : PropArenaTests
    {
        public const int Fps = 30;
        private const int W = 960, H = 540;

        private string folder;
        private int frame;
        private Camera overview;
        private RenderTexture left, right;
        private Texture2D image;
        private readonly StringBuilder log = new StringBuilder("SWAP");

        [TearDown]
        public void RecordingTearDown()
        {
            PlayerCameraBob.Enabled = false;
            GrayboxBootstrap.StartFloor = 1;
            Time.captureFramerate = 0;
        }

        [TearDown]
        public void SwapRecordingTearDown()
        {
            GrayboxBootstrap.SeedOverride = null;
        }

        private IEnumerator Begin(int floor, ulong seed, string name)
        {
            folder = Path.Combine(System.Environment.GetEnvironmentVariable("HIDENSEEK_SHOTS") ?? "", name);
            Assert.IsFalse(string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("HIDENSEEK_SHOTS")), "set HIDENSEEK_SHOTS");
            Directory.CreateDirectory(folder);
            PlayerCameraBob.Enabled = true;
            GrayboxBootstrap.StartFloor = floor;
            GrayboxBootstrap.SeedOverride = seed;
            yield return PropArena(1);
            rig.Pressure.SafeSeconds = 1000000f;
            SetUpCameras();
            Time.captureFramerate = Fps;
        }

        private void Finish(string name)
        {
            Time.captureFramerate = 0;
            Debug.Log(log.ToString());
            File.WriteAllText(Path.Combine(folder, name + ".txt"), log.ToString());
            Object.Destroy(image);
            left.Release();
            right.Release();
            Object.Destroy(overview.gameObject);
        }

        [UnityTest, Explicit("records about 40 s of frames; run by name with graphics"), Timeout(900000)]
        public IEnumerator RecordTheWholeSwap()
        {
            yield return Begin(6, 52UL, "whole-swap");
            Room spawnRoom = map.Nearest(game.SpawnPosition);
            rig.Camera.transform.localEulerAngles = new Vector3(5f, 0f, 0f);
            yield return Hold(1f);
            game.Reconfig.TriggerNow();
            log.Append($"\n alarm at frame {frame}");
            int done = game.Reconfig.Done;
            ReconfigPhase last = ReconfigPhase.Idle;
            while (game.Reconfig.Done == done)
            {
                if (game.Reconfig.Phase != last)
                {
                    last = game.Reconfig.Phase;
                    log.Append($"\n {last} at frame {frame}; moves {game.Reconfig.CurrentMoves.Count} (" + string.Join(", ", game.Reconfig.CurrentMoves.Select(m => $"{m.Room} {m.From}->{m.To} turn {m.TurnSteps}")) + ")");
                }

                yield return Frame();
            }

            yield return Hold(2f);
            Finish("whole-swap");
            Assert.IsNotNull(spawnRoom);
        }

        [UnityTest, Explicit("records about 35 s of frames; run by name with graphics"), Timeout(900000)]
        public IEnumerator RecordStandingOnATurningRoom()
        {
            yield return Begin(3, 52UL, "turning-room");
            game.Reconfig.TriggerNow();
            while (game.Reconfig.Phase != ReconfigPhase.Swapping)
            {
                yield return Frame();
            }

            // On a room that turns, 4.5 m out toward a corner, looking toward the middle of the floor.
            RoomMove turning = game.Reconfig.CurrentMoves.First(m => m.From == m.To && m.TurnSteps != 0);
            Room room = map.Get(turning.Room);
            Vector3 at = room.Center + new Vector3(Mathf.Cos(30f * Mathf.Deg2Rad), 0f, Mathf.Sin(30f * Mathf.Deg2Rad)) * 4.5f;
            Teleport(rig.Controller, new Vector3(at.x, 0.05f, at.z));
            Vector3 toMiddle = room.Center - at;
            toMiddle.y = 0f;
            rig.transform.rotation = Quaternion.LookRotation(toMiddle.normalized);
            rig.Camera.transform.localEulerAngles = new Vector3(5f, 0f, 0f);
            Physics.SyncTransforms();
            log.Append($"\n standing on {turning.Room}, turning {turning.TurnSteps} steps, from frame {frame}");
            int done = game.Reconfig.Done;
            while (game.Reconfig.Done == done)
            {
                yield return Frame();
            }

            log.Append($"\n done at frame {frame}; staggered {rig.Controller.IsStaggered}");
            yield return Hold(2f);
            Finish("turning-room");
        }

        private IEnumerator Hold(float seconds)
        {
            float until = Time.time + seconds;
            while (Time.time < until)
            {
                yield return Frame();
            }
        }

        private void SetUpCameras()
        {
            left = new RenderTexture(W, H, 24);
            right = new RenderTexture(W, H, 24);
            image = new Texture2D(W * 2, H, TextureFormat.RGB24, false);
            var go = new GameObject("ReconfigOverview");
            overview = go.AddComponent<Camera>();
            overview.enabled = false;
            overview.orthographic = true;
            overview.backgroundColor = Color.black;
            overview.clearFlags = CameraClearFlags.SolidColor;
            overview.nearClipPlane = 0.1f;
            overview.farClipPlane = 200f;
            overview.cullingMask = ~((1 << GrayboxLayers.MapWall) | (1 << GrayboxLayers.FirstViewmodel) | (1 << (GrayboxLayers.FirstViewmodel + 1)));
            Room[] rooms = Object.FindObjectsOfType<Room>();
            Vector3 mean = rooms.Aggregate(Vector3.zero, (sum, r) => sum + r.Platform.Home) / rooms.Length;
            float reach = rooms.Max(r => Mathf.Max(Mathf.Abs(r.Platform.Home.x - mean.x), Mathf.Abs(r.Platform.Home.z - mean.z) * 1.78f));
            overview.orthographicSize = (reach + 8f) * (1f + ReconfigRules.SpreadGap / ReconfigRules.RoomWidth) / 1.78f;
            go.transform.position = new Vector3(mean.x, 80f, mean.z);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        }

        /// <summary>Renders the frame after every LateUpdate, as the game draws it.</summary>
        [DefaultExecutionOrder(10000)]
        private sealed class FrameShooter : MonoBehaviour
        {
            public System.Action Shoot;

            private void LateUpdate()
            {
                System.Action shoot = Shoot;
                Shoot = null;
                shoot?.Invoke();
            }
        }

        private FrameShooter shooter;

        private IEnumerator Frame()
        {
            yield return null;
            if (shooter == null)
            {
                shooter = new GameObject("FrameShooter").AddComponent<FrameShooter>();
            }

            shooter.Shoot = ShootNow;
        }

        private void ShootNow()
        {
            if (overview == null || image == null || rig == null)
            {
                return;
            }

            Render(rig.Camera, left, 0);
            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;
            Render(overview, right, W);
            RenderSettings.fog = fog;
            image.Apply();
            File.WriteAllBytes(Path.Combine(folder, $"f_{frame++:D5}.jpg"), image.EncodeToJPG(85));
        }

        private void Render(Camera camera, RenderTexture target, int x)
        {
            RenderTexture before = camera.targetTexture;
            camera.targetTexture = target;
            float aspect = (float)target.width / target.height;
            camera.aspect = aspect;
            RetroIndustrialCameraEffect effect = camera.GetComponent<RetroIndustrialCameraEffect>();
            if (effect != null)
            {
                if (effect.Overlay != null) effect.Overlay.aspect = aspect;
                if (effect.HandsOverlay != null) effect.HandsOverlay.aspect = aspect;
            }

            camera.Render();
            camera.ResetAspect();
            camera.targetTexture = before;
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, W, H), x, 0);
            RenderTexture.active = null;
        }
    }
}

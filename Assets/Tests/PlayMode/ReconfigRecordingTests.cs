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
    /// Records one reconfiguration of a floor from three (the plan's last step): the alarm and the ten seconds of warning, the rooms
    /// spreading, a player walking out of a door into the gap, the fall and the new floor. The player's own eyes (left) beside a
    /// camera straight above the floor (right), JPG at <see cref="Fps"/>. Needs a graphics device (no -nographics); folder in env
    /// HIDENSEEK_SHOTS; run by name.
    /// </summary>
    public class ReconfigRecordingTests : PropArenaTests
    {
        public const int Fps = 30;
        private const int W = 960, H = 540;

        private string folder;
        private int frame;
        private Camera overview;
        private RenderTexture left, right;
        private Texture2D image;
        private readonly StringBuilder log = new StringBuilder("RECONFIG");

        [TearDown]
        public void RecordingTearDown()
        {
            PlayerCameraBob.Enabled = false;
            GrayboxBootstrap.StartFloor = 1;
            Time.captureFramerate = 0;
        }

        [UnityTest, Explicit("records about 35 s of frames; run by name with graphics"), Timeout(900000)]
        public IEnumerator RecordReconfiguration()
        {
            folder = System.Environment.GetEnvironmentVariable("HIDENSEEK_SHOTS");
            Assert.IsFalse(string.IsNullOrEmpty(folder), "set HIDENSEEK_SHOTS");
            Directory.CreateDirectory(folder);
            PlayerCameraBob.Enabled = true;
            GrayboxBootstrap.StartFloor = 3;
            yield return PropArena(1);
            rig.Pressure.SafeSeconds = 1000000f;
            Room spawnRoom = map.Nearest(game.SpawnPosition);
            Door door = map.Doors.First(d => d.Kind == DoorKind.StandardSwing
                && (d.RoomA.Equals(RoomMap.ToId(spawnRoom)) || d.RoomB.Equals(RoomMap.ToId(spawnRoom))));
            bool spawnIsA = door.RoomA.Equals(RoomMap.ToId(spawnRoom));
            Vector3 toward = spawnIsA ? door.Normal : -door.Normal;
            toward.y = 0f;
            toward.Normalize();

            SetUpCameras();
            Time.captureFramerate = Fps;

            // The player stands in the spawn room, four metres short of the door, looking at it.
            Vector3 start = door.Midpoint - toward * 4f;
            Teleport(rig.Controller, new Vector3(start.x, 0.05f, start.z));
            rig.transform.rotation = Quaternion.LookRotation(toward);
            rig.Camera.transform.localEulerAngles = new Vector3(5f, 0f, 0f);
            Physics.SyncTransforms();
            yield return Hold(1f);

            game.Reconfig.TriggerNow();
            log.Append($"\n alarm at frame {frame}");
            while (game.Reconfig.Phase != ReconfigPhase.Swapping)
            {
                yield return Frame();
            }

            log.Append($"\n holding at frame {frame}, spread {game.Reconfig.Spread01:F2}");
            // Out of the door and into the gap.
            input.Current.MoveY = 1f;
            ulong seed = game.Run.CurrentFloorState.FloorSeed;
            float began = Time.time;
            while (game.Run.CurrentFloorState.FloorSeed == seed && Time.time - began < 6f)
            {
                yield return Frame();
            }

            input.Current = default;
            log.Append($"\n fell and the floor restarted at frame {frame} ({(game.Run.CurrentFloorState.FloorSeed != seed ? "new map" : "NO FALL")})");
            yield return Hold(2f);

            Time.captureFramerate = 0;
            Debug.Log(log.ToString());
            File.WriteAllText(Path.Combine(folder, "reconfig.txt"), log.ToString());
            Object.Destroy(image);
            left.Release();
            right.Release();
            Object.Destroy(overview.gameObject);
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

using System;
using System.Collections;
using System.IO;
using System.Linq;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// Demo recordings of the smoke grenade's cloud (SmokeLook, the smoke field D-083): the player's eyes (left) beside a camera over the room
    /// (right), JPG at 30 fps: a shut room, a door open to the next room, a door open onto the abyss.
    /// Needs a graphics device; folder in env HIDENSEEK_SHOTS; run by name. A demo for the user, not committed.
    /// </summary>
    public class SmokeDemoRecordingTests : GrabArenaTests
    {
        private const int Fps = 15, W = 640, H = 360;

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

        [TearDown]
        public void SmokeTearDown()
        {
            Time.captureFramerate = 0;
        }

        private bool pinning;

        private IEnumerator PinRoutine(Door door, float angle)
        {
            while (pinning && door != null)
            {
                door.PlaceLeaves(angle);
                yield return new WaitForFixedUpdate();
            }
        }

        private bool InUse(Door door, bool across)
        {
            Room room = door.GetComponentInParent<Room>();
            int local = Array.IndexOf(room.Edges, door.Edge);
            if (local < 0 || !door.Edge.DoorShown)
            {
                return false;
            }

            ResolvedEdge edge = ((ArrangedLayout)game.Map.Layout).Edges(RoomMap.ToId(room))[local];
            return across ? edge.State == EdgeState.Open && edge.HostsDoor : edge.State == EdgeState.FacesNothing && !door.Edge.IsExit;
        }

        /// <summary>Records <paramref name="seconds"/> of the eyes at <paramref name="eyes"/> looking along <paramref name="look"/> beside a camera over <paramref name="around"/>.</summary>
        private IEnumerator Record(string name, Vector3 eyesAt, Vector3 look, Vector3 cameraAt, Vector3 cameraLooksAt, float seconds, Action<float> each)
        {
            string root = Environment.GetEnvironmentVariable("HIDENSEEK_SHOTS");
            Assert.IsFalse(string.IsNullOrEmpty(root), "set HIDENSEEK_SHOTS");
            string folder = Path.Combine(root, name);
            Directory.CreateDirectory(folder);
            foreach (string old in Directory.GetFiles(folder, "frame_*.jpg"))
            {
                File.Delete(old);
            }

            rig = game.Players[0];
            rig.Controller.InputSource = new ScriptedPlayerInput();
            rig.Pressure.SetSafeSeconds(100000f);
            Teleport(rig.Controller, eyesAt);
            rig.transform.rotation = Quaternion.LookRotation(new Vector3(look.x, 0f, look.z));
            rig.Camera.transform.localEulerAngles = new Vector3(-Mathf.Asin(Mathf.Clamp(look.normalized.y, -1f, 1f)) * Mathf.Rad2Deg + 4f, 0f, 0f);
            Physics.SyncTransforms();

            Camera outside = new GameObject("SmokeDemoCamera").AddComponent<Camera>();
            outside.enabled = false;
            outside.fieldOfView = 60f;
            outside.cullingMask = ~((1 << GrayboxLayers.MapWall) | (1 << GrayboxLayers.FirstViewmodel) | (1 << (GrayboxLayers.FirstViewmodel + 1))
                | (1 << GrayboxLayers.SelfHands) | (1 << (GrayboxLayers.SelfHands + 1)) | (1 << GrayboxLayers.Ceiling));
            outside.transform.position = cameraAt;
            outside.transform.LookAt(cameraLooksAt);
            RenderTexture left = new RenderTexture(W, H, 24), right = new RenderTexture(W, H, 24);
            Texture2D image = new Texture2D(W * 2, H, TextureFormat.RGB24, false);
            Time.captureFramerate = Fps;
            int frame = 0;
            Shooter shooter = new GameObject("SmokeShooter").AddComponent<Shooter>();
            Action shoot = () =>
            {
                // Disabled cameras are not in Camera.allCameras: they ask for their depth themselves (SmokeDepth does it for the game's).
                rig.Camera.depthTextureMode |= DepthTextureMode.Depth;
                outside.depthTextureMode |= DepthTextureMode.Depth;
                RenderTexture previous = rig.Camera.targetTexture;
                rig.Camera.targetTexture = left;
                rig.Camera.Render();
                rig.Camera.targetTexture = previous;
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
            };
            for (int i = 0; i < Fps * seconds; i++)
            {
                each?.Invoke(i / (float)Fps);
                shooter.Shoot = shoot;
                yield return null;
            }

            yield return null;
            pinning = false;
            UnityEngine.Object.Destroy(shooter.gameObject);
            Time.captureFramerate = 0;
            left.Release();
            right.Release();
            UnityEngine.Object.Destroy(image);
            UnityEngine.Object.Destroy(outside.gameObject);
        }

        private static IEnumerator Quiet()
        {
            foreach (OniController each in UnityEngine.Object.FindObjectsOfType<OniController>())
            {
                each.gameObject.SetActive(false);
            }

            yield break;
        }

        /// <summary>A shut room: the canister in the middle, the eyes 4 m off looking at it.</summary>
        [UnityTest, Explicit("records about 12 s of frames; run by name with graphics"), Timeout(900000)]
        public IEnumerator RecordASmokeCloud()
        {
            yield return Load(1);
            game = GrayboxGame.Instance;
            yield return Quiet();
            Room room = game.Map.Nearest(game.SpawnPosition);
            Vector3 centre = room.Center;
            yield return Record("smoke", new Vector3(centre.x, centre.y + 0.1f, centre.z - 4f), Vector3.forward,
                centre + new Vector3(4.5f, 2.6f, -3.5f), centre + Vector3.up, 40f, t =>
                {
                    if (Mathf.Abs(t - 1f) < 0.5f / Fps)
                    {
                        SmokeCloud.Create(centre + Vector3.up * 0.1f);
                    }
                });
        }

        /// <summary>A door open to the next room: the canister 2 m before it, the eyes in the room looking at it; the cloud drifts through.</summary>
        [UnityTest, Explicit("records about 16 s of frames; run by name with graphics"), Timeout(900000)]
        public IEnumerator RecordSmokeThroughAnOpenDoor()
        {
            yield return Load(1);
            game = GrayboxGame.Instance;
            yield return Quiet();
            Door door = game.Map.Doors.First(d => d.Kind == DoorKind.StandardSwing && InUse(d, true));
            Room room = door.GetComponentInParent<Room>();
            Vector3 flat = new Vector3(door.Normal.x, 0f, door.Normal.z).normalized;
            float y = room.Center.y;
            Vector3 can = door.Midpoint - flat * 2f;
            can.y = y + 0.1f;
            Vector3 eyes = door.Midpoint - flat * 5.5f + Vector3.Cross(Vector3.up, flat) * 2f;
            eyes.y = y + 0.1f;
            pinning = true;
            door.PlaceLeaves(88f);
            game.StartCoroutine(PinRoutine(door, 88f));
            yield return Record("smoke_door", eyes, door.Midpoint - eyes, door.Midpoint - flat * 9f + Vector3.up * 10f,
                door.Midpoint + flat * 1f, 40f, t =>
                {
                    if (Mathf.Abs(t - 1f) < 0.5f / Fps)
                    {
                        SmokeCloud.Create(can);
                    }
                });
        }

        /// <summary>A door open onto the abyss (a rim door of a floor that moves rooms): the smoke is drawn out of it.</summary>
        [UnityTest, Explicit("records about 14 s of frames; run by name with graphics"), Timeout(900000)]
        public IEnumerator RecordSmokeOutOfADoorOntoTheAbyss()
        {
            Door door = null;
            for (ulong seed = 1; seed <= 14 && door == null; seed++)
            {
                GrayboxBootstrap.StartFloor = 3;
                GrayboxBootstrap.SeedOverride = seed;
                yield return Load(1);
                game = GrayboxGame.Instance;
                door = game.Map.Doors.FirstOrDefault(d => d.Kind == DoorKind.StandardSwing && InUse(d, false));
            }

            Assert.IsNotNull(door, "no floor 3 of seeds 1 to 14 has a door onto the abyss");
            yield return Quiet();
            Room room = door.GetComponentInParent<Room>();
            Vector3 inward = room.Center - door.Midpoint;
            inward.y = 0f;
            inward.Normalize();
            float y = room.Center.y;
            Vector3 can = door.Midpoint + inward * 2f;
            can.y = y + 0.1f;
            Vector3 eyes = door.Midpoint + inward * 5.5f + Vector3.Cross(Vector3.up, inward) * 2f;
            eyes.y = y + 0.1f;
            pinning = true;
            door.PlaceLeaves(88f);
            game.StartCoroutine(PinRoutine(door, 88f));
            // The overview hangs outside the door, to one side and high, looking at the plume's middle (the smoke drawn out of the door drifts
            // on out there, SmokePlume), with the doorway and the room's near part in the corner of the picture.
            yield return Record("smoke_abyss", eyes, door.Midpoint - eyes, door.Midpoint - inward * 2.5f + Vector3.Cross(Vector3.up, inward) * 7f + Vector3.up * 8f,
                door.Midpoint - inward * 1.8f, 40f, t =>
                {
                    if (Mathf.Abs(t - 1f) < 0.5f / Fps)
                    {
                        SmokeCloud.Create(can);
                    }
                });
            GrayboxBootstrap.StartFloor = 1;
            GrayboxBootstrap.SeedOverride = null;
        }
    }
}

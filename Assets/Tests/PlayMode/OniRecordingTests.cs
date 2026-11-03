using System.Collections;
using System.Globalization;
using System.IO;
using System.Text;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// Records the Breaker for a few minutes through the F3 observe camera, the floor built as the game builds it, to watch together
    /// (the user's request, 2026-11-03): JPG frames at a fixed rate plus a timeline (every 1 s: room, state, motion, side step, door
    /// push, distance moved in the last 3 s). Needs a graphics device (no -nographics); folder in env HIDENSEEK_SHOTS; run by name.
    /// </summary>
    public class OniRecordingTests : GrabArenaTests
    {
        public const int Fps = 20;
        public const float Duration = 180f;

        [TearDown]
        public void RecordingTearDown()
        {
            GrayboxBootstrap.ArchetypesEnabled = false;
            GrayboxBootstrap.PropsEnabled = false;
            GrayboxBootstrap.SeedOverride = null;
            Time.captureFramerate = 0;
        }

        [UnityTest, Explicit("records about 3 minutes of frames; run by name with graphics")]
        public IEnumerator RecordTheBreaker()
        {
            string folder = System.Environment.GetEnvironmentVariable("HIDENSEEK_SHOTS");
            Assert.IsFalse(string.IsNullOrEmpty(folder), "set HIDENSEEK_SHOTS");
            Directory.CreateDirectory(folder);
            GrayboxBootstrap.ArchetypesEnabled = true;
            GrayboxBootstrap.PropsEnabled = true;
            GrayboxBootstrap.SeedOverride = 639292250058305580UL;
            yield return Load(1);
            game = GrayboxGame.Instance;
            rig = game.Players[0];
            yield return Seconds(0.5f);
            OniObserver observer = rig.Observer;
            Assert.IsTrue(observer.Cycle(), "observe");
            while (observer.Target != null && observer.Target.Archetype != OniArchetype.Breaker)
            {
                observer.Cycle();
            }

            OniController oni = observer.Target;
            Assert.IsNotNull(oni, "a Breaker to watch");
            observer.AutoYawSeconds = 1.0f;
            observer.SetView(oni.transform.eulerAngles.y, 22f, 6f);
            Camera camera = observer.Camera;
            const int w = 1280, h = 720;
            var target = new RenderTexture(w, h, 24);
            var image = new Texture2D(w, h, TextureFormat.RGB24, false);
            var timeline = new StringBuilder("t,room,state,next,x,z,speed,local_x,local_z,side_step,pushing_door,moved_3s,in_transit,steer_x,steer_z,other,other_state,other_x,other_z,other_speed,sees_other,goal,fits_next\n");
            bool saveFrames = System.Environment.GetEnvironmentVariable("HIDENSEEK_NOFRAMES") != "1";
            OniController other = null;
            foreach (OniController each in game.Onis)
            {
                if (each != oni) other = each;
            }
            Time.captureFramerate = Fps;
            int frames = Mathf.RoundToInt(Duration * Fps);
            Vector3 markPos = oni.PhysicalPosition;
            float markTime = Time.time, moved = 99f, start = Time.time;
            for (int f = 0; f < frames; f++)
            {
                yield return null;
                if (saveFrames)
                {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                image.Apply();
                RenderTexture.active = null;
                camera.targetTexture = null;
                File.WriteAllBytes(Path.Combine(folder, $"f_{f:D5}.jpg"), image.EncodeToJPG(85));
                }

                if (Time.time - markTime >= 3f)
                {
                    moved = Vector2.Distance(new Vector2(oni.PhysicalPosition.x, oni.PhysicalPosition.z), new Vector2(markPos.x, markPos.z));
                    markPos = oni.PhysicalPosition;
                    markTime = Time.time;
                }

                if (f % (saveFrames ? Fps : Fps / 4) == 0)
                {
                    Vector3 v = oni.Rigid.linearVelocity;
                    v.y = 0f;
                    Vector3 local = oni.transform.InverseTransformDirection(v);
                    var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                    bool transit = (bool)typeof(OniController).GetField("inDoorwayTransit", flags).GetValue(oni);
                    Vector3 steer = (Vector3)typeof(OniController).GetField("steerPoint", flags).GetValue(oni);
                    Vector3 ov = other != null ? other.Rigid.linearVelocity : Vector3.zero;
                    ov.y = 0f;
                    string otherPart = other != null
                        ? string.Format(CultureInfo.InvariantCulture, "{0},{1},{2:F2},{3:F2},{4:F2}", other.Archetype, other.LastIntent.State, other.PhysicalPosition.x, other.PhysicalPosition.z, ov.magnitude)
                        : "-,-,0,0,0";
                    bool seesOther = other != null && (bool)typeof(OniController).GetMethod("CanSeeAlly", flags).Invoke(oni, new object[] { other });
                    otherPart += seesOther ? ",1" : ",0";
                    object brainObj = typeof(OniController).GetField("brain", flags).GetValue(oni);
                    object goalObj = brainObj.GetType().GetField("goal", flags).GetValue(brainObj);
                    RoomId here = oni.CurrentRoom != null ? RoomMap.ToId(oni.CurrentRoom) : default;
                    bool fits = oni.BodyFitsDoor(here, oni.LastIntent.NextRoom);
                    otherPart += "," + (goalObj != null ? goalObj.ToString().Replace(",", " ") : "-") + "," + (fits ? 1 : 0);
                    timeline.Append(string.Format(CultureInfo.InvariantCulture, "{0:F1},{1},{2},{3},{4:F2},{5:F2},{6:F2},{7:F2},{8:F2},{9},{10},{11:F2},{12},{13:F2},{14:F2},{15}\n",
                        Time.time - start, oni.CurrentRoom != null ? RoomMap.ToId(oni.CurrentRoom).ToString().Replace(",", " ") : "-",
                        oni.LastIntent.State, oni.LastIntent.NextRoom.ToString().Replace(",", " "), oni.PhysicalPosition.x, oni.PhysicalPosition.z,
                        v.magnitude, local.x, local.z, oni.IsSideStepping ? 1 : 0, oni.IsPushingDoor ? 1 : 0, moved, transit ? 1 : 0, steer.x, steer.z, otherPart));
                }
            }

            Time.captureFramerate = 0;
            File.WriteAllText(Path.Combine(folder, "timeline.csv"), timeline.ToString());
            Object.Destroy(image);
            target.Release();
            Debug.Log($"[Recording] {frames} frames at {Fps} fps to {folder}");
        }
    }
}

using System.Collections;
using System.IO;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// By hand: renders the Standard oni side-stepping, walking and standing, with its vision fan, to PNG files, to see that the head
    /// looks where the fan points (needs a graphics device, so no -nographics; folder in the HIDENSEEK_SHOTS environment variable).
    /// Looking at them is the check, not an assertion.
    /// </summary>
    [Explicit("writes screenshots; run by name")]
    public class OniHeadLookShotsTests : GrabArenaTests
    {
        private Vector3 facing = Vector3.right;
        private Camera camera;
        private string folder;

        private IEnumerator Setup()
        {
            folder = System.Environment.GetEnvironmentVariable("HIDENSEEK_SHOTS") ?? Path.Combine(Application.temporaryCachePath, "shots");
            Directory.CreateDirectory(folder);
            GrayboxBootstrap.ArchetypesEnabled = false;
            yield return Load(1);
            game = GrayboxGame.Instance;
            rig = game.Players[0];
            oni = null;
            foreach (OniController each in Object.FindObjectsOfType<OniController>())
            {
                if (oni == null && each.Archetype == OniArchetype.Standard)
                {
                    oni = each;
                }
                else
                {
                    each.gameObject.SetActive(false);
                }
            }

            input = new ScriptedPlayerInput();
            rig.Controller.InputSource = input;
            game.Run.MarkGrabbed();
            oni.GetComponentInChildren<Animator>().cullingMode = AnimatorCullingMode.AlwaysAnimate;
            oni.HoldOff(600f);
            oni.TurnSharpness = 0f;
            Teleport(rig.Controller, rig.Controller.transform.position + Vector3.right * 30f);
            Vector3 centre = game.Map.Get(new RoomId(1, 1)).Center;
            oni.transform.rotation = Quaternion.LookRotation(facing);
            oni.MoveTo(centre + Vector3.up * (oni.CurrentHeight * 0.5f + 0.02f));
            Physics.SyncTransforms();

            Light sun = new GameObject("ShotSun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1f;
            sun.transform.rotation = Quaternion.Euler(50f, 150f, 0f);
            RenderSettings.ambientLight = new Color(0.45f, 0.45f, 0.48f);
            RenderSettings.fog = false;
            camera = new GameObject("ShotCamera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.12f, 0.12f, 0.14f);
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 60f;
            camera.fieldOfView = 40f;
            camera.enabled = false;
        }

        private IEnumerator Press(Vector3 direction, float speed, float seconds)
        {
            oni.ScriptedFacing = facing;
            oni.ScriptedPress = direction * speed;
            float until = Time.time + seconds;
            while (Time.time < until)
            {
                yield return null;
            }
        }

        private IEnumerator Shoot(string name, Vector3 travelOrFacing)
        {
            Vector3 head = oni.PhysicalPosition + Vector3.up * 0.7f;
            Vector3 side = Vector3.Cross(Vector3.up, travelOrFacing);
            // Front three-quarter: ahead of the way the oni looks, a little to one side, at about head height.
            camera.orthographic = false;
            camera.transform.position = head + (travelOrFacing * 0.85f + side * 0.5f).normalized * 3.2f + Vector3.up * 0.5f;
            camera.transform.LookAt(head);
            yield return null;
            Render(Path.Combine(folder, name + "_front34.png"), 900, 1000);

            camera.orthographic = true;
            camera.orthographicSize = 7f;
            camera.transform.position = oni.PhysicalPosition + Vector3.up * 18f;
            camera.transform.rotation = Quaternion.LookRotation(Vector3.down, facing);
            yield return null;
            Render(Path.Combine(folder, name + "_top.png"), 1000, 1000);
        }

        private void Render(string file, int w, int h)
        {
            RenderTexture target = new RenderTexture(w, h, 24);
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            Texture2D image = new Texture2D(w, h, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            image.Apply();
            RenderTexture.active = null;
            camera.targetTexture = null;
            File.WriteAllBytes(file, image.EncodeToPNG());
            Object.Destroy(image);
            target.Release();
            Debug.Log("[HeadShots] " + file);
        }

        private IEnumerator Recentre(Vector3 offset)
        {
            Vector3 centre = game.Map.Get(new RoomId(1, 1)).Center;
            oni.ScriptedPress = Vector3.zero;
            oni.transform.rotation = Quaternion.LookRotation(facing);
            oni.MoveTo(centre + offset + Vector3.up * (oni.CurrentHeight * 0.5f + 0.02f));
            Physics.SyncTransforms();
            yield return Press(Vector3.zero, 0f, 0.6f);
        }

        /// <summary>
        /// By hand: the head leading and the trunk following (the user's pick, 2026-11-03). The sight jumps a quarter turn (a side step
        /// starts) and the same fixed cameras (in front, and close above) are shot at 0.1 / 0.3 / 0.6 / 1.0 / 1.5 s; the log lists the
        /// trunk's part, the face's yaw against the body and the look at each.
        /// </summary>
        [UnityTest]
        public IEnumerator HeadLeadsTrunkFollowsShots()
        {
            yield return Setup();
            Vector3 right = Vector3.Cross(Vector3.up, facing);
            OniHeadLook look = oni.GetComponentInChildren<OniHeadLook>();
            yield return Recentre(-right * 1.5f);
            yield return Press(Vector3.zero, 0f, 1f);
            oni.ScriptedFacing = facing;
            oni.ScriptedPress = right * 1f;
            yield return Until(() => oni.IsSideStepping && oni.PlanarVelocity.magnitude > HeavyOniCharacterView.StandingSpeed, 3f);
            // First without rendering, every frame: the shots below stall frames and would skew the timing.
            var frames = new System.Text.StringBuilder("[HeadShots] per frame (no rendering):");
            float t0 = Time.time, nextLog = 0f;
            while (Time.time - t0 < 1.6f)
            {
                yield return null;
                if (Time.time - t0 < nextLog) continue;
                nextLog += 0.1f;
                float by = oni.transform.eulerAngles.y;
                frames.Append($"\n  t {Time.time - t0:F2} dt {Time.deltaTime:F3} look vs body {Mathf.DeltaAngle(by, look.LookYaw):F1} trunk {look.TrunkTurn:F1} speed {look.LastTurnSpeed:F0}");
            }

            Debug.Log(frames.ToString());
            yield return Recentre(-right * 1.5f);
            yield return Press(Vector3.zero, 0f, 1f);
            oni.ScriptedFacing = facing;
            oni.ScriptedPress = right * 1f;
            yield return Until(() => oni.IsSideStepping && oni.PlanarVelocity.magnitude > HeavyOniCharacterView.StandingSpeed, 3f);
            float start = Time.time;
            var log = new System.Text.StringBuilder("[HeadShots] head leads, trunk follows:");
            foreach (float at in new[] { 0.1f, 0.3f, 0.6f, 1.0f, 1.5f })
            {
                while (Time.time - start < at)
                {
                    yield return null;
                }

                float bodyYaw = oni.transform.eulerAngles.y;
                float faceYaw = Mathf.Atan2(look.FaceForward.x, look.FaceForward.z) * Mathf.Rad2Deg;
                log.Append($"\n  t {at:F1} s: trunk part {look.TrunkTurn:F1}, face vs body {Mathf.DeltaAngle(bodyYaw, faceYaw):F1}, look vs body {Mathf.DeltaAngle(bodyYaw, look.LookYaw):F1}, sight vs body {Mathf.DeltaAngle(bodyYaw, Mathf.Atan2(oni.SightDirection.x, oni.SightDirection.z) * Mathf.Rad2Deg):F1}, sidestepping {oni.IsSideStepping}, speed {oni.PlanarVelocity.magnitude:F2}, look weight {look.Weight:F2}");
                Vector3 head = oni.PhysicalPosition + Vector3.up * 0.7f;
                camera.orthographic = false;
                camera.transform.position = head + facing * 3.4f + Vector3.up * 0.4f;
                camera.transform.LookAt(head);
                Render(Path.Combine(folder, $"headlead_{at * 10:00}_front.png"), 800, 900);
                camera.orthographic = true;
                camera.orthographicSize = 1.4f;
                camera.transform.position = oni.PhysicalPosition + Vector3.up * 6f;
                camera.transform.rotation = Quaternion.LookRotation(Vector3.down, facing);
                Render(Path.Combine(folder, $"headlead_{at * 10:00}_top.png"), 800, 800);
            }

            Debug.Log(log.ToString());
        }

        /// <summary>By hand: the same settled side step with the head look on and off, to tell what stretches the cloth over the back.</summary>
        [UnityTest]
        public IEnumerator SideStepLookOnAndOffShots()
        {
            yield return Setup();
            Vector3 right = Vector3.Cross(Vector3.up, facing);
            OniHeadLook look = oni.GetComponentInChildren<OniHeadLook>();
            float share = look.FaceShareOfHead;
            look.FaceShareOfHead = System.Environment.GetEnvironmentVariable("HIDENSEEK_FACESHARE") is string fs ? float.Parse(fs, System.Globalization.CultureInfo.InvariantCulture) : share;
            foreach (bool off in new[] { false, true })
            {
                look.Disabled = off;
                yield return Recentre(-right * 1.5f);
                yield return Press(right, 1f, 2f);
                Vector3 head = oni.PhysicalPosition + Vector3.up * 0.7f;
                camera.orthographic = false;
                camera.transform.position = head + facing * 3.4f + Vector3.up * 0.4f;
                camera.transform.LookAt(head);
                Render(Path.Combine(folder, $"sidestep_look_{(off ? "off" : "on")}_front.png"), 800, 900);
                camera.transform.position = head - facing * 2.2f + right * 2.2f + Vector3.up * 0.6f;
                camera.transform.LookAt(head);
                Render(Path.Combine(folder, $"sidestep_look_{(off ? "off" : "on")}_back34.png"), 800, 900);
                if (off)
                {
                    // The front camera turned about the oni by the trunk's part of the look, either way, so it sees the arm as it did with
                    // the look on (the trunk carries the arms round with it).
                    foreach (float turn in new[] { -27f, 27f })
                    {
                        Vector3 from = Quaternion.AngleAxis(turn, Vector3.up) * (facing * 3.4f);
                        camera.transform.position = head + from + Vector3.up * 0.4f;
                        camera.transform.LookAt(head);
                        Render(Path.Combine(folder, $"sidestep_look_off_front_turned{turn:+0;-0}.png"), 800, 900);
                    }
                }
            }

            look.Disabled = false;
            look.FaceShareOfHead = share;
        }

        [UnityTest]
        public IEnumerator HeadLookShots()
        {
            yield return Setup();
            Vector3 right = Vector3.Cross(Vector3.up, facing);

            yield return Recentre(Vector3.zero);
            yield return Press(Vector3.zero, 0f, 2f);
            yield return Shoot("headlook_idle", facing);

            yield return Recentre(-facing * 1.5f);
            yield return Press(facing, 1.4f, 2f);
            yield return Shoot("headlook_walk", facing);

            yield return Recentre(-right * 1.2f);
            yield return Press(right, 1f, 2.4f);
            Debug.Log($"[HeadShots] sidestepping {oni.IsSideStepping}, sight {oni.SightDirection}");
            yield return Shoot("headlook_sidestep_settled", oni.SightDirection);

            // The moment the sight turns: the cone has jumped, the head is on its way.
            yield return Recentre(-right * 1.2f);
            oni.ScriptedFacing = facing;
            oni.ScriptedPress = right * 1f;
            yield return Until(() => oni.IsSideStepping && oni.PlanarVelocity.magnitude > HeavyOniCharacterView.StandingSpeed, 3f);
            yield return Seconds(0.35f);
            yield return Shoot("headlook_sidestep_turning", oni.SightDirection);
        }
    }
}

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

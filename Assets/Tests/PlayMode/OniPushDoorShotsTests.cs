using System.Collections;
using System.IO;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// By hand: renders the Standard and the Breaker pushing a door open (three-quarter from behind and from the side, at the moment the
    /// hands meet the leaf and again with the leaf well open) to PNG files (needs a graphics device, so no -nographics; folder in the
    /// HIDENSEEK_SHOTS environment variable). Looking at them is the check, not an assertion. The side view leaves the tall walls out
    /// (layer <see cref="GrayboxLayers.TallWall"/>) so the camera can stand at the door's plane.
    /// </summary>
    [Explicit("writes screenshots; run by name")]
    public class OniPushDoorShotsTests : PushDoorArenaTests
    {
        private Camera camera;
        private string folder;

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
            Debug.Log("[PushShots] " + file);
        }

        private IEnumerator Shoot(string name)
        {
            Vector3 right = Vector3.Cross(Vector3.up, toward);
            Vector3 target = oni.PhysicalPosition + toward * 0.6f + Vector3.up * 0.2f;
            camera.cullingMask = ~0;
            camera.transform.position = target - toward * 2.6f + right * 2.6f + Vector3.up * 0.9f;
            camera.transform.LookAt(target);
            yield return null;
            Render(Path.Combine(folder, name + "_threequarter.png"), 900, 1000);

            camera.cullingMask = ~(1 << GrayboxLayers.TallWall);
            camera.transform.position = target + right * 4.8f;
            camera.transform.LookAt(target);
            yield return null;
            Render(Path.Combine(folder, name + "_side.png"), 900, 1000);
        }

        [UnityTest]
        public IEnumerator PushDoorShots()
        {
            folder = System.Environment.GetEnvironmentVariable("HIDENSEEK_SHOTS") ?? Path.Combine(Application.temporaryCachePath, "shots");
            Directory.CreateDirectory(folder);
            foreach (OniArchetype kind in new[] { OniArchetype.Standard, OniArchetype.Breaker })
            {
                door = null;
                yield return DoorArena(kind);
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

                // Slowly, so the moments are easy to catch.
                oni.ScriptedPress = toward * 0.6f;
                Collider leaf = door.LeafCollider(0);
                float until = Time.time + 12f;
                yield return Until(() => oni.Hands.IsOutForDoor && animator.GetLayerWeight(HeavyOniCharacterView.PushLayer) > 0.99f, 8f);
                yield return Shoot($"push_{kind}_hands_on_leaf");
                yield return Until(() => Mathf.Abs(Mathf.DeltaAngle(0f, leaf.attachedRigidbody.rotation.eulerAngles.y)) > 40f, 8f);
                yield return Shoot($"push_{kind}_leaf_open");
                Object.Destroy(camera.gameObject);
                Object.Destroy(sun.gameObject);
            }
        }
    }
}

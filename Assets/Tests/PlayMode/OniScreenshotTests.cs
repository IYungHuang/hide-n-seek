using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// By hand: renders the heavy oni model in its real animation clips (walk, run, attack, roar) at a few moments to PNG
    /// files, to check how the armor deforms (needs a graphics device, so run without -nographics; folder in the
    /// HIDENSEEK_SHOTS environment variable). Looking at them is the check, not an assertion.
    /// </summary>
    [Explicit("writes screenshots; run by name")]
    public class OniScreenshotTests
    {
        [UnityTest]
        public IEnumerator HeavyOniClips()
        {
            string folder = System.Environment.GetEnvironmentVariable("HIDENSEEK_SHOTS") ?? Path.Combine(Application.temporaryCachePath, "shots");
            Directory.CreateDirectory(folder);
            SceneManager.SetActiveScene(SceneManager.CreateScene("OniShots"));
            yield return null;

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Characters/HeavyOni.prefab");
            GameObject oni = Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
            Animator animator = oni.GetComponentInChildren<Animator>();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.applyRootMotion = false;

            Light key = new GameObject("Key").AddComponent<Light>();
            key.type = LightType.Directional;
            key.intensity = 1.1f;
            key.transform.rotation = Quaternion.Euler(35f, 150f, 0f);
            RenderSettings.ambientLight = new Color(0.45f, 0.45f, 0.48f);
            RenderSettings.fog = false;

            Camera camera = new GameObject("ShotCamera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.55f, 0.55f, 0.55f);
            camera.fieldOfView = 35f;

            var clips = new (string state, float speed, string tag)[]
            {
                ("Locomotion", 2.5f, "walk"),
                ("Locomotion", 5f, "run"),
                ("Attack", 0f, "attack"),
                ("Roar", 0f, "roar")
            };
            var views = new (string tag, Vector3 from, Vector3 at)[]
            {
                ("front", new Vector3(1.6f, 1.5f, 4.2f), new Vector3(0f, 1.15f, 0f)),
                ("chest", new Vector3(0.5f, 1.7f, 2.2f), new Vector3(0f, 1.45f, 0f)),
                ("side", new Vector3(4.2f, 1.5f, 0.6f), new Vector3(0f, 1.15f, 0f))
            };

            foreach (var clip in clips)
            {
                foreach (float t in new[] { 0.15f, 0.4f, 0.65f, 0.9f })
                {
                    animator.SetFloat("Speed", clip.speed);
                    animator.Play(clip.state, 0, t);
                    animator.Update(0f);
                    yield return null;
                    animator.Play(clip.state, 0, t);
                    animator.Update(0f);
                    // Close-ups follow the chest bone, so a crouched or bent pose still shows the chest plate.
                    Transform chest = System.Array.Find(oni.GetComponentsInChildren<Transform>(), b => b.name == "Chest");
                    Transform head = System.Array.Find(oni.GetComponentsInChildren<Transform>(), b => b.name == "Head");
                    Debug.Log($"[OniShots] {clip.tag} {t:0.00} head-vs-chest {Quaternion.Angle(Quaternion.Inverse(chest.rotation) * head.rotation, Quaternion.identity):0.0} deg");
                    Vector3 c = chest.position;
                    Vector3 f = oni.transform.forward;
                    Vector3 r = oni.transform.right;
                    camera.transform.position = c + f * 1.5f + Vector3.up * 0.15f;
                    camera.transform.LookAt(c);
                    Render(camera, Path.Combine(folder, $"oni_{clip.tag}_{t * 100:00}_chestfront.png"));
                    camera.transform.position = c + (f + r * 0.8f).normalized * 1.6f + Vector3.up * 0.1f;
                    camera.transform.LookAt(c);
                    Render(camera, Path.Combine(folder, $"oni_{clip.tag}_{t * 100:00}_chestthreequarter.png"));
                    foreach (var view in views)
                    {
                        camera.transform.position = view.from;
                        camera.transform.LookAt(view.at);
                        Render(camera, Path.Combine(folder, $"oni_{clip.tag}_{t * 100:00}_{view.tag}.png"));
                    }
                }
            }

            Object.Destroy(oni);
        }

        private static void Render(Camera camera, string file)
        {
            RenderTexture target = new RenderTexture(900, 1000, 24);
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            Texture2D image = new Texture2D(900, 1000, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 900, 1000), 0, 0);
            image.Apply();
            RenderTexture.active = null;
            camera.targetTexture = null;
            File.WriteAllBytes(file, image.EncodeToPNG());
            Object.Destroy(image);
            target.Release();
        }
    }
}

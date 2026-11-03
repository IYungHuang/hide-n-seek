using System.Collections;
using System.IO;
using HideNSeek.Core;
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
                ("Locomotion", OniLocomotion.WalkSpeed, "walk"),
                ("Locomotion", OniLocomotion.RunSpeed, "run"),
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
                    HeavyOniCharacterView.SetWeights(animator, OniLocomotion.Mix(0f, clip.speed));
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

        /// <summary>
        /// By hand: the locomotion blend at the body's real velocities (the parameters the view would read from a body), for the
        /// user's approval of the look: a side step to the right and to the left (front view, head turned toward travel), a slow
        /// 0.5 m/s walk, and an oni pressed into a wall (no stride: idle).
        /// </summary>
        [UnityTest]
        public IEnumerator HeavyOniLocomotion()
        {
            string folder = System.Environment.GetEnvironmentVariable("HIDENSEEK_SHOTS") ?? Path.Combine(Application.temporaryCachePath, "shots");
            Directory.CreateDirectory(folder);
            SceneManager.SetActiveScene(SceneManager.CreateScene("OniShots2"));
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
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = new Vector3(0f, -0.05f, 0f);
            floor.transform.localScale = new Vector3(12f, 0.1f, 12f);
            Camera camera = new GameObject("ShotCamera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.55f, 0.55f, 0.55f);
            camera.fieldOfView = 35f;

            // (tag, right, forward m/s, camera position, look-at)
            var cases = new (string tag, float right, float forward, Vector3 from, Vector3 at)[]
            {
                ("sidestep_right_front", OniLocomotion.SideStepSpeed, 0f, new Vector3(0.6f, 1.5f, 4.4f), new Vector3(0f, 1.1f, 0f)),
                ("sidestep_right_threequarter", OniLocomotion.SideStepSpeed, 0f, new Vector3(3.2f, 1.7f, 3.0f), new Vector3(0f, 1.1f, 0f)),
                ("sidestep_left_front", -OniLocomotion.SideStepSpeed, 0f, new Vector3(-0.6f, 1.5f, 4.4f), new Vector3(0f, 1.1f, 0f)),
                ("walk05_side", 0f, 0.5f, new Vector3(4.4f, 1.4f, 0.6f), new Vector3(0f, 1.0f, 0f)),
                ("walk05_front", 0f, 0.5f, new Vector3(1.4f, 1.5f, 4.2f), new Vector3(0f, 1.1f, 0f)),
                ("pressed_against_wall_side", 0f, 0f, new Vector3(4.4f, 1.4f, 0.6f), new Vector3(0f, 1.0f, 0f)),
                // 30 degrees off the facing at 1.2 m/s (right 0.6, forward 1.04): the walk with its heading a little off.
                ("walk30_front", 1.2f * Mathf.Sin(30f * Mathf.Deg2Rad), 1.2f * Mathf.Cos(30f * Mathf.Deg2Rad), new Vector3(1.4f, 1.5f, 4.2f), new Vector3(0f, 1.1f, 0f)),
                ("walk30_side", 1.2f * Mathf.Sin(30f * Mathf.Deg2Rad), 1.2f * Mathf.Cos(30f * Mathf.Deg2Rad), new Vector3(4.4f, 1.4f, 0.6f), new Vector3(0f, 1.0f, 0f)),
                // Standing (idle legs) with its capsule against a wall, the facing 45 degrees off the wall's normal.
                ("pressed45_side", 0f, 0f, new Vector3(4.4f, 1.4f, 0.5f), new Vector3(0f, 1.0f, 0.5f)),
                ("pressed45_threequarter", 0f, 0f, new Vector3(3.2f, 1.7f, -2.6f), new Vector3(0f, 1.0f, 0.4f)),
                ("walkback_side", 0f, -OniLocomotion.WalkBackSpeed, new Vector3(4.4f, 1.4f, 0.6f), new Vector3(0f, 1.0f, 0f)),
                ("runback_side", 0f, -OniLocomotion.RunBackSpeed, new Vector3(4.4f, 1.4f, 0.6f), new Vector3(0f, 1.0f, 0f)),
                ("breaker_sidestep_right_front", OniLocomotion.SideStepSpeed, 0f, new Vector3(0.7f, 1.7f, 5.2f), new Vector3(0f, 1.3f, 0f)),
                ("breaker_sidestep_right_threequarter", OniLocomotion.SideStepSpeed, 0f, new Vector3(3.8f, 2.0f, 3.6f), new Vector3(0f, 1.3f, 0f)),
            };

            foreach (var c in cases)
            {
                // The Breaker is the same model 1.18 times larger.
                oni.transform.localScale = Vector3.one * (c.tag.StartsWith("breaker") ? OniLooks.For(OniArchetype.Breaker).Scale : 1f);
                bool wall = c.tag.StartsWith("pressed");
                bool against = c.tag.StartsWith("pressed45");
                oni.transform.rotation = Quaternion.Euler(0f, against ? 45f : 0f, 0f);
                GameObject wallObject = null;
                if (wall)
                {
                    // pressed45: the capsule's front touches the wall (its radius from the axis), the facing 45 degrees off the normal.
                    float face = against ? BodySpec.ForArchetype(OniArchetype.Standard).Radius : 1.0f;
                    wallObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    wallObject.transform.position = new Vector3(0f, 1.2f, face + 0.05f);
                    wallObject.transform.localScale = new Vector3(6f, 2.4f, 0.1f);
                }

                HeavyOniCharacterView.SetWeights(animator, OniLocomotion.Mix(c.right, c.forward));
                animator.SetFloat("LocoRate", OniLocomotion.PlaybackRate(c.right, c.forward));
                foreach (float t in new[] { 0.1f, 0.4f, 0.75f })
                {
                    animator.Play("Locomotion", 0, t);
                    animator.Update(0f);
                    yield return null;
                    animator.Play("Locomotion", 0, t);
                    animator.Update(0f);
                    camera.transform.position = c.from;
                    camera.transform.LookAt(c.at);
                    Render(camera, Path.Combine(folder, $"oni_loco_{c.tag}_{t * 100:00}.png"));
                }

                if (wallObject != null)
                {
                    Object.Destroy(wallObject);
                }
            }

            Object.Destroy(oni);
        }

        /// <summary>By hand: the Stalker's direct blend (the user's pick, 2026-11-03: the heavy oni's side step and backward clips on it).</summary>
        [UnityTest]
        public IEnumerator StalkerLocomotion()
        {
            string folder = System.Environment.GetEnvironmentVariable("HIDENSEEK_SHOTS") ?? Path.Combine(Application.temporaryCachePath, "shots");
            Directory.CreateDirectory(folder);
            SceneManager.SetActiveScene(SceneManager.CreateScene("StalkerShots"));
            yield return null;

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Characters/StalkerOni.prefab");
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
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = new Vector3(0f, -0.05f, 0f);
            floor.transform.localScale = new Vector3(12f, 0.1f, 12f);
            Camera camera = new GameObject("ShotCamera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.55f, 0.55f, 0.55f);
            camera.fieldOfView = 35f;
            OniLocomotion.Speeds sp = OniLocomotion.Stalker;
            var cases = new (string tag, float right, float forward, Vector3 from)[]
            {
                ("walk_side", 0f, sp.Walk, new Vector3(4.2f, 1.3f, 0.5f)),
                ("sidestep_right_front", sp.SideStep, 0f, new Vector3(0.6f, 1.4f, 4.2f)),
                ("sidestep_right_threequarter", sp.SideStep, 0f, new Vector3(3.0f, 1.6f, 2.9f)),
                ("walkback_side", 0f, -sp.WalkBack, new Vector3(4.2f, 1.3f, 0.5f)),
                ("runback_side", 0f, -sp.RunBack, new Vector3(4.2f, 1.3f, 0.5f)),
            };

            foreach (var c in cases)
            {
                HeavyOniCharacterView.SetWeights(animator, OniLocomotion.Mix(c.right, c.forward, sp));
                animator.SetFloat("LocoRate", OniLocomotion.PlaybackRate(c.right, c.forward, sp));
                foreach (float t in new[] { 0.1f, 0.4f, 0.75f })
                {
                    animator.Play("Locomotion", 0, t);
                    animator.Update(0f);
                    yield return null;
                    animator.Play("Locomotion", 0, t);
                    animator.Update(0f);
                    camera.transform.position = c.from;
                    camera.transform.LookAt(new Vector3(0f, 1.0f, 0f));
                    Render(camera, Path.Combine(folder, $"stalker_loco_{c.tag}_{t * 100:00}.png"));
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

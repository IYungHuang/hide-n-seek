using System.Collections;
using System.IO;
using System.Text;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// Records a scripted player from a following camera (the user's request, 2026-11-05): walking, pulling up onto a crate, an oni's real
    /// chase and grab from in front and from behind, a drag and its throw, a knockdown, an escape, the floor moving apart, and a failed grab.
    /// The body's head is switched on, which a lone player's own view never shows. Brighter than the game. JPG at <see cref="Fps"/>, scene
    /// times in thirdperson.txt. Needs a graphics device (no -nographics); folder in env HIDENSEEK_SHOTS; run by name.
    /// </summary>
    public class ThirdPersonRecordingTests : PropArenaTests
    {
        public const int Fps = 30;
        private const int W = 1280, H = 720;
        private const float Behind = 4.2f;

        private string folder;
        private int frame;
        private Camera follow;
        private RenderTexture target;
        private Texture2D image;
        private Vector3 lookAt;
        // Square to the line the onis come along, so neither body hides the other.
        private Vector3 viewFrom = new Vector3(0f, 0f, -1f);
        private float distance = Behind;
        private float rise = 1.1f;
        private Room room;
        private OniController breaker, stalker;
        private readonly StringBuilder log = new StringBuilder();

        [TearDown]
        public void RecordingTearDown()
        {
            GrayboxBootstrap.ArchetypesEnabled = false;
            GrayboxBootstrap.StartFloor = 1;
            Time.captureFramerate = 0;
        }

        [UnityTest, Explicit("records over a minute of frames; run by name with graphics"), Timeout(1500000)]
        public IEnumerator RecordPlay()
        {
            folder = System.Environment.GetEnvironmentVariable("HIDENSEEK_SHOTS");
            Assert.IsFalse(string.IsNullOrEmpty(folder), "set HIDENSEEK_SHOTS");
            Directory.CreateDirectory(folder);
            GrayboxBootstrap.ArchetypesEnabled = true;
            GrayboxBootstrap.StartFloor = 3;
            yield return PropArena(1, true);
            rig.Pressure.SetSafeSeconds(1000000f);
            room = map.Nearest(game.SpawnPosition);
            foreach (OniController each in Object.FindObjectsByType<OniController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (each.Archetype == OniArchetype.Breaker && breaker == null) breaker = each;
                else if (each.Archetype == OniArchetype.Stalker && stalker == null) stalker = each;
            }

            foreach (OniController each in Object.FindObjectsByType<OniController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                each.gameObject.SetActive(false);
            }

            foreach (SkinnedMeshRenderer skinned in rig.BodyView.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (skinned.name == "Body_Head")
                {
                    skinned.enabled = true;
                }
            }

            SetUp3rd();
            Time.captureFramerate = Fps;

            Mark("walk and run");
            Place(new Vector3(0f, 0f, -4f), Vector3.forward);
            yield return Hold(0.6f);
            input.Current.MoveY = 1f;
            yield return Hold(1.5f);
            input.Current.Sprint = true;
            yield return Hold(0.9f);
            input.Current = default;
            yield return Hold(1f);

            Mark("pull up onto a crate");
            Place(new Vector3(0f, 0f, -3.1f), Vector3.forward);
            GameObject crate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            crate.transform.localScale = Vector3.one * 1.2f;
            crate.transform.position = room.Center + new Vector3(0f, 0.6f, 0f);
            Physics.SyncTransforms();
            yield return Hold(0.5f);
            input.Current.MoveY = 0.5f;
            yield return Hold(0.55f);
            input.Current.Jump = true;
            float jumped = Time.time;
            while (!rig.Controller.Climb.IsClimbing && Time.time - jumped < 2f)
            {
                yield return Frame();
            }

            while (rig.Controller.Climb.IsClimbing)
            {
                yield return Frame();
            }

            input.Current = default;
            yield return Hold(0.8f);
            input.Current.MoveY = 1f;
            yield return Hold(1f);
            input.Current = default;
            yield return Hold(0.8f);
            Object.Destroy(crate);
            yield return Hold(0.1f);

            yield return Chase(stalker, false, false, "Stalker, in front: grab, drag, throw");
            yield return Chase(stalker, true, false, "Stalker, from behind: grab, drag, throw");
            yield return Chase(breaker, false, false, "Breaker, in front: held to a knockdown");
            yield return Chase(breaker, true, true, "Breaker, from behind: pushing free");
            Assert.IsTrue(rig.IsActive, "the scenes before the last leave the player in play:\n" + log);

            Mark("the floor moves apart");
            Place(new Vector3(0f, 0f, -2f), Vector3.forward);
            distance = 7f;
            rise = 10f;
            yield return Hold(0.5f);
            game.Reconfig.TriggerNow();
            yield return Frame();
            float moved = Time.time;
            while (game.Reconfig.Phase != ReconfigPhase.Idle && Time.time - moved < 40f)
            {
                yield return Frame();
            }

            yield return Hold(1f);
            distance = Behind;
            rise = 1.1f;

            yield return Chase(breaker, false, false, "Breaker, in front, badly hurt: the grab ends the run", true);
            yield return Hold(4f);

            Time.captureFramerate = 0;
            File.WriteAllText(Path.Combine(folder, "thirdperson.txt"), log.ToString());
            Debug.Log("THIRDPERSON\n" + log);
            Object.Destroy(image);
            target.Release();
            Object.Destroy(follow.gameObject);
        }

        private void Mark(string scene)
        {
            log.AppendLine($"{frame / (float)Fps:F1} s  {scene}");
            File.WriteAllText(Path.Combine(folder, "thirdperson.txt"), log.ToString());
        }

        private void Place(Vector3 offset, Vector3 facing)
        {
            Vector3 at = room.Center + offset;
            Teleport(rig.Controller, new Vector3(at.x, 0.05f, at.z));
            rig.transform.rotation = Quaternion.LookRotation(facing);
            rig.Controller.FaceToward(facing);
            rig.Camera.transform.localEulerAngles = new Vector3(5f, 0f, 0f);
            Physics.SyncTransforms();
            lookAt = rig.Controller.PhysicalPosition + Vector3.up;
        }

        /// <summary>The oni starts 5 m off, looking at the player, with its own brain: it comes and takes hold however it does.</summary>
        private IEnumerator Chase(OniController chaser, bool fromBehind, bool pushFree, string scene, bool hurt = false)
        {
            Mark(scene);
            Vector3 toOni = Vector3.right;
            rig.Health.ResetHealth();
            if (hurt)
            {
                rig.Health.TakeDamage(rig.Health.CurrentHealth - 10, "recording");
            }

            rig.Stamina.ResetStamina();
            Place(Vector3.zero, fromBehind ? -toOni : toOni);
            chaser.gameObject.SetActive(true);
            chaser.enabled = true;
            Animator animator = chaser.GetComponentInChildren<Animator>();
            if (animator != null)
            {
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }

            chaser.ResetOni();
            chaser.MoveTo(room.Center + toOni * 5f + Vector3.up * (chaser.CurrentHeight * 0.5f + 0.05f));
            chaser.transform.rotation = Quaternion.LookRotation(-toOni);
            Physics.SyncTransforms();
            input.Current = default;
            yield return Hold(0.4f);
            float begun = Time.time;
            while (!rig.Grab.IsBusy && rig.IsActive && Time.time - begun < 12f)
            {
                yield return Frame();
            }

            log.AppendLine($"   took hold after {Time.time - begun:F1} s: {rig.Grab.IsHolding}, from behind {rig.Grab.FromBehind}, style {rig.Grab.Style}");
            if (pushFree)
            {
                input.Current.MoveY = 1f;
                input.Current.Sprint = true;
            }

            begun = Time.time;
            while (rig.IsActive && rig.Grab.IsHolding && Time.time - begun < 9f)
            {
                yield return Frame();
            }

            // The oni runs on as it would in the game, until the body is up; a switched-off oni glides on with its arms stuck where they were.
            while (rig.IsActive && rig.Grab.IsBusy && Time.time - begun < 9f)
            {
                yield return Frame();
            }

            log.AppendLine($"   body up at {frame / (float)Fps:F1} s, oni state {chaser.LastIntent.State}, in the room {map.Nearest(chaser.PhysicalPosition) == room}");

            input.Current = default;
            log.AppendLine($"   over after {Time.time - begun:F1} s, health {rig.Health.CurrentHealth}, in play {rig.IsActive}");
            Mark("(scene over)");
            if (!rig.IsActive)
            {
                yield break;
            }

            // The oni touches nobody for a second after the body is up: long enough to see what it does with itself.
            yield return Hold(1.2f);
            chaser.enabled = false;
            chaser.gameObject.SetActive(false);
        }

        private IEnumerator Hold(float seconds)
        {
            float until = Time.time + seconds;
            while (Time.time < until)
            {
                yield return Frame();
            }
        }

        private void SetUp3rd()
        {
            GameObject sun = new GameObject("TestSun");
            Light light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 0.55f;
            light.transform.rotation = Quaternion.Euler(55f, 30f, 0f);
            RenderSettings.ambientLight = new Color(0.3f, 0.3f, 0.33f);
            RenderSettings.fog = false;
            target = new RenderTexture(W, H, 24);
            image = new Texture2D(W, H, TextureFormat.RGB24, false);
            GameObject camera = new GameObject("FollowCamera");
            follow = camera.AddComponent<Camera>();
            follow.enabled = false;
            follow.fieldOfView = 50f;
            follow.clearFlags = CameraClearFlags.SolidColor;
            follow.backgroundColor = new Color(0.05f, 0.05f, 0.07f);
            follow.targetTexture = target;
            follow.cullingMask = ~((1 << GrayboxLayers.MapWall) | (1 << GrayboxLayers.FirstViewmodel) | (1 << (GrayboxLayers.FirstViewmodel + 1)));
        }

        [DefaultExecutionOrder(11000)]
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
        private readonly MaterialPropertyBlock noHole = new MaterialPropertyBlock();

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
            if (follow == null || rig == null)
            {
                return;
            }

            Vector3 chest = rig.Controller.PhysicalPosition + Vector3.up;
            lookAt = Vector3.Lerp(lookAt, chest, 1f - Mathf.Exp(-6f / Fps));
            Vector3 away = (viewFrom * distance + Vector3.up * rise).normalized;
            float length = (viewFrom * distance + Vector3.up * rise).magnitude;
            if (Physics.SphereCast(lookAt, 0.2f, away, out RaycastHit hit, length, (1 << GrayboxLayers.TallWall) | (1 << Door.LeafLayer), QueryTriggerInteraction.Ignore))
            {
                length = Mathf.Max(1.2f, hit.distance - 0.1f);
            }

            follow.transform.position = lookAt + away * length;
            follow.transform.rotation = Quaternion.LookRotation(lookAt - follow.transform.position);
            // The owner's copy has a hole cut around the lens, for the view from inside the head; a body seen from out here has none.
            foreach (SkinnedMeshRenderer skinned in rig.BodyView.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (skinned.name == "Body" || skinned.name == "Body_Arms")
                {
                    skinned.GetPropertyBlock(noHole);
                    noHole.SetFloat("_EyeClip", 0f);
                    skinned.SetPropertyBlock(noHole);
                }
            }

            follow.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            RenderTexture.active = null;
            image.Apply();
            File.WriteAllBytes(Path.Combine(folder, $"f_{frame++:D5}.jpg"), image.EncodeToJPG(88));
        }
    }
}

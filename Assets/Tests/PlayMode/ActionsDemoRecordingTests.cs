using System.Collections;
using System.IO;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// Demo recording of standing jump, running jump, aiming/throwing an item, and installing a door jammer:
    /// left half is first-person view, right half is a third-person 3/4 camera.
    /// </summary>
    public class ActionsDemoRecordingTests
    {
        public const int Fps = 30;
        private const int W = 640, H = 360;

        private string folder;
        private int frame;
        private PlayerRig rig;
        private PlayerController player;
        private ScriptedPlayerInput scripted;
        private Camera outside;
        private RenderTexture left, right;
        private Texture2D image;
        private Shooter shooter;
        private SkinnedMeshRenderer bodyHead;
        private readonly MaterialPropertyBlock noHole = new MaterialPropertyBlock();
        private Vector3? lookAtOverride;
        private Vector3? camPosOverride;

        [TearDown]
        public void TearDown()
        {
            Time.captureFramerate = 0;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (shooter != null) Object.Destroy(shooter.gameObject);
            if (outside != null) Object.Destroy(outside.gameObject);
            if (image != null) Object.Destroy(image);
            left?.Release();
            right?.Release();
        }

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

        private IEnumerator Frame()
        {
            shooter.Shoot = ShootNow;
            yield return null;
        }

        private IEnumerator Hold(float seconds)
        {
            int count = Mathf.RoundToInt(seconds * Fps);
            for (int i = 0; i < count; i++)
            {
                yield return Frame();
            }
        }

        private void ShootNow()
        {
            Camera eyes = rig.Camera;
            bool headWasEnabled = bodyHead != null && bodyHead.enabled;
            if (bodyHead != null)
            {
                bodyHead.enabled = false;
            }

            RenderTexture previous = eyes.targetTexture;
            eyes.targetTexture = left;
            eyes.Render();
            eyes.targetTexture = previous;

            if (bodyHead != null)
            {
                bodyHead.enabled = true;
            }

            SkinnedMeshRenderer bodyArms = null;
            int armsLayer = 0;
            int bodyLayer = 0;
            if (rig.BodyView != null)
            {
                foreach (SkinnedMeshRenderer skinned in rig.BodyView.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (skinned.name == "Body")
                    {
                        bodyLayer = skinned.gameObject.layer;
                    }
                    else if (skinned.name == "Body_Arms")
                    {
                        bodyArms = skinned;
                        armsLayer = skinned.gameObject.layer;
                    }

                    if (skinned.name == "Body" || skinned.name == "Body_Arms")
                    {
                        skinned.GetPropertyBlock(noHole);
                        noHole.SetFloat("_EyeClip", 0f);
                        skinned.SetPropertyBlock(noHole);
                    }
                }
            }

            if (bodyArms != null)
            {
                bodyArms.gameObject.layer = bodyLayer;
            }

            Vector3 p = player.transform.position;
            outside.transform.position = camPosOverride ?? (p + player.transform.right * 2.3f + player.transform.forward * 1.4f + Vector3.up * 1.45f);
            outside.transform.LookAt(lookAtOverride ?? (p + Vector3.up * 1.0f));
            outside.targetTexture = right;
            outside.Render();
            outside.targetTexture = null;

            if (bodyArms != null)
            {
                bodyArms.gameObject.layer = armsLayer;
            }

            if (bodyHead != null)
            {
                bodyHead.enabled = headWasEnabled;
            }

            RenderTexture.active = left;
            image.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            RenderTexture.active = right;
            image.ReadPixels(new Rect(0, 0, W, H), W, 0);
            RenderTexture.active = null;
            image.Apply();
            File.WriteAllBytes(Path.Combine(folder, $"frame_{frame++:00000}.jpg"), image.EncodeToJPG(88));
        }

        [UnityTest, Explicit("records jump, run-jump, throw, and door-jammer demo frames"), Timeout(300000)]
        public IEnumerator RecordActionsDemo()
        {
            folder = "/tmp/actions_demo_frames";
            Directory.CreateDirectory(folder);
            foreach (string old in Directory.GetFiles(folder, "frame_*.jpg"))
            {
                File.Delete(old);
            }

            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;

            foreach (OniController oni in Object.FindObjectsByType<OniController>(FindObjectsSortMode.None))
            {
                oni.enabled = false;
            }

            rig = Object.FindFirstObjectByType<PlayerRig>();
            Assert.IsNotNull(rig, "PlayerRig found");
            player = rig.Controller;
            Assert.IsNotNull(player, "PlayerController found");
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            scripted = new ScriptedPlayerInput();
            player.InputSource = scripted;

            if (rig.BodyView != null)
            {
                foreach (SkinnedMeshRenderer skinned in rig.BodyView.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (skinned.name == "Body_Head")
                    {
                        bodyHead = skinned;
                        break;
                    }
                }
            }

            outside = new GameObject("DemoCamera").AddComponent<Camera>();
            outside.enabled = false;
            outside.fieldOfView = 55f;
            outside.cullingMask = ~((1 << GrayboxLayers.MapWall) | (1 << GrayboxLayers.FirstViewmodel) | (1 << (GrayboxLayers.FirstViewmodel + 1))
                | (1 << GrayboxLayers.SelfHands) | (1 << (GrayboxLayers.SelfHands + 1)));

            left = new RenderTexture(W, H, 24);
            right = new RenderTexture(W, H, 24);
            image = new Texture2D(W * 2, H, TextureFormat.RGB24, false);
            shooter = new GameObject("DemoShooter").AddComponent<Shooter>();
            frame = 0;
            Time.captureFramerate = Fps;

            // 1. Standing jump
            yield return Hold(0.4f);
            scripted.Current.Jump = true;
            yield return Hold(1.1f);

            // 2. Running jump
            scripted.Current.MoveY = 1f;
            yield return Hold(0.6f);
            scripted.Current.Jump = true;
            yield return Hold(1.2f);
            scripted.Current.MoveY = 0f;
            yield return Hold(0.4f);

            // 3. Aim & throw DecoyBeacon (reset to room center so external camera is unobstructed)
            GrayboxGame game = GrayboxGame.Instance;
            if (game != null)
            {
                Vector3 center = game.SpawnPosition;
                player.Rigid.position = center;
                player.transform.position = center;
                player.transform.rotation = Quaternion.identity;
                Physics.SyncTransforms();
                camPosOverride = center + Vector3.right * 2.1f + Vector3.forward * 1.1f + Vector3.up * 1.45f;
                lookAtOverride = center + Vector3.forward * 0.4f + Vector3.up * 1.1f;
            }
            if (rig.Inventory != null)
            {
                if (rig.Inventory.HasItem) rig.Inventory.Use();
                rig.Inventory.TryEquip(PickupType.DecoyBeacon);
            }
            yield return Hold(0.4f);
            scripted.Current.UseItem = true;
            scripted.Current.UseItemHeld = true;
            yield return Hold(1.0f);
            scripted.Current.UseItemHeld = false;
            yield return Hold(1.0f);

            // 3b. Running throw (UpperBody Throw while legs keep running)
            if (game != null)
            {
                Vector3 center = game.SpawnPosition;
                player.Rigid.position = center;
                player.Rigid.linearVelocity = Vector3.zero;
                player.transform.position = center;
                player.transform.rotation = Quaternion.identity;
                Physics.SyncTransforms();
            }
            camPosOverride = null;
            lookAtOverride = null;
            if (rig.Inventory != null)
            {
                if (rig.Inventory.HasItem) rig.Inventory.Use();
                rig.Inventory.TryEquip(PickupType.DecoyBeacon);
            }
            scripted.Current.MoveY = 1f;
            scripted.Current.Sprint = true;
            yield return Hold(0.45f);
            scripted.Current.UseItem = true;
            scripted.Current.UseItemHeld = true;
            yield return Hold(0.45f);
            scripted.Current.UseItemHeld = false;
            yield return Hold(0.95f);
            scripted.Current.MoveY = 0f;
            scripted.Current.Sprint = false;

            // 4. Install DoorJammer on nearest closed door
            Door targetDoor = null;
            if (game != null && game.Map != null)
            {
                Room cur = game.Map.Nearest(player.transform.position);
                float best = float.MaxValue;
                foreach (Door d in game.Map.Doors)
                {
                    if (d != null && d.gameObject.activeInHierarchy && d.IsClosed && !d.IsBarricaded && d.Kind == DoorKind.StandardSwing)
                    {
                        float dist = Vector3.Distance(d.Midpoint, cur.Center);
                        if (dist < best)
                        {
                            best = dist;
                            targetDoor = d;
                        }
                    }
                }
            }

            if (targetDoor != null)
            {
                Vector3 roomCenter = game.Map.Nearest(player.transform.position).Center;
                Vector3 toRoom = roomCenter - targetDoor.Midpoint;
                toRoom.y = 0f;
                Vector3 dir = toRoom.sqrMagnitude > 0.01f ? toRoom.normalized : -player.transform.forward;
                Vector3 spot = targetDoor.Midpoint + dir * 1.05f;
                spot.y = player.transform.position.y;
                player.Rigid.position = spot;
                player.transform.position = spot;
                Vector3 lookDir = targetDoor.Midpoint - spot;
                lookDir.y = 0f;
                player.transform.rotation = Quaternion.LookRotation(lookDir.normalized);
                Physics.SyncTransforms();

                if (rig.Inventory != null)
                {
                    if (rig.Inventory.HasItem) rig.Inventory.Use();
                    rig.Inventory.TryEquip(PickupType.DoorJammer);
                }

                camPosOverride = spot - player.transform.forward * 2.1f + player.transform.right * 1.35f + Vector3.up * 1.45f;
                lookAtOverride = (spot + targetDoor.Midpoint) * 0.5f + Vector3.up * 0.95f;
                yield return Hold(0.6f);
                scripted.Current.UseItem = true;
                yield return Hold(1.6f);
            }

            // 5. Lockpick ExitGate
            ExitGate gate = ExitGate.Instance != null ? ExitGate.Instance : Object.FindFirstObjectByType<ExitGate>();
            if (gate != null)
            {
                Vector3 gatePos = gate.transform.position;
                Vector3 standSpot = gatePos - gate.transform.forward * 1.5f;
                standSpot.y = player.transform.position.y;
                if (player.Rigid != null)
                {
                    player.Rigid.position = standSpot;
                    player.Rigid.linearVelocity = Vector3.zero;
                }
                player.transform.position = standSpot;
                Vector3 lookGate = gatePos - standSpot;
                lookGate.y = 0f;
                if (lookGate.sqrMagnitude > 0.001f)
                {
                    player.transform.rotation = Quaternion.LookRotation(lookGate.normalized);
                }
                Physics.SyncTransforms();

                rig.HairpinCount = Mathf.Max(1, rig.HairpinCount);
                camPosOverride = standSpot - player.transform.forward * 1.9f + player.transform.right * 1.4f + Vector3.up * 1.45f;
                lookAtOverride = (standSpot + gatePos) * 0.5f + Vector3.up * 1.05f;
                yield return Hold(0.4f);
                scripted.Current.Interact = true;
                yield return Hold(1.8f);
                scripted.Current.Interact = false;
            }
        }

        [UnityTest, Explicit("records LowCrawl prone demo frames"), Timeout(180000)]
        public IEnumerator RecordLowCrawlDemo()
        {
            folder = "/tmp/low_crawl_demo_frames";
            Directory.CreateDirectory(folder);
            foreach (string old in Directory.GetFiles(folder, "frame_*.jpg"))
            {
                File.Delete(old);
            }

            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;

            foreach (OniController oni in Object.FindObjectsByType<OniController>(FindObjectsSortMode.None))
            {
                oni.enabled = false;
            }

            rig = Object.FindFirstObjectByType<PlayerRig>();
            Assert.IsNotNull(rig, "PlayerRig found");
            player = rig.Controller;
            Assert.IsNotNull(player, "PlayerController found");
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            scripted = new ScriptedPlayerInput();
            player.InputSource = scripted;

            if (rig.BodyView != null)
            {
                foreach (SkinnedMeshRenderer skinned in rig.BodyView.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (skinned.name == "Body_Head")
                    {
                        bodyHead = skinned;
                        break;
                    }
                }
            }

            outside = new GameObject("DemoCamera").AddComponent<Camera>();
            outside.enabled = false;
            outside.fieldOfView = 55f;
            outside.cullingMask = ~((1 << GrayboxLayers.MapWall) | (1 << GrayboxLayers.FirstViewmodel) | (1 << (GrayboxLayers.FirstViewmodel + 1))
                | (1 << GrayboxLayers.SelfHands) | (1 << (GrayboxLayers.SelfHands + 1)));

            left = new RenderTexture(W, H, 24);
            right = new RenderTexture(W, H, 24);
            image = new Texture2D(W * 2, H, TextureFormat.RGB24, false);
            shooter = new GameObject("DemoShooter").AddComponent<Shooter>();
            frame = 0;
            Time.captureFramerate = Fps;

            GrayboxGame game = GrayboxGame.Instance;
            if (game != null)
            {
                Vector3 center = game.SpawnPosition;
                if (player.Rigid != null)
                {
                    player.Rigid.position = center;
                    player.Rigid.linearVelocity = Vector3.zero;
                }
                player.transform.position = center;
                player.transform.rotation = Quaternion.identity;
                Physics.SyncTransforms();
            }

            Animator anim = rig.BodyView != null ? rig.BodyView.GetComponentInChildren<Animator>() : null;
            Assert.IsNotNull(anim, "Animator found");
            // 1. LowCrawl forward (1.6s = 48f)
            anim.SetBool("Crawling", true);
            anim.SetBool("CrawlFast", false);
            anim.SetBool("CrawlBack", false);
            anim.SetFloat("CrawlRate", 1f);

            for (int i = 0; i < 48; i++)
            {
                Vector3 nextPos = player.transform.position + player.transform.forward * (0.62f / Fps);
                if (player.Rigid != null) player.Rigid.position = nextPos;
                player.transform.position = nextPos;
                Physics.SyncTransforms();
                camPosOverride = nextPos + player.transform.right * 2.1f + player.transform.forward * 0.9f + Vector3.up * 0.75f;
                lookAtOverride = nextPos + Vector3.up * 0.35f;
                yield return Frame();
            }

            // 2. CrawlFast sprint crawl forward (1.2s = 36f)
            anim.SetBool("CrawlFast", true);
            for (int i = 0; i < 36; i++)
            {
                Vector3 nextPos = player.transform.position + player.transform.forward * (1.35f / Fps);
                if (player.Rigid != null) player.Rigid.position = nextPos;
                player.transform.position = nextPos;
                Physics.SyncTransforms();
                camPosOverride = nextPos + player.transform.right * 2.1f + player.transform.forward * 0.9f + Vector3.up * 0.80f;
                lookAtOverride = nextPos + Vector3.up * 0.40f;
                yield return Frame();
            }

            // 3. Prone stand-up via CrouchToStand (1.5s)
            anim.SetBool("Crawling", false);
            anim.SetBool("CrawlFast", false);
            camPosOverride = player.transform.position + player.transform.right * 2.2f + player.transform.forward * 1.1f + Vector3.up * 1.1f;
            lookAtOverride = player.transform.position + Vector3.up * 0.75f;
            yield return Hold(1.5f);

            // 4. Supine CrawlBack moving backward (1.8s = 54f)
            anim.SetBool("Crawling", true);
            anim.SetBool("CrawlBack", true);
            for (int i = 0; i < 54; i++)
            {
                Vector3 nextPos = player.transform.position - player.transform.forward * (0.79f / Fps);
                if (player.Rigid != null) player.Rigid.position = nextPos;
                player.transform.position = nextPos;
                Physics.SyncTransforms();
                camPosOverride = nextPos + player.transform.right * 2.2f + player.transform.forward * 0.9f + Vector3.up * 0.75f;
                lookAtOverride = nextPos + Vector3.up * 0.30f;
                yield return Frame();
            }

            // 5. Supine stand-up via GettingUp (1.7s)
            anim.SetBool("Crawling", false);
            anim.SetBool("CrawlBack", false);
            camPosOverride = player.transform.position + player.transform.right * 2.2f + player.transform.forward * 1.1f + Vector3.up * 1.1f;
            lookAtOverride = player.transform.position + Vector3.up * 0.75f;
            yield return Hold(1.7f);
        }

        [UnityTest, Explicit("records LadderClimb and LadderClimbTop demo frames"), Timeout(180000)]
        public IEnumerator RecordLadderClimbDemo()
        {
            folder = "/tmp/ladder_climb_demo_frames";
            Directory.CreateDirectory(folder);
            foreach (string old in Directory.GetFiles(folder, "frame_*.jpg"))
            {
                File.Delete(old);
            }

            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;

            foreach (OniController oni in Object.FindObjectsByType<OniController>(FindObjectsSortMode.None))
            {
                oni.enabled = false;
            }

            rig = Object.FindFirstObjectByType<PlayerRig>();
            Assert.IsNotNull(rig, "PlayerRig found");
            player = rig.Controller;
            Assert.IsNotNull(player, "PlayerController found");
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            scripted = new ScriptedPlayerInput();
            player.InputSource = scripted;

            if (rig.BodyView != null)
            {
                foreach (SkinnedMeshRenderer skinned in rig.BodyView.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (skinned.name == "Body_Head")
                    {
                        bodyHead = skinned;
                        break;
                    }
                }
            }

            outside = new GameObject("DemoCamera").AddComponent<Camera>();
            outside.enabled = false;
            outside.fieldOfView = 55f;
            outside.cullingMask = ~((1 << GrayboxLayers.MapWall) | (1 << GrayboxLayers.FirstViewmodel) | (1 << (GrayboxLayers.FirstViewmodel + 1))
                | (1 << GrayboxLayers.SelfHands) | (1 << (GrayboxLayers.SelfHands + 1)));

            left = new RenderTexture(W, H, 24);
            right = new RenderTexture(W, H, 24);
            image = new Texture2D(W * 2, H, TextureFormat.RGB24, false);
            shooter = new GameObject("DemoShooter").AddComponent<Shooter>();
            frame = 0;
            Time.captureFramerate = Fps;

            Vector3 center = GrayboxGame.Instance != null ? GrayboxGame.Instance.SpawnPosition : player.transform.position;
            if (player.Rigid != null)
            {
                player.Rigid.useGravity = false;
                player.Rigid.position = center;
                player.Rigid.linearVelocity = Vector3.zero;
            }
            player.transform.position = center;
            player.transform.rotation = Quaternion.identity;
            Physics.SyncTransforms();

            // Build visual graybox ladder prop ahead of player
            GameObject ladder = new GameObject("DemoLadder");
            Vector3 ladderBase = center + Vector3.forward * 0.45f;
            float ladderHeight = 4.0f;
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
                rail.transform.SetParent(ladder.transform, false);
                rail.transform.position = ladderBase + Vector3.right * (side * 0.26f) + Vector3.up * (ladderHeight * 0.5f);
                rail.transform.localScale = new Vector3(0.06f, ladderHeight, 0.06f);
                Object.Destroy(rail.GetComponent<Collider>());
            }
            for (int r = 0; r < 12; r++)
            {
                GameObject rung = GameObject.CreatePrimitive(PrimitiveType.Cube);
                rung.transform.SetParent(ladder.transform, false);
                rung.transform.position = ladderBase + Vector3.up * (0.32f + r * 0.32f);
                rung.transform.localScale = new Vector3(0.52f, 0.04f, 0.04f);
                Object.Destroy(rung.GetComponent<Collider>());
            }

            Animator anim = rig.BodyView != null ? rig.BodyView.GetComponentInChildren<Animator>() : null;
            Assert.IsNotNull(anim, "Animator found");

            // Phase 1: LadderClimb loop (2.6s = 78f)
            anim.SetBool("LadderClimbing", true);
            anim.SetFloat("LadderRate", 1f);
            for (int i = 0; i < 78; i++)
            {
                Vector3 nextPos = player.transform.position + Vector3.up * (0.38f / Fps);
                if (player.Rigid != null)
                {
                    player.Rigid.position = nextPos;
                    player.Rigid.linearVelocity = Vector3.zero;
                }
                player.transform.position = nextPos;
                Physics.SyncTransforms();
                camPosOverride = nextPos + Vector3.right * 2.2f - Vector3.forward * 1.1f + Vector3.up * 0.9f;
                lookAtOverride = nextPos + Vector3.up * 1.0f;
                yield return Frame();
            }

            // Phase 2: LadderClimbTop (3.6s = 108f)
            anim.SetBool("LadderClimbing", false);
            anim.SetTrigger("LadderTopOut");
            Vector3 topStart = player.transform.position;
            for (int i = 0; i < 96; i++)
            {
                float t = i / 95f;
                Vector3 nextPos = topStart + Vector3.up * (1.6f * t) + Vector3.forward * (1.2f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.35f) / 0.65f)));
                if (player.Rigid != null)
                {
                    player.Rigid.position = nextPos;
                    player.Rigid.linearVelocity = Vector3.zero;
                }
                player.transform.position = nextPos;
                Physics.SyncTransforms();
                camPosOverride = nextPos + Vector3.right * 2.3f - Vector3.forward * 1.2f + Vector3.up * 1.1f;
                lookAtOverride = nextPos + Vector3.up * 1.0f;
                yield return Frame();
            }
            yield return Hold(0.4f);
        }
    }
}

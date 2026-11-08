using System.Collections;
using System.IO;
using System.Linq;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// By hand: renders what each player's camera sees to PNG files (needs a graphics device, so run without -nographics) and
    /// writes them to the folder in the HIDENSEEK_SHOTS environment variable. Looking at them is the check, not an assertion.
    /// </summary>
    [Explicit("writes screenshots; run by name")]
    public class BodyScreenshotTests
    {
        private PlayerRig rig;
        private ScriptedPlayerInput input;
        private string folder;

        [TearDown]
        public void TearDown()
        {
            GrayboxBootstrap.PlayerCount = 1;
            Time.captureFramerate = 0;
        }

        private IEnumerator Load(int players)
        {
            folder = System.Environment.GetEnvironmentVariable("HIDENSEEK_SHOTS") ?? Path.Combine(Application.temporaryCachePath, "shots");
            Directory.CreateDirectory(folder);
            GrayboxBootstrap.PlayerCount = players;
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;
            foreach (OniController oni in Object.FindObjectsOfType<OniController>())
            {
                oni.enabled = false;
            }

            GameObject sun = new GameObject("TestSun");
            Light light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 0.55f;
            light.transform.rotation = Quaternion.Euler(55f, 30f, 0f);
            RenderSettings.ambientLight = new Color(0.3f, 0.3f, 0.33f);
            RenderSettings.fog = false;
            rig = GrayboxGame.Instance.Players[0];
            input = new ScriptedPlayerInput();
            rig.Controller.InputSource = input;
            Time.captureFramerate = 60;
        }

        private static IEnumerator Seconds(float seconds)
        {
            float start = Time.time;
            while (Time.time - start < seconds)
            {
                yield return null;
            }
        }

        private void Shot(PlayerRig who, string file)
        {
            Camera camera = who.Camera;
            Rect rect = camera.rect;
            camera.rect = new Rect(0f, 0f, 1f, 1f);
            RenderTexture target = new RenderTexture(1280, 720, 24);
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            Texture2D image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            image.Apply();
            RenderTexture.active = null;
            camera.targetTexture = null;
            camera.rect = rect;
            File.WriteAllBytes(Path.Combine(folder, file + ".png"), image.EncodeToPNG());
            Object.Destroy(target);
            Object.Destroy(image);
        }

        private IEnumerator RunUp(PlayerRig who)
        {
            Room room = GrayboxGame.Instance.Map.Nearest(who.transform.position);
            Vector3 start = new Vector3(room.Center.x, who.transform.position.y, room.Center.z) - Vector3.forward * 5.5f;
            who.Controller.Teleport(start + Vector3.up * 0.05f);
            who.transform.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);
            Physics.SyncTransforms();
            yield return Seconds(0.7f);
        }

        /// <summary>Pulling up onto the 1.2 m crate: the player's own view and from the side at moments of the climb.</summary>
        /// <summary>Every grip in the game: the player's own view and two close views of the hand (the grips of B-034).</summary>
        [UnityTest, Explicit]
        public IEnumerator GripShots([Values(PickupType.TacticalFlashlight, PickupType.SmokeGrenade, PickupType.DecoyBeacon, PickupType.MedicalInjector, PickupType.AdrenalineShot, PickupType.FuseCell, PickupType.DoorJammer, PickupType.ManualCrank, PickupType.LockpickKit, PickupType.BlueKeycard, PickupType.Crowbar, PickupType.BreachGel)] PickupType item)
        {
            yield return Load(1);
            rig.Pressure.SetSafeSeconds(100000f);
            rig.Inventory.Slots[0] = item;
            yield return Seconds(1f);
            bool done = false;
            Animator body = rig.GetComponentInChildren<PlayerBodyView>().GetComponent<Animator>();
            LateProbe probe = new GameObject("LateProbe").AddComponent<LateProbe>();
            probe.Act = () =>
            {
                if (!done)
                {
                    done = true;
                    Shot(rig, "grip_" + item + "_own");
                    Vector3 hand = body.GetBoneTransform(HumanBodyBones.RightHand).position;
                    Vector3 right = rig.transform.right;
                    Vector3 forward = rig.transform.forward;
                    int mask = ~0;
                    ShotFrom(hand + right * 0.45f + forward * 0.05f + Vector3.up * 0.10f, hand + Vector3.up * 0.08f, "grip_" + item + "_back", mask);
                    ShotFrom(hand - right * 0.40f + forward * 0.25f + Vector3.up * 0.02f, hand + Vector3.up * 0.08f, "grip_" + item + "_palm", mask);
                }
            };
            yield return Seconds(0.1f);
            Object.Destroy(probe.gameObject);
        }

        [UnityTest, Explicit]
        public IEnumerator InjectAndThrowShots()
        {
            yield return Load(1);
            rig.Pressure.SetSafeSeconds(100000f);
            rig.Inventory.Slots[0] = PickupType.MedicalInjector;
            yield return Seconds(0.6f);
            int taken = 0;
            float[] at = { 0.2f, 0.6f };
            bool shooting = false;
            string file = "";
            LateProbe probe = new GameObject("LateProbe").AddComponent<LateProbe>();
            probe.Act = () =>
            {
                if (shooting)
                {
                    shooting = false;
                    Shot(rig, file);
                }
            };
            input.Current = new PlayerInputFrame { UseItem = true, UseItemHeld = true };
            yield return null;
            input.Current = default;
            Assert.IsTrue(rig.IsInjecting, "the pen was used");
            float start = Time.time;
            while (taken < at.Length)
            {
                if (Time.time - start >= at[taken])
                {
                    file = "inject_" + taken;
                    shooting = true;
                    taken++;
                }

                yield return null;
            }

            yield return Seconds(0.8f);
            rig.Inventory.Slots[0] = PickupType.SmokeGrenade;
            yield return Seconds(0.5f);
            input.Current = new PlayerInputFrame { UseItem = true, UseItemHeld = true };
            yield return null;
            input.Current = new PlayerInputFrame { UseItemHeld = true };
            yield return Seconds(0.3f);
            file = "throw_start";
            shooting = true;
            yield return Seconds(1.2f);
            file = "throw_full";
            shooting = true;
            yield return Seconds(0.1f);
            input.Current = default;
            yield return Seconds(0.08f);
            file = "throw_release";
            shooting = true;
            yield return Seconds(0.1f);
            Object.Destroy(probe.gameObject);
        }

        [UnityTest, Explicit]
        public IEnumerator PeekShots([Values(false, true)] bool crouched, [Values(false, true)] bool flashlight)
        {
            yield return Load(1);
            rig.Pressure.SetSafeSeconds(100000f);
            Door door = GrayboxGame.Instance.Map.Doors.Find(d => d.Kind == DoorKind.StandardSwing && !d.FacesNothing);
            rig.Controller.MoveTo(door.Midpoint - door.Normal * 0.8f + Vector3.up * 0.1f);
            rig.transform.rotation = Quaternion.LookRotation(door.Normal, Vector3.up);
            Physics.SyncTransforms();
            if (crouched)
            {
                rig.Controller.PostureState.Set(Posture.Crouch);
            }

            if (flashlight)
            {
                rig.Inventory.TryEquip(PickupType.TacticalFlashlight);
            }

            yield return Seconds(0.6f);
            input.Current = new PlayerInputFrame { Peek = true };
            yield return Seconds(2.5f);
            string tag = "peek" + (crouched ? "_crouch" : "_stand") + (flashlight ? "_torch" : "");
            bool done = false;
            LateProbe probe = new GameObject("LateProbe").AddComponent<LateProbe>();
            probe.Act = () =>
            {
                if (!done)
                {
                    done = true;
                    Shot(rig, tag + "_own");
                    Vector3 at = rig.Controller.PhysicalPosition;
                    Vector3 right = Vector3.Cross(Vector3.up, door.Normal);
                    ShotFrom(at - right * 1.6f + door.Normal * 0.2f + Vector3.up * 1.3f, at + door.Normal * 0.45f + Vector3.up * 1.1f, tag + "_side");
                }
            };
            yield return Seconds(0.1f);
            Quaternion square = rig.transform.rotation;
            foreach (float turn in new[] { -40f, 40f, -75f, 75f })
            {
                rig.transform.rotation = Quaternion.Euler(0f, turn, 0f) * square;
                yield return Seconds(0.3f);
                done = false;
                string turned = tag + "_turn" + turn;
                probe.Act = () =>
                {
                    if (!done)
                    {
                        done = true;
                        Shot(rig, turned);
                        Vector3 at = rig.Controller.PhysicalPosition;
                        Vector3 right = Vector3.Cross(Vector3.up, door.Normal);
                        ShotFrom(at - right * 1.6f + door.Normal * 0.2f + Vector3.up * 1.3f, at + door.Normal * 0.45f + Vector3.up * 1.1f, turned + "_side");
                    }
                };
                yield return Seconds(0.1f);
            }

            Object.Destroy(probe.gameObject);
        }

        /// <summary>Stepping off a floor that moves: what the eyes see and what a teammate would, as the body goes down.</summary>
        [UnityTest, Explicit]
        public IEnumerator FallShots()
        {
            GrayboxBootstrap.StartFloor = 3;
            PlayerCameraBob.Enabled = true;
            yield return Load(1);
            GrayboxBootstrap.StartFloor = 1;
            rig.Pressure.SetSafeSeconds(100000f);
            Door door = GrayboxGame.Instance.Map.Doors.Find(d => d.FacesNothing);
            Vector3 outward = door != null ? door.Normal : Vector3.forward;
            Vector3 edge = door != null ? door.Midpoint : rig.Controller.PhysicalPosition;
            Room room = GrayboxGame.Instance.Map.Nearest(edge);
            if (Vector3.Dot(outward, edge - room.Center) < 0f)
            {
                outward = -outward;
            }

            rig.Controller.MoveTo(edge + outward * 2f + Vector3.up * 0.3f);
            rig.transform.rotation = Quaternion.LookRotation(outward);
            Physics.SyncTransforms();
            float start = Time.time;
            foreach (float at in new[] { 0.3f, 0.6f, 0.9f, 1.1f })
            {
                yield return new WaitUntil(() => Time.time - start >= at);
                bool done = false;
                string tag = "fall_" + Mathf.RoundToInt(at * 100f);
                LateProbe probe = new GameObject("LateProbe").AddComponent<LateProbe>();
                probe.Act = () =>
                {
                    if (!done)
                    {
                        done = true;
                        Debug.Log($"FALLSHOT {tag} plunging {rig.Controller.IsPlunging} y {rig.Controller.PhysicalPosition.y:F2}");
                        Shot(rig, tag + "_own");
                        Vector3 from = rig.Controller.PhysicalPosition;
                        ShotFrom(from + rig.transform.right * 2.6f + Vector3.up * 1.2f, from + Vector3.up * 0.8f, tag + "_side");
                    }
                };
                yield return null;
                yield return null;
                Object.Destroy(probe.gameObject);
            }

            PlayerCameraBob.Enabled = false;
        }

        /// <summary>Dying alone: the eyes go to the floor before the tube goes dark.</summary>
        [UnityTest, Explicit]
        public IEnumerator DeathShots()
        {
            PlayerCameraBob.Enabled = true;
            yield return Load(1);
            GrayboxGame.Instance.OnPlayerDown(rig, "test");
            float start = Time.time;
            foreach (float at in new[] { 0.25f, 0.5f, 0.7f, 0.88f, 1.15f })
            {
                yield return new WaitUntil(() => Time.time - start >= at);
                bool done = false;
                string tag = "death_" + Mathf.RoundToInt(at * 100f);
                LateProbe probe = new GameObject("LateProbe").AddComponent<LateProbe>();
                probe.Act = () =>
                {
                    if (!done)
                    {
                        done = true;
                        Shot(rig, tag);
                    }
                };
                yield return null;
                yield return null;
                Object.Destroy(probe.gameObject);
            }

            PlayerCameraBob.Enabled = false;
        }

        /// <summary>
        /// A fall and a death as a teammate would see them: the whole person. The real fall (out of a door, gone at the abyss line) from beside it,
        /// a staged long fall from high up that shows both clips, and a spike death in front of the teammate's real camera.
        /// </summary>
        [UnityTest, Explicit]
        public IEnumerator FallAndDeathFromOutside()
        {
            GrayboxBootstrap.StartFloor = 3;
            yield return Load(2);
            GrayboxBootstrap.StartFloor = 1;
            PlayerRig mate = GrayboxGame.Instance.Players[1];
            rig.Pressure.SetSafeSeconds(100000f);
            mate.Pressure.SetSafeSeconds(100000f);
            int mask = ~0;
            foreach (int layer in new[] { GrayboxLayers.MapWall, 15, 16, GrayboxLayers.SelfBody, GrayboxLayers.SelfBody + 1, GrayboxLayers.SelfHands, GrayboxLayers.SelfHands + 1 })
            {
                mask &= ~(1 << layer);
            }

            Door door = GrayboxGame.Instance.Map.Doors.Find(d => d.FacesNothing);
            Vector3 edge = door != null ? door.Midpoint : rig.Controller.PhysicalPosition;
            Vector3 outward = door != null ? door.Normal : Vector3.forward;
            Room room = GrayboxGame.Instance.Map.Nearest(edge);
            if (Vector3.Dot(outward, edge - room.Center) < 0f)
            {
                outward = -outward;
            }

            Vector3 side = Vector3.Cross(Vector3.up, outward);
            // The long fall first: the round goes on, and the body is still there afterwards.
            Vector3 high = edge + outward * 8f + Vector3.up * 30f;
            rig.Controller.MoveTo(high);
            rig.transform.rotation = Quaternion.LookRotation(outward);
            Physics.SyncTransforms();
            float start = Time.time;
            foreach (float at in new[] { 0.2f, 0.5f, 0.9f, 1.3f, 1.7f, 2.1f, 2.5f })
            {
                yield return new WaitUntil(() => Time.time - start >= at);
                yield return ShootOutside("long_" + Mathf.RoundToInt(at * 100f), side * 3.2f + Vector3.up * 0.4f, mask);
            }

            yield return new WaitUntil(() => rig.Status != PlayerStatus.Alive || Time.time - start > 6f);
            Debug.Log($"FALLOUT long fall ended status {rig.Status}");
            GrayboxGame.Instance.ResetRound();
            yield return Seconds(0.3f);
            rig.Pressure.SetSafeSeconds(100000f);
            mate.Pressure.SetSafeSeconds(100000f);

            // The real one: out of the doorway and down past the abyss line, the camera staying put.
            rig.Controller.MoveTo(edge + outward * 2f + Vector3.up * 0.3f);
            rig.transform.rotation = Quaternion.LookRotation(outward);
            Physics.SyncTransforms();
            Vector3 stand = edge + outward * 10f + side * 2f + Vector3.up * 1f;
            Vector3 aim = edge + outward * 2f + Vector3.down * 2f;
            start = Time.time;
            foreach (float at in new[] { 0.3f, 0.6f, 0.9f, 1.05f, 1.25f, 1.6f, 2.2f, 3.2f })
            {
                yield return new WaitUntil(() => Time.time - start >= at);
                bool done = false;
                string tag = "real_" + Mathf.RoundToInt(at * 100f);
                LateProbe probe = new GameObject("LateProbe").AddComponent<LateProbe>();
                probe.Act = () =>
                {
                    if (!done)
                    {
                        done = true;
                        Debug.Log($"FALLOUT {tag} y {rig.Controller.PhysicalPosition.y:F2} status {rig.Status} plunging {rig.Controller.IsPlunging}");
                        ShotFrom(stand, aim, tag, mask);
                    }
                };
                yield return null;
                yield return null;
                Object.Destroy(probe.gameObject);
            }

            GrayboxGame.Instance.ResetRound();
            yield return Seconds(0.3f);
            rig.Pressure.SetSafeSeconds(100000f);
            mate.Pressure.SetSafeSeconds(100000f);

            // A death on the floor, through the teammate's own eyes.
            Vector3 centre = GrayboxGame.Instance.Map.Nearest(GrayboxGame.Instance.SpawnPosition).Center;
            rig.Controller.MoveTo(new Vector3(centre.x, rig.Controller.PhysicalPosition.y, centre.z) + Vector3.up * 0.3f);
            mate.Controller.MoveTo(new Vector3(centre.x + 3.2f, rig.Controller.PhysicalPosition.y, centre.z));
            mate.transform.rotation = Quaternion.LookRotation(Vector3.left);
            Physics.SyncTransforms();
            yield return Seconds(0.5f);
            Shot(mate, "death_mate_before");
            GrayboxGame.Instance.OnPlayerDown(rig, "test");
            start = Time.time;
            foreach (float at in new[] { 0.3f, 0.7f, 1.2f, 2f, 3.5f })
            {
                yield return new WaitUntil(() => Time.time - start >= at);
                bool done = false;
                string tag = "death_after_" + Mathf.RoundToInt(at * 100f);
                LateProbe probe = new GameObject("LateProbe").AddComponent<LateProbe>();
                probe.Act = () =>
                {
                    if (!done)
                    {
                        done = true;
                        Shot(mate, tag);
                    }
                };
                yield return null;
                yield return null;
                Object.Destroy(probe.gameObject);
            }
        }

        private IEnumerator ShootOutside(string tag, Vector3 offset, int mask)
        {
            bool done = false;
            LateProbe probe = new GameObject("LateProbe").AddComponent<LateProbe>();
            probe.Act = () =>
            {
                if (!done)
                {
                    done = true;
                    Vector3 at = rig.Controller.PhysicalPosition;
                    Animator bones = rig.Body.GetComponentInChildren<Animator>();
                    Vector3 hips = bones.GetBoneTransform(HumanBodyBones.Hips).position;
                    Debug.Log($"FALLOUT {tag} y {at.y:F2} plunging {rig.Controller.IsPlunging} transform {rig.transform.position.y - at.y:F2} lens {rig.Camera.transform.position.y - at.y:F2}"
                        + $" head {bones.GetBoneTransform(HumanBodyBones.Head).position.y - at.y:F2} hips {hips.y - at.y:F2} foot {bones.GetBoneTransform(HumanBodyBones.LeftFoot).position.y - at.y:F2}"
                        + $" root {rig.Body.transform.position.y - at.y:F2} state {bones.GetCurrentAnimatorStateInfo(0).shortNameHash == Animator.StringToHash("Plunge")}");
                    ShotFrom(hips + offset, hips, tag, mask);
                }
            };
            yield return null;
            yield return null;
            Object.Destroy(probe.gameObject);
        }

        [UnityTest, Explicit]
        public IEnumerator PickupShots()
        {
            yield return Load(1);
            rig.Pressure.SetSafeSeconds(100000f);
            rig.Controller.Frozen = true;
            Vector3 at = rig.Controller.PhysicalPosition + Vector3.up * 40f;
            PickupType[] items = { PickupType.TacticalFlashlight, PickupType.SmokeGrenade, PickupType.DecoyBeacon, PickupType.MedicalInjector, PickupType.AdrenalineShot, PickupType.LockpickKit, PickupType.FuseCell, PickupType.DoorJammer, PickupType.ManualCrank, PickupType.BlueKeycard, PickupType.RedKeycard };
            for (int i = 0; i < items.Length; i++)
            {
                PickupItem.Create(at + Vector3.right * ((i - 5) * 0.3f), items[i], null);
            }

            yield return Seconds(0.3f);
            bool done = false;
            LateProbe probe = new GameObject("LateProbe").AddComponent<LateProbe>();
            probe.Act = () =>
            {
                if (!done)
                {
                    done = true;
                    ShotFrom(at + new Vector3(0f, 0.55f, -1.6f), at + Vector3.up * 0.4f, "pickups");
                }
            };
            yield return Seconds(0.1f);
            Object.Destroy(probe.gameObject);
        }

        [UnityTest, Explicit]
        public IEnumerator ClimbShots()
        {
            yield return Load(1);
            yield return RunUp(rig);
            rig.Pressure.SetSafeSeconds(100000f);
            Vector3 feet = rig.Controller.PhysicalPosition;
            GameObject crate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            crate.transform.localScale = new Vector3(1.2f, 1.2f, 1.2f);
            crate.transform.position = new Vector3(feet.x, 0.6f, feet.z + 3.1f);
            Physics.SyncTransforms();
            input.Current.MoveY = 0.5f;
            yield return Seconds(0.55f);
            input.Current.Jump = true;
            yield return null;
            yield return null;
            input.Current.Jump = false;
            float start = Time.time;
            while (!rig.Controller.Climb.IsClimbing && Time.time - start < 2f)
            {
                yield return null;
            }

            Assert.IsTrue(rig.Controller.Climb.IsClimbing, "the climb started");
            Debug.Log("CLIMBSHOT entry " + rig.Controller.Climb.EntrySeconds);
            Animator body = rig.GetComponentInChildren<PlayerBodyView>().GetComponent<Animator>();
            int taken = 0;
            float next = rig.Controller.Climb.EntrySeconds + 0.05f;
            float ended = -1f;
            LateProbe probe = new GameObject("LateProbe").AddComponent<LateProbe>();
            probe.Act = () =>
            {
                bool climbing = rig.Controller.Climb.IsClimbing;
                float clip = climbing ? rig.Controller.Climb.ClipSeconds : next;
                if (!climbing && ended < 0f)
                {
                    ended = Time.time;
                }

                if (clip < next || taken >= 8)
                {
                    return;
                }

                next = clip + (climbing ? 0.09f : 0f);
                if (!climbing && Time.time - ended < 0.12f * (taken - 4))
                {
                    return;
                }

                Vector3 at = rig.Controller.PhysicalPosition;
                Transform cam = rig.Camera.transform;
                Debug.Log($"CLIMBSHOT clip {clip:F2} lens {cam.position - at} left {cam.InverseTransformPoint(body.GetBoneTransform(HumanBodyBones.LeftHand).position)} right {cam.InverseTransformPoint(body.GetBoneTransform(HumanBodyBones.RightHand).position)} head {cam.InverseTransformPoint(body.GetBoneTransform(HumanBodyBones.Head).position)} crate top {1.2f - at.y:F2}");
                Shot(rig, "climb_" + taken + "_own");
                ShotFrom(at + new Vector3(3.5f, 1f, 0f), at + Vector3.up * 0.8f, "climb_" + taken + "_side");
                taken++;
            };
            start = Time.time;
            while (taken < 8 && Time.time - start < 4f)
            {
                yield return null;
            }

            Object.Destroy(probe.gameObject);
        }

        /// <summary>What a grab of someone on the crate looks like from the side, per oni kind.</summary>
        [UnityTest, Explicit]
        public IEnumerator GrabOnTheCrateShots([Values(0, 1)] int which)
        {
            GrayboxBootstrap.ArchetypesEnabled = true;
            yield return Load(1);
            GrayboxBootstrap.ArchetypesEnabled = false;
            GrayboxGame game = GrayboxGame.Instance;
            game.Run.MarkGrabbed();
            rig.Pressure.SetSafeSeconds(100000f);
            OniController oni = game.Onis[which];
            foreach (OniController each in game.Onis)
            {
                each.enabled = each == oni;
                each.gameObject.SetActive(each == oni);
            }

            Room room = game.Map.Nearest(rig.Controller.PhysicalPosition);
            GameObject crate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            crate.transform.localScale = Vector3.one * 1.2f;
            crate.transform.position = room.Center + Vector3.up * 0.6f;
            rig.Controller.MoveTo(room.Center + Vector3.up * 1.22f);
            oni.MoveTo(room.Center + new Vector3(3.5f, oni.Body.Height * 0.5f + 0.05f, 0f));
            Physics.SyncTransforms();
            float start = Time.time;
            while (!rig.Grab.IsBusy && Time.time - start < 20f)
            {
                rig.Controller.transform.rotation = Quaternion.LookRotation(oni.PhysicalPosition - rig.Controller.PhysicalPosition, Vector3.up);
                yield return null;
            }

            Assert.IsTrue(rig.Grab.IsBusy, "it took the player");
            float taken = Time.time;
            Animator oniBody = oni.GetComponentInChildren<Animator>();
            foreach (float at in new[] { 0f, 0.25f, 0.6f, 1.2f, 2f, 3f })
            {
                yield return Seconds(at - (Time.time - taken));
                Vector3 p = rig.Controller.PhysicalPosition;
                Vector3 hand = oniBody.GetBoneTransform(HumanBodyBones.RightHand).position;
                Debug.Log($"GRABSHOT {oni.Archetype} +{at} pulling {rig.Grab.IsPullingDown} player feet {p} rightHand {hand} from body axis {Vector3.Distance(new Vector3(hand.x, 0f, hand.z), new Vector3(p.x, 0f, p.z)):F2} m, above feet {hand.y - p.y:F2} m");
                ShotFrom((p + oni.PhysicalPosition) * 0.5f + new Vector3(0f, 0.6f, 5.5f), (p + oni.PhysicalPosition) * 0.5f + Vector3.up * 0.2f, "crategrab_" + oni.Archetype + "_" + (int)(at * 100));
                ShotFrom(p + rig.Camera.transform.localPosition + (oni.PhysicalPosition - p).normalized * -0.2f, oni.PhysicalPosition + Vector3.up * 0.7f, "crategrabfront_" + oni.Archetype + "_" + (int)(at * 100));
            }
        }

        /// <summary>A grab on the floor: side and three-quarter views, per oni kind, with the distance from the hand to the shoulder.</summary>
        [UnityTest, Explicit]
        public IEnumerator GrabOnTheFloorShots([Values(0, 1)] int which)
        {
            GrayboxBootstrap.ArchetypesEnabled = true;
            yield return Load(1);
            GrayboxBootstrap.ArchetypesEnabled = false;
            GrayboxGame game = GrayboxGame.Instance;
            game.Run.MarkGrabbed();
            rig.Pressure.SetSafeSeconds(100000f);
            OniController oni = game.Onis[which];
            foreach (OniController each in game.Onis)
            {
                each.enabled = each == oni;
                each.gameObject.SetActive(each == oni);
            }

            Room room = game.Map.Nearest(rig.Controller.PhysicalPosition);
            rig.Controller.MoveTo(room.Center);
            rig.transform.rotation = Quaternion.LookRotation(Vector3.right, Vector3.up);
            oni.MoveTo(room.Center + new Vector3(1.2f, oni.Body.Height * 0.5f + 0.05f, 0f));
            Physics.SyncTransforms();
            yield return Seconds(0.1f);
            rig.Grab.Begin(oni, 0f);
            Assert.IsTrue(rig.Grab.IsBusy);
            yield return Seconds(0.75f);
            Animator body = oni.GetComponentInChildren<Animator>();
            Animator survivor = rig.GetComponentInChildren<PlayerBodyView>().GetComponent<Animator>();
            foreach (HumanBodyBones bone in new[] { HumanBodyBones.RightHand, HumanBodyBones.LeftHand })
            {
                Vector3 hand = body.GetBoneTransform(bone).position;
                HumanBodyBones shoulder = bone == HumanBodyBones.RightHand ? HumanBodyBones.LeftShoulder : HumanBodyBones.RightShoulder;
                Debug.Log($"GRABFLOOR {oni.Archetype} {bone} to shoulder {Vector3.Distance(hand, survivor.GetBoneTransform(shoulder).position):F2} m, hand y {hand.y:F2} shoulder y {survivor.GetBoneTransform(shoulder).position.y:F2}");
            }

            Vector3 mid = (rig.Controller.PhysicalPosition + oni.PhysicalPosition) * 0.5f;
            ShotFrom(mid + new Vector3(0f, 0.7f, 5.5f), mid + Vector3.up * 0.3f, "floorgrab_" + oni.Archetype + "_side");
            ShotFrom(mid + new Vector3(3.5f, 1.6f, 3.5f), mid + Vector3.up * 0.3f, "floorgrab_" + oni.Archetype + "_q");
        }

        /// <summary>The survivor held and dragged, from the side and through its own eyes, at moments of the grab.</summary>
        [UnityTest, Explicit]
        public IEnumerator HeldBodyShots([Values(false, true)] bool facingTheWay, [Values(false, true)] bool oniBehind)
        {
            GrayboxBootstrap.ArchetypesEnabled = true;
            yield return Load(1);
            GrayboxBootstrap.ArchetypesEnabled = false;
            GrayboxGame game = GrayboxGame.Instance;
            game.Run.MarkGrabbed();
            rig.Pressure.SetSafeSeconds(100000f);
            OniController oni = game.Onis[1];
            foreach (OniController each in game.Onis)
            {
                each.gameObject.SetActive(each == oni);
            }

            oni.enabled = true;
            Room room = game.Map.Nearest(rig.Controller.PhysicalPosition);
            rig.Controller.MoveTo(room.Center);
            oni.MoveTo(room.Center + new Vector3(1.2f, oni.Body.Height * 0.5f + 0.05f, 0f));
            Physics.SyncTransforms();
            yield return Seconds(0.1f);
            Room target = room.Neighbors[0];
            Vector3 way = target.Center - room.Center;
            way.y = 0f;
            // The drag's way against the facing, with the oni in front of or behind the body: the oni is moved to the side it should be on.
            Vector3 facing = (facingTheWay ? way : -way).normalized;
            rig.Controller.FaceToward(facing);
            oni.MoveTo(room.Center + facing * (oniBehind ? -0.95f : 0.95f) + Vector3.up * (oni.Body.Height * 0.5f + 0.05f));
            Physics.SyncTransforms();
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            oni.LastIntent = new OniIntent { State = OniState.Patrol, NextRoom = RoomMap.ToId(target) };
            Assert.IsTrue(rig.Grab.Begin(oni, 0f));
            string tag = (facingTheWay ? "forward" : "back") + (oniBehind ? "_behind" : "_front");
            float started = Time.time;
            int taken = 0;
            float[] moments = { 0.06f, 0.16f, 0.3f, 0.6f, 1.15f, 1.35f, 1.55f, 1.75f, 1.95f, 2.15f, 2.35f };
            Animator body = rig.GetComponentInChildren<PlayerBodyView>().GetComponent<Animator>();
            LateProbe probe = new GameObject("LateProbe").AddComponent<LateProbe>();
            probe.Act = () =>
            {
                if (taken >= moments.Length || Time.time - started < moments[taken])
                {
                    return;
                }

                Vector3 feet = rig.Controller.PhysicalPosition;
                Vector3 across = Vector3.Cross(Vector3.up, way.normalized);
                string name = "held_" + tag + "_" + taken;
                Debug.Log($"HELDSHOT {name} state hash {body.GetCurrentAnimatorStateInfo(0).shortNameHash} dragging {rig.Grab.Struggle != null && rig.Grab.Struggle.IsDragging} speed {rig.Controller.PlanarVelocity.magnitude:F2} eye {rig.Camera.transform.position.y - feet.y:F2} head {body.GetBoneTransform(HumanBodyBones.Head).position.y - feet.y:F2} weight {rig.BodyView.PickCameraWeight:F2} lean {rig.BodyView.LeanBlend:F2} root {rig.BodyView.transform.position.y - feet.y:F2} mode {rig.BodyView.Mode} handR {rig.Camera.transform.InverseTransformPoint(body.GetBoneTransform(HumanBodyBones.RightHand).position):F2} handL {rig.Camera.transform.InverseTransformPoint(body.GetBoneTransform(HumanBodyBones.LeftHand).position):F2} shoulderR {rig.Camera.transform.InverseTransformPoint(body.GetBoneTransform(HumanBodyBones.RightUpperArm).position):F2} eyeToOniAxis {Vector2.Distance(new Vector2(rig.Camera.transform.position.x, rig.Camera.transform.position.z), new Vector2(oni.PhysicalPosition.x, oni.PhysicalPosition.z)):F2} pitch {rig.Camera.transform.localEulerAngles.x:F0} retract {rig.BodyView.HandRetraction(0):F2}/{rig.BodyView.HandRetraction(1):F2}");
                Shot(rig, name + "_fp");
                ShotFrom(feet + across * 4f + Vector3.up * 1.1f, feet + Vector3.up * 0.9f, name + "_side");
                taken++;
            };
            while (taken < moments.Length && Time.time - started < 3f)
            {
                yield return null;
            }

            Object.Destroy(probe.gameObject);
        }


        /// <summary>Floor 3 with one wall cracked (the first the layout gives, as the kick tests do) and the player in front of it at <paramref name="along"/> metres from its face along the facing.</summary>
        private IEnumerator LoadCrackedWall(ulong seed, float along, System.Action<CrackedWall> then)
        {
            GrayboxBootstrap.StartFloor = 3;
            GrayboxBootstrap.SeedOverride = seed;
            yield return Load(1);
            GrayboxGame game = GrayboxGame.Instance;
            RoomMap map = game.Map;
            foreach (OniController each in Object.FindObjectsOfType<OniController>())
            {
                each.gameObject.SetActive(false);
            }

            rig.Pressure.SetSafeSeconds(100000f);
            ArrangedLayout layout = (ArrangedLayout)map.Layout;
            CrackedWall crack = null;
            foreach (Room room in Object.FindObjectsOfType<Room>().OrderBy(r => r.Coord.x).ThenBy(r => r.Coord.y))
            {
                RoomId id = RoomMap.ToId(room);
                for (int e = 0; e < 6 && crack == null; e++)
                {
                    ResolvedEdge edge = layout.Edges(id)[e];
                    if (edge.State == EdgeState.Wall && edge.Across.HasValue && room.Edges[e] != null && room.Edges[e].Panels != null)
                    {
                        map.RoomDoors.SetCracked(id, e, true);
                        game.Reconfig.SyncCracks();
                        crack = map.Cracks.Single(c => c.Room == room && c.LocalEdge == e);
                        crack.Dock();
                    }
                }

                if (crack != null)
                {
                    break;
                }
            }

            Assert.IsNotNull(crack, "a wall to crack");
            Vector3 at = crack.Midpoint - crack.Normal * 3f;
            rig.Controller.MoveTo(new Vector3(at.x, 0.95f, at.z));
            rig.transform.rotation = Quaternion.LookRotation(crack.Normal);
            Physics.SyncTransforms();
            yield return Seconds(0.3f);
            // Walk the body to the wanted distance along the facing.
            crack.TryAlong(rig.Controller.PhysicalPosition, rig.transform.forward, out float now);
            Vector3 stand = rig.Controller.PhysicalPosition + rig.transform.forward * (now - along);
            rig.Controller.MoveTo(new Vector3(stand.x, 0.95f, stand.z));
            Physics.SyncTransforms();
            yield return Seconds(0.3f);
            crack.TryAlong(rig.Controller.PhysicalPosition, rig.transform.forward, out now);
            Debug.Log("KICKSHOT standing " + now.ToString("F3") + " m from the wall face along the facing");
            then(crack);
        }

        /// <summary>The most forward point of the boots (the baked skin below 1.4 m) along the facing from the capsule's axis, in metres.</summary>
        private float BootFront(out float height)
        {
            height = 0f;
            float best = float.MinValue;
            Vector3 axis = rig.Controller.PhysicalPosition;
            Vector3 forward = Vector3.ProjectOnPlane(rig.transform.forward, Vector3.up).normalized;
            var mesh = new Mesh();
            foreach (SkinnedMeshRenderer skin in rig.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (skin.gameObject.name != "Body")
                {
                    continue;
                }

                skin.BakeMesh(mesh);
                foreach (Vector3 v in mesh.vertices)
                {
                    Vector3 world = skin.transform.TransformPoint(v);
                    if (world.y < rig.transform.position.y + 1.4f)
                    {
                        float ahead = Vector3.Dot(world - axis, forward);
                        if (ahead > best)
                        {
                            best = ahead;
                            height = world.y - (axis.y - rig.Controller.Body.Height * 0.5f);
                        }
                    }
                }
            }

            Object.Destroy(mesh);
            return best;
        }

        /// <summary>
        /// The kick, from the player's own eyes and from beside and in front of the body: wind-up, contact and return, empty-handed and holding the
        /// flashlight with the guard over the item or with the item kept (<see cref="PlayerBodyView.KickGuardOverItem"/>). Also logs, every frame of a
        /// cycle, how far ahead of the capsule's axis the boot reaches (KICKREACH), which is what <see cref="CrackRules.KickReach"/> is.
        /// </summary>
        [UnityTest, Explicit]
        public IEnumerator KickShots([Values(0, 1, 2)] int variant)
        {
            string[] names = { "empty", "torch_guard", "torch_kept" };
            CrackedWall crack = null;
            yield return LoadCrackedWall(51UL, CrackRules.KickReach - CrackRules.KickBand * 0.5f, c => crack = c);
            PlayerBodyView.KickGuardOverItem = variant != 2;
            if (variant > 0)
            {
                rig.Inventory.Slots[0] = PickupType.TacticalFlashlight;
            }

            yield return Seconds(0.3f);
            ScriptedPlayerInput kicker = input;
            kicker.Current = new PlayerInputFrame { Peek = true };
            string tag = "kick_" + names[variant];
            float[] at = { 0.12f, 0.28f, CrackRules.KickHitSeconds, 0.62f, 0.9f };
            string[] label = { "a_windup", "b_rise", "c_contact", "d_retract", "e_return" };
            int next = 0;
            float reach = 0f;
            float reachAt = 0f;
            float reachHeight = 0f;
            int lastCycle = -1;
            WallKick kick = rig.Kick;
            Vector3 axisAt = rig.Controller.PhysicalPosition;
            LateProbe probe = new GameObject("LateProbe").AddComponent<LateProbe>();
            probe.Act = () =>
            {
                if (!kick.IsKicking)
                {
                    return;
                }

                float t = kick.KickPhase * CrackRules.KickSeconds;
                if (kick.Cycle != lastCycle)
                {
                    lastCycle = kick.Cycle;
                    if (kick.Cycle == 2)
                    {
                        next = 0;
                        reach = 0f;
                    }
                }

                if (kick.Cycle == 2)
                {
                    float front = BootFront(out float height);
                    if (front > reach)
                    {
                        reach = front;
                        reachAt = t;
                        reachHeight = height;
                    }

                    if (next < at.Length && t >= at[next])
                    {
                        Vector3 p = rig.Controller.PhysicalPosition;
                        Vector3 right = rig.transform.right;
                        Vector3 forward = rig.transform.forward;
                        Animator bodyAnimator = rig.GetComponentInChildren<PlayerBodyView>().GetComponent<Animator>();
                        AnimatorStateInfo info = bodyAnimator.GetCurrentAnimatorStateInfo(0);
                        Transform hipsBone = bodyAnimator.GetBoneTransform(HumanBodyBones.Hips);
                        Debug.Log($"KICKSHOT {tag} {label[next]} t {t:F3} cycle {kick.Cycle} front {front:F3} lens {rig.Camera.transform.position - p} feetY {rig.transform.position.y:F2} capsuleY {p.y:F2} hipsY {hipsBone.position.y:F2} bodyY {bodyAnimator.transform.position.y:F2} state KickWall {info.IsName("KickWall")} norm {info.normalizedTime:F2} speed {rig.Controller.PlanarVelocity.magnitude:F2} grounded {rig.Controller.IsGrounded} posture {rig.Controller.Posture} plunging {rig.Controller.IsPlunging}");
                        Shot(rig, tag + "_" + label[next] + "_own");
                        ShotFrom(p - right * 3.4f + Vector3.up * 1.0f + forward * 0.3f, p + Vector3.up * 0.9f + forward * 0.3f, tag + "_" + label[next] + "_side");
                        ShotFrom(p - right * 2.1f + forward * 0.45f + Vector3.up * 1.15f, p + Vector3.up * 0.9f, tag + "_" + label[next] + "_front");
                        next++;
                    }
                }
            };
            float start = Time.time;
            while (kick.Cycle < 3 && Time.time - start < 6f && crack != null && crack.IsHittable)
            {
                yield return null;
            }

            Debug.Log($"KICKREACH {tag}: boot front reaches {reach:F3} m ahead of the capsule axis at {reachAt:F3} s into the cycle, {reachHeight:F2} m above the feet (landed {kick.Landed})");
            kicker.Current = new PlayerInputFrame();
            Object.Destroy(probe.gameObject);
            PlayerBodyView.KickGuardOverItem = true;
            GrayboxBootstrap.StartFloor = 1;
            GrayboxBootstrap.SeedOverride = null;
        }

        /// <summary>
        /// The crowbar prying a cracked wall (D-082): the authored takes <c>pry_insert</c> and <c>pry_heave</c>, both hands on the bar, its chisel in the seam. The player's own
        /// view, from beside, in front and close on the chisel, at the start of a pry, at the blow and on the way back (the end of the cycle).
        /// </summary>
        private const float PryShotPitch = 25f;

        [UnityTest, Explicit]
        public IEnumerator PryShots()
        {
            CrackedWall crack = null;
            yield return LoadCrackedWall(51UL, CrackRules.PryReach(0.5f) - CrackRules.KickBand * 0.5f, c => crack = c);
            rig.Inventory.Slots[0] = PickupType.Crowbar;
            yield return Seconds(0.3f);
            // Eyes on the chisel, as a player prying looks (the hands and bar are the body's, not the view's).
            rig.Camera.transform.localEulerAngles = new Vector3(PryShotPitch, 0f, 0f);
            input.Current = new PlayerInputFrame { Peek = true };
            string[] label = { "a_start", "b_heave", "c_back" };
            float[] at = { 0.03f, CrackRules.PryHitSeconds, 0.76f };
            int next = 0;
            WallKick kick = rig.Kick;
            LateProbe probe = new GameObject("LateProbe").AddComponent<LateProbe>();
            probe.Act = () =>
            {
                if (!kick.IsPrying || kick.Cycle != 2 || next >= at.Length)
                {
                    return;
                }

                float t = kick.PryPhase * CrackRules.PrySeconds;
                if (t >= at[next])
                {
                    Vector3 p = rig.Controller.PhysicalPosition;
                    Vector3 right = rig.transform.right;
                    Vector3 forward = rig.transform.forward;
                    string tag = "pry_" + label[next];
                    Shot(rig, tag + "_own");
                    ShotFrom(p - right * 3.0f + Vector3.up * 1.0f + forward * 0.3f, p + Vector3.up * 0.9f + forward * 0.3f, tag + "_side");
                    ShotFrom(p - right * 2.1f + forward * 0.8f + Vector3.up * 1.15f, p + Vector3.up * 0.9f, tag + "_front");
                    if (kick.TryPryTip(out Vector3 tip))
                    {
                        // Close on the chisel from the player's side, a little off the facing, and from above and behind the shoulder.
                        ShotFrom(tip - forward * 0.55f + right * 0.45f + Vector3.up * 0.1f, tip, tag + "_tip");
                        ShotFrom(p - forward * 0.9f + Vector3.up * 2.4f, tip, tag + "_above");
                    }

                    next++;
                }
            };
            float start = Time.time;
            while (next < at.Length && Time.time - start < 6f)
            {
                yield return null;
            }

            input.Current = new PlayerInputFrame();
            Object.Destroy(probe.gameObject);
            GrayboxBootstrap.StartFloor = 1;
            GrayboxBootstrap.SeedOverride = null;
        }

        /// <summary>
        /// Placing a breach gel (the user's pick, 2026-11-08, "蹲下來貼"): the player's own view at the press (the tube on the stick point), at the pinch (the left thumb and
        /// index on the ring) and at the end of the pull (the ring drawn back), and the body from outside at each. Run with HIDENSEEK_SHOTS=Logs/gel_ingame4 and graphics.
        /// </summary>
        [UnityTest, Explicit]
        public IEnumerator GelPlaceShots()
        {
            CrackedWall crack = null;
            yield return LoadCrackedWall(51UL, 0.55f, c => crack = c);
            // The view dips toward the work (PlayerBodyView.GelLookDownDegrees) through the camera bob, which the tests switch off: on for the shots.
            PlayerCameraBob.Enabled = true;
            rig.Inventory.Slots[0] = PickupType.BreachGel;
            yield return Seconds(0.3f);
            input.Current = new PlayerInputFrame { UseItem = true };
            yield return null;
            yield return null;
            input.Current = new PlayerInputFrame();
            string[] label = { "a_press", "b_pinch", "c_pull", "d_hold", "e_rise" };
            float[] at = { CrackRules.GelPressSeconds + 0.08f, CrackRules.GelPinchSeconds + 0.03f, CrackRules.GelArmSeconds - 0.02f, CrackRules.GelRiseAtSeconds - 0.03f, CrackRules.GelRiseAtSeconds + 0.4f };
            int next = 0;
            GelPlacer gel = rig.Gel;
            PlayerBodyView view = rig.BodyView;
            LateProbe probe = new GameObject("LateProbe").AddComponent<LateProbe>();
            probe.Act = () =>
            {
                if (!gel.IsSquatting || next >= at.Length || gel.Seconds < at[next])
                {
                    return;
                }

                Vector3 p = rig.Controller.PhysicalPosition;
                Vector3 right = rig.transform.right;
                Vector3 forward = rig.transform.forward;
                string tag = "gel_" + label[next];
                Shot(rig, tag + "_own");
                ShowWholeBody(rig, () =>
                {
                    ShotFrom(p - right * 2.4f + Vector3.up * 0.9f + forward * 0.3f, p + Vector3.up * 0.8f + forward * 0.3f, tag + "_side");
                    ShotFrom(p - right * 1.2f + forward * 1.0f + Vector3.up * 1.0f, p + Vector3.up * 0.7f + forward * 0.2f, tag + "_front");
                    ShotFrom(p - right * 1.6f - forward * 1.6f + Vector3.up * 1.5f, p + Vector3.up * 0.8f + forward * 0.2f, tag + "_back");
                    ShotFrom(p + Vector3.up * 3.6f - forward * 0.05f, p + Vector3.up * 0.5f, tag + "_top");
                });
                Debug.Log($"GELSHOT {tag} t {gel.Seconds:F2} pose {view?.Pose} pinch {view?.GelPinchBlend:F2} pull {view?.GelPullBlend:F2} ring {view?.GelRingShown}");
                Animator anim = view != null ? view.GetComponent<Animator>() : null;
                if (anim != null)
                {
                    Transform hips = anim.GetBoneTransform(HumanBodyBones.Hips);
                    string Local(HumanBodyBones b)
                    {
                        Transform t = anim.GetBoneTransform(b);
                        Vector3 d = t.position - hips.position;
                        return $"{b} r {Vector3.Dot(d, right):F3} u {d.y:F3} f {Vector3.Dot(d, forward):F3}";
                    }

                    Transform lknee = anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
                    Transform lmid = anim.GetBoneTransform(HumanBodyBones.LeftMiddleProximal);
                    Debug.Log($"GELBONE {tag} hipsY {hips.position.y - (p.y - rig.Controller.Body.Height / 2f):F3} | {Local(HumanBodyBones.Head)} | {Local(HumanBodyBones.LeftLowerLeg)} | {Local(HumanBodyBones.RightLowerLeg)} | {Local(HumanBodyBones.LeftHand)} | {Local(HumanBodyBones.RightHand)} | {Local(HumanBodyBones.LeftUpperArm)} | {Local(HumanBodyBones.RightUpperArm)} | lmid-knee {(lmid.position - lknee.position).magnitude:F3}");
                }
                next++;
            };
            float start = Time.time;
            while (next < at.Length && Time.time - start < 8f)
            {
                yield return null;
            }

            Object.Destroy(probe.gameObject);
            GrayboxBootstrap.StartFloor = 1;
            GrayboxBootstrap.SeedOverride = null;
        }

        /// <summary>The breach gel stuck on a crack: close up of the model on the wall, and the player's own view of it.</summary>
        [UnityTest, Explicit]
        public IEnumerator GelOnTheWallShots()
        {
            CrackedWall crack = null;
            yield return LoadCrackedWall(51UL, 0.55f, c => crack = c);
            rig.Inventory.Slots[0] = PickupType.BreachGel;
            yield return Seconds(0.3f);
            input.Current = new PlayerInputFrame { UseItem = true };
            yield return null;
            yield return null;
            input.Current = new PlayerInputFrame();
            float waitFrom = Time.time;
            while (BreachGel.All.Count == 0 && Time.time - waitFrom < 6f)
            {
                yield return null;
            }

            bool done = false;
            BreachGel gel = BreachGel.All.Single();
            LateProbe probe = new GameObject("LateProbe").AddComponent<LateProbe>();
            probe.Act = () =>
            {
                if (done || gel.Remaining > CrackRules.GelFuseSeconds - 0.5f)
                {
                    return;
                }

                done = true;
                Vector3 at = gel.StuckAt;
                Shot(rig, "gel_wall_own");
                ShotFrom(at + gel.Normal * 0.5f + Vector3.up * 0.1f, at, "gel_wall_close");
                ShotFrom(at + gel.Normal * 1.6f + rig.transform.right * 0.8f + Vector3.up * 0.5f, at, "gel_wall_wide");
            };
            yield return Seconds(1f);
            Object.Destroy(probe.gameObject);
            GrayboxBootstrap.StartFloor = 1;
            GrayboxBootstrap.SeedOverride = null;
        }

        /// <summary>Runs at the very end of LateUpdate: where the frame's camera and bones really are (a coroutine sees the controller's camera, before the eyes follow the head).</summary>
        [DefaultExecutionOrder(11000)]
        private sealed class LateProbe : MonoBehaviour
        {
            public System.Action Act;

            private void LateUpdate() => Act?.Invoke();
        }

        private void Pitch(float down) => rig.Camera.transform.localEulerAngles = new Vector3(down, 0f, 0f);


        /// <summary>
        /// Shoots the lone player's body as someone outside would see it: the head (drawn only for a teammate) shown and the hole cut around the lens
        /// closed for the length of the shots; the body view puts both back on its next frame.
        /// </summary>
        private static void ShowWholeBody(PlayerRig rig, System.Action shoot)
        {
            PlayerBodyView view = rig.BodyView;
            SkinnedMeshRenderer head = view != null ? view.HeadRenderer : null;
            bool headWas = head != null && head.enabled;
            if (head != null)
            {
                head.enabled = true;
            }

            MaterialPropertyBlock noHole = new MaterialPropertyBlock();
            if (view != null)
            {
                foreach (SkinnedMeshRenderer skinned in view.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (skinned.name == "Body" || skinned.name == "Body_Arms")
                    {
                        skinned.GetPropertyBlock(noHole);
                        noHole.SetFloat("_EyeClip", 0f);
                        skinned.SetPropertyBlock(noHole);
                    }
                }
            }

            shoot();
            if (head != null)
            {
                head.enabled = headWas;
            }
        }

        private void ShotFrom(Vector3 position, Vector3 lookAt, string file, int mask = ~0)
        {
            GameObject obj = new GameObject("ShotCam");
            Camera camera = obj.AddComponent<Camera>();
            camera.transform.position = position;
            camera.transform.rotation = Quaternion.LookRotation(lookAt - position, Vector3.up);
            camera.cullingMask = mask;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.3f, 0.35f, 0.4f);
            camera.fieldOfView = 40f;
            RenderTexture target = new RenderTexture(900, 900, 24);
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            Texture2D image = new Texture2D(900, 900, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 900, 900), 0, 0);
            image.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(folder, file + ".png"), image.EncodeToPNG());
            Object.Destroy(obj);
            Object.Destroy(target);
            Object.Destroy(image);
        }

        [UnityTest]
        public IEnumerator Orbit()
        {
            yield return Load(2);
            yield return RunUp(rig);
            // Everything the world draws, the whole person as the teammate sees it.
            int others = ~(1 << GrayboxLayers.SelfBody) & ~(1 << (GrayboxLayers.SelfBody + 1));
            Vector3 mid = rig.transform.position + Vector3.up * 0.9f;
            ShotFrom(mid + Vector3.forward * 3.2f, mid, "orbit_front", others);
            ShotFrom(mid + Vector3.right * 3.2f, mid, "orbit_side", others);
            ShotFrom(mid - Vector3.forward * 3.2f, mid, "orbit_back", others);
            ShotFrom(mid + Vector3.up * 3.5f + Vector3.forward * 0.5f, mid, "orbit_top", others);
            // What the owner draws only: headless.
            int own = ~(1 << GrayboxLayers.FirstBody) & ~(1 << (GrayboxLayers.FirstBody + 1)) & ~(1 << (GrayboxLayers.SelfBody + 1));
            ShotFrom(mid + Vector3.right * 3.2f, mid, "orbit_side_headless", own);
            input.Current.Crouch = true;
            yield return Seconds(1.0f);
            ShotFrom(mid + Vector3.right * 3.2f, mid, "orbit_crouch_side", others);
            input.Current.Crouch = true;
            yield return Seconds(1.0f);
            input.Current.MoveY = 1f;
            input.Current.Sprint = true;
            yield return Seconds(1.0f);
            input.Current.Crouch = true;
            yield return Seconds(0.2f);
            mid = rig.transform.position + Vector3.up * 0.6f;
            ShotFrom(mid + Vector3.right * 3.0f, mid, "orbit_slide_side", others);
            ShotFrom(mid + Vector3.forward * 3.0f, mid, "orbit_slide_front", others);
        }

        [UnityTest]
        public IEnumerator OwnViews()
        {
            yield return Load(1);
            yield return RunUp(rig);
            yield return Seconds(0.3f);
            Shot(rig, "own_standing");
            foreach (float pitch in new[] { 40f, 60f, 70f, 80f })
            {
                Pitch(pitch);
                yield return null;
                Shot(rig, "own_down_" + (int)pitch);
            }

            Pitch(-70f);
            yield return null;
            Shot(rig, "own_up_70");

            // Crouched.
            Pitch(0f);
            input.Current.Crouch = true;
            yield return Seconds(1.0f);
            Shot(rig, "own_crouch_level");
            Pitch(50f);
            yield return null;
            Shot(rig, "own_crouch_down50");
            input.Current.Crouch = true;
            yield return Seconds(1.0f);

            // Sprinting, then sliding.
            Pitch(0f);
            input.Current.MoveY = 1f;
            input.Current.Sprint = true;
            yield return Seconds(0.9f);
            Shot(rig, "own_sprint");
            Pitch(35f);
            yield return null;
            Shot(rig, "own_sprint_down35");
            Pitch(0f);
            input.Current.Crouch = true;
            for (int i = 0; i < 4; i++)
            {
                yield return Seconds(0.12f);
                Shot(rig, "own_slide_" + i);
            }

            Pitch(40f);
            yield return null;
            Shot(rig, "own_slide_down40");
        }


        [UnityTest]
        public IEnumerator KnockdownAndWall()
        {
            yield return Load(1);
            yield return RunUp(rig);
            // Held item about 0.4 m from a wall.
            rig.Inventory.Slot = PickupType.MedicalInjector;
            if (Physics.Raycast(rig.Camera.transform.position, Vector3.forward, out RaycastHit hit, 30f))
            {
                rig.Controller.Teleport(new Vector3(hit.point.x, rig.transform.position.y, hit.point.z - 0.28f));
                Physics.SyncTransforms();
            }

            yield return Seconds(0.7f);
            Shot(rig, "wall_item_level");
            Pitch(30f);
            yield return null;
            Shot(rig, "wall_item_down30");
            Pitch(0f);
            rig.Inventory.Slot = PickupType.None;
            yield return Seconds(0.3f);
            Shot(rig, "wall_empty");

            // Knocked down.
            yield return RunUp(rig);
            GrayboxGame.Instance.Run.MarkGrabbed();
            OniController oni = Object.FindObjectOfType<OniController>();
            oni.enabled = true;
            oni.transform.position = rig.transform.position + rig.transform.right * 1f + Vector3.up * 0.9f;
            Physics.SyncTransforms();
            rig.Grab.Begin(oni, 0f);
            float until = Time.time + 4f;
            while (Time.time < until && !rig.Grab.IsKnockedDown)
            {
                yield return null;
            }

            for (int i = 0; i < 4; i++)
            {
                yield return Seconds(0.25f);
                Pitch(i % 2 == 0 ? 0f : 50f);
                yield return null;
                Shot(rig, "knockdown_" + i + (i % 2 == 0 ? "_level" : "_down50"));
            }
        }

        [UnityTest]
        public IEnumerator DriftWithBobAndLean()
        {
            PlayerCameraBob.Enabled = true;
            yield return Load(2);
            yield return RunUp(rig);
            rig.BodyView.transform.hasChanged = false;
            Bounds sprint = new Bounds(rig.BodyView.transform.localPosition, Vector3.zero);
            input.Current.MoveY = 1f;
            input.Current.Sprint = true;
            float until = Time.time + 1.2f;
            while (Time.time < until)
            {
                yield return null;
                sprint.Encapsulate(rig.BodyView.transform.localPosition);
            }

            input.Current.MoveY = 0f;
            input.Current.Sprint = false;
            yield return Seconds(0.8f);
            Bounds still = new Bounds(rig.BodyView.transform.localPosition, Vector3.zero);
            input.Current.LeanRight = true;
            until = Time.time + 1.0f;
            while (Time.time < until)
            {
                yield return null;
                still.Encapsulate(rig.BodyView.transform.localPosition);
            }

            Debug.Log("DRIFTLOG sprint root range " + sprint.size.ToString("F3") + " lean root range " + still.size.ToString("F3"));
            PlayerCameraBob.Enabled = false;
        }


        [UnityTest]
        public IEnumerator SlideShots()
        {
            yield return Load(1);
            yield return RunUp(rig);
            input.Current.MoveY = 1f;
            input.Current.Sprint = true;
            yield return Seconds(1.0f);
            input.Current.Crouch = true;
            float start = Time.time;
            foreach (float t in new[] { 0.1f, 0.3f, 0.6f, 1.0f })
            {
                while (Time.time - start < t)
                {
                    yield return null;
                }

                foreach (float pitch in new[] { 0f, 40f })
                {
                    Pitch(pitch);
                    yield return null;
                    Debug.Log("SLIDELOG t " + t + " pitch " + pitch + " sliding " + rig.Controller.IsSliding + " min vertex dist " + MinVertexDistance() + " foot " + rig.Camera.transform.InverseTransformPoint(rig.BodyView.Bone(HumanBodyBones.LeftFoot).position).ToString("F2") + " head " + rig.Camera.transform.InverseTransformPoint(rig.BodyView.Bone(HumanBodyBones.Head).position).ToString("F2") + " hips " + rig.Camera.transform.InverseTransformPoint(rig.BodyView.Hips.position).ToString("F2"));
                    Shot(rig, "own_slide_t" + (int)(t * 10) + (pitch == 0f ? "_level" : "_down40"));
                }
            }
        }

        private float MinVertexDistance()
        {
            Mesh baked = new Mesh();
            rig.BodyView.SelfRenderer.BakeMesh(baked);
            Matrix4x4 m = rig.BodyView.SelfRenderer.transform.localToWorldMatrix;
            Vector3 eye = rig.Camera.transform.position;
            float min = float.MaxValue;
            foreach (Vector3 v in baked.vertices)
            {
                min = Mathf.Min(min, (m.MultiplyPoint3x4(v) - eye).magnitude);
            }

            Object.Destroy(baked);
            return min;
        }


        [UnityTest]
        public IEnumerator ArmPoseShots()
        {
            yield return Load(1);
            yield return RunUp(rig);
            Pitch(60f);
            yield return null;
            Shot(rig, "own_down_60");
            foreach (PickupType item in new[] { PickupType.TacticalFlashlight, PickupType.MedicalInjector, PickupType.SmokeGrenade, PickupType.ManualCrank, PickupType.LockpickKit, PickupType.BlueKeycard })
            {
                rig.Inventory.Slot = item;
                Pitch(0f);
                yield return Seconds(0.8f);
                Shot(rig, "own_item_" + item + "_level");
                Pitch(30f);
                yield return Seconds(0.15f);
                Shot(rig, "own_item_" + item + "_down30");
                if (item == PickupType.SmokeGrenade)
                {
                    Pitch(-30f);
                    yield return Seconds(0.15f);
                    Shot(rig, "own_item_SmokeGrenade_up30");
                }

                Pitch(0f);
            }

            rig.Inventory.Slot = PickupType.DecoyBeacon;
            yield return Seconds(0.5f);
            input.Current.UseItemHeld = true;
            yield return Seconds(1.3f);
            Shot(rig, "own_aim_drawn");
            input.Current.UseItemHeld = false;
            yield return Seconds(0.8f);
            rig.Inventory.Slot = PickupType.None;
            GrayboxGame.Instance.Run.MarkGrabbed();
            OniController oni = Object.FindObjectOfType<OniController>();
            oni.enabled = true;
            oni.transform.position = rig.transform.position + rig.transform.right * 1f + Vector3.up * 0.9f;
            Physics.SyncTransforms();
            rig.Grab.Begin(oni, 0f);
            yield return Seconds(0.3f);
            Shot(rig, "own_grabbed_early");
        }

        private void SetStruggle(float progress, float rate)
        {
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            typeof(GrabStruggle).GetField("<Progress>k__BackingField", flags).SetValue(rig.Grab.Struggle, progress);
            typeof(GrabStruggle).GetField("<ProgressRate>k__BackingField", flags).SetValue(rig.Grab.Struggle, rate);
        }

        /// <summary>The push following the escape, the aim winding up and the torso swaying under pinned hands (plan 3).</summary>
        [UnityTest]
        public IEnumerator PushAimAndSway()
        {
            yield return Load(1);
            yield return RunUp(rig);
            // Walking with a canister, two stride times.
            rig.Inventory.Slot = PickupType.SmokeGrenade;
            input.Current.MoveY = 1f;
            yield return Seconds(1.0f);
            Shot(rig, "walk_canister_a");
            yield return Seconds(0.23f);
            Shot(rig, "walk_canister_b");
            yield return Seconds(0.17f);
            Shot(rig, "walk_canister_c");
            input.Current.MoveY = 0f;
            yield return Seconds(0.5f);

            // The aim: held 0.2 / 0.7 / 1.2 s, then just after the release.
            rig.Inventory.Slot = PickupType.DecoyBeacon;
            yield return Seconds(0.6f);
            input.Current.UseItemHeld = true;
            yield return Seconds(0.2f);
            Shot(rig, "aim_held_0_2");
            yield return Seconds(0.5f);
            Shot(rig, "aim_held_0_7");
            yield return Seconds(0.5f);
            Shot(rig, "aim_held_1_2");
            input.Current.UseItemHeld = false;
            yield return Seconds(0.05f);
            Shot(rig, "aim_release_0_05");
            yield return Seconds(1.0f);
            rig.Inventory.Slot = PickupType.None;

            // The push: not gaining, half way and gaining, full.
            GrayboxGame.Instance.Run.MarkGrabbed();
            OniController oni = Object.FindObjectOfType<OniController>();
            oni.enabled = true;
            oni.transform.position = rig.transform.position + rig.transform.right * 1f + Vector3.up * 0.9f;
            Physics.SyncTransforms();
            rig.Grab.Begin(oni, 0f);
            rig.Grab.enabled = false;
            SetStruggle(0f, 0f);
            yield return Seconds(0.8f);
            Shot(rig, "push_progress0_notgaining");
            SetStruggle(0.5f, 1f);
            yield return Seconds(0.8f);
            Shot(rig, "push_progress05_gaining");
            SetStruggle(1f, 1f);
            yield return Seconds(0.8f);
            Shot(rig, "push_progress1_gaining");
        }

        [UnityTest]
        public IEnumerator Grips()
        {
            yield return Load(1);
            yield return RunUp(rig);
            foreach (PickupType item in new[] { PickupType.TacticalFlashlight, PickupType.MedicalInjector, PickupType.SmokeGrenade, PickupType.BlueKeycard, PickupType.LockpickKit })
            {
                rig.Inventory.Slot = item;
                yield return Seconds(0.7f);
                Pitch(0f);
                yield return null;
                Shot(rig, "own_item_" + item + "_level");
                Pitch(30f);
                yield return null;
                Shot(rig, "own_item_" + item + "_down30");
                Pitch(0f);
            }
        }

        [UnityTest]
        public IEnumerator GrabbedProgress()
        {
            yield return Load(1);
            yield return RunUp(rig);
            GrayboxGame.Instance.Run.MarkGrabbed();
            OniController oni = Object.FindObjectOfType<OniController>();
            oni.enabled = true;
            oni.transform.position = rig.transform.position + rig.transform.right * 1f + Vector3.up * 0.9f;
            Physics.SyncTransforms();
            rig.Grab.Begin(oni, 0f);
            yield return Seconds(0.3f);
            Shot(rig, "own_grabbed_early");
            input.Current.MoveX = -1f;
            float until = Time.time + 1.6f;
            while (Time.time < until && rig.Grab.IsHolding)
            {
                yield return null;
            }

            if (rig.Grab.IsHolding)
            {
                Debug.Log("GRABLOG progress " + rig.Grab.Struggle.Progress);
                Shot(rig, "own_grabbed_late");
            }
        }

        [UnityTest]
        public IEnumerator SprintShots()
        {
            yield return Load(1);
            yield return RunUp(rig);
            input.Current.MoveY = 1f;
            input.Current.Sprint = true;
            yield return Seconds(1.2f);
            // Eight shots evenly spaced over one stride (the stride phase passes 0, 1/8, ... 7/8).
            float last = rig.BodyView.StridePhase;
            int next = 0;
            while (next < 8)
            {
                yield return null;
                float phase = rig.BodyView.StridePhase;
                bool wrapped = phase < last - 0.5f;
                if (next == 0 ? wrapped : phase >= next / 8f)
                {
                    Shot(rig, "own_sprint_" + next + "_phase" + (int)(phase * 100f));
                    next++;
                }

                last = phase;
            }
        }

        [UnityTest]
        public IEnumerator SprintMateShots()
        {
            yield return Load(2);
            PlayerRig one = GrayboxGame.Instance.Players[0];
            PlayerRig two = GrayboxGame.Instance.Players[1];
            one.Controller.InputSource = input;
            Room room = GrayboxGame.Instance.Map.Nearest(one.transform.position);
            Vector3 center = new Vector3(room.Center.x, one.transform.position.y, room.Center.z);
            one.Controller.Teleport(center - Vector3.forward * 5.5f + Vector3.up * 0.05f);
            one.transform.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);
            two.Controller.Teleport(center + Vector3.right * 3f + Vector3.up * 0.05f);
            Physics.SyncTransforms();
            yield return Seconds(0.7f);
            input.Current.MoveY = 1f;
            input.Current.Sprint = true;
            yield return Seconds(1.6f);
            for (int i = 0; i < 6; i++)
            {
                Vector3 toRunner = one.transform.position - two.transform.position;
                two.transform.rotation = Quaternion.LookRotation(new Vector3(toRunner.x, 0f, toRunner.z), Vector3.up);
                yield return null;
                Shot(two, "mate_sprint_" + i);
                int others = ~(1 << GrayboxLayers.SelfBody) & ~(1 << (GrayboxLayers.SelfBody + 1));
                Vector3 mid = one.transform.position + Vector3.up * 0.9f;
                ShotFrom(mid + Vector3.right * 3.2f, mid, "mate_sprint_side_" + i, others);
                ShotFrom(mid - Vector3.right * 3.2f, mid, "mate_sprint_lside_" + i, others);
                yield return Seconds(0.09f); // six shots over one stride (about 0.53 s), so both feet go through every phase
            }

            // A walker holding an item.
            one.Controller.Teleport(center - Vector3.forward * 5.5f + Vector3.up * 0.05f);
            Physics.SyncTransforms();
            one.Inventory.Slot = PickupType.SmokeGrenade;
            input.Current.Sprint = false;
            yield return Seconds(1.2f);
            for (int i = 0; i < 2; i++)
            {
                Vector3 toRunner = one.transform.position - two.transform.position;
                two.transform.rotation = Quaternion.LookRotation(new Vector3(toRunner.x, 0f, toRunner.z), Vector3.up);
                yield return null;
                Shot(two, "mate_walk_canister_" + i);
                int others = ~(1 << GrayboxLayers.SelfBody) & ~(1 << (GrayboxLayers.SelfBody + 1));
                Vector3 mid = one.transform.position + Vector3.up * 0.9f;
                ShotFrom(mid + Vector3.right * 3.2f, mid, "mate_walk_canister_side_" + i, others);
                yield return Seconds(0.09f);
            }
        }

        [UnityTest]
        public IEnumerator MateWithItems()
        {
            yield return Load(2);
            PlayerRig one = GrayboxGame.Instance.Players[0];
            PlayerRig two = GrayboxGame.Instance.Players[1];
            Room room = GrayboxGame.Instance.Map.Nearest(one.transform.position);
            Vector3 center = new Vector3(room.Center.x, one.transform.position.y, room.Center.z);
            two.Controller.Teleport(center - Vector3.forward * 3f + Vector3.up * 0.05f);
            two.transform.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);
            one.Controller.Teleport(center + Vector3.up * 0.05f);
            one.transform.rotation = Quaternion.LookRotation(Vector3.back, Vector3.up);
            Physics.SyncTransforms();
            one.Inventory.Slot = PickupType.TacticalFlashlight;
            yield return Seconds(0.9f);
            Shot(two, "mate_flashlight_front");
            one.Inventory.Slot = PickupType.BlueKeycard;
            yield return Seconds(0.9f);
            Shot(two, "mate_card_front");
            one.transform.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);
            one.Inventory.Slot = PickupType.TacticalFlashlight;
            yield return Seconds(0.9f);
            Shot(two, "mate_flashlight_back");
        }


        [UnityTest]
        public IEnumerator ModeSwitch()
        {
            yield return Load(1);
            yield return RunUp(rig);
            foreach (float pitch in new[] { 0f, 40f })
            {
                rig.Inventory.Slot = PickupType.None;
                yield return Seconds(0.8f);
                Pitch(pitch);
                yield return null;
                rig.Inventory.Slot = PickupType.MedicalInjector;
                for (int i = 0; i < 8; i++)
                {
                    yield return null;
                    Shot(rig, "switch_on_p" + (int)pitch + "_" + i);
                }

                yield return Seconds(0.8f);
                rig.Inventory.Slot = PickupType.None;
                for (int i = 0; i < 12; i++)
                {
                    yield return null;
                    Shot(rig, "switch_off_p" + (int)pitch + "_" + i);
                }
            }
        }

        [UnityTest]
        public IEnumerator HoldingAndGrabbed()
        {
            yield return Load(1);
            yield return RunUp(rig);
            rig.Inventory.Slot = PickupType.MedicalInjector;
            yield return Seconds(0.6f);
            Shot(rig, "own_item_standing");
            Pitch(45f);
            yield return null;
            Shot(rig, "own_item_down45");
            Pitch(0f);
            input.Current.MoveY = 1f;
            input.Current.Sprint = true;
            yield return Seconds(1.0f);
            Shot(rig, "own_item_sprint");
            input.Current.MoveY = 0f;
            input.Current.Sprint = false;
            yield return Seconds(0.6f);

            rig.Inventory.Slot = PickupType.TacticalFlashlight;
            yield return Seconds(0.6f);
            Shot(rig, "own_flashlight");

            rig.Inventory.Slot = PickupType.DecoyBeacon;
            yield return Seconds(0.5f);
            input.Current.UseItemHeld = true;
            yield return Seconds(0.3f);
            Shot(rig, "own_aim_early");
            yield return Seconds(0.9f);
            Shot(rig, "own_aim_drawn");
            input.Current.UseItemHeld = false;
            yield return Seconds(0.4f);

            rig.Inventory.Slot = PickupType.None;
            GrayboxGame.Instance.Run.MarkGrabbed();
            OniController oni = Object.FindObjectOfType<OniController>();
            oni.enabled = true;
            oni.transform.position = rig.transform.position + rig.transform.right * 1f + Vector3.up * 0.9f;
            Physics.SyncTransforms();
            rig.Grab.Begin(oni, 0f);
            yield return Seconds(0.5f);
            Shot(rig, "own_grabbed");
            Pitch(40f);
            yield return null;
            Shot(rig, "own_grabbed_down40");
        }

        [UnityTest]
        public IEnumerator TeammateView()
        {
            yield return Load(2);
            PlayerRig one = GrayboxGame.Instance.Players[0];
            PlayerRig two = GrayboxGame.Instance.Players[1];
            Room room = GrayboxGame.Instance.Map.Nearest(one.transform.position);
            Vector3 center = new Vector3(room.Center.x, one.transform.position.y, room.Center.z);
            two.Controller.Teleport(center - Vector3.forward * 4f + Vector3.up * 0.05f);
            two.transform.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);
            one.Controller.Teleport(center + Vector3.up * 0.05f);
            one.transform.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);
            Physics.SyncTransforms();
            yield return Seconds(0.7f);
            Shot(two, "mate_standing_back");

            one.transform.rotation = Quaternion.LookRotation(Vector3.back, Vector3.up);
            yield return Seconds(0.3f);
            Shot(two, "mate_standing_front");

            ScriptedPlayerInput scripted = new ScriptedPlayerInput();
            one.Controller.InputSource = scripted;
            one.transform.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);
            one.Inventory.Slot = PickupType.MedicalInjector;
            scripted.Current.MoveY = 1f;
            scripted.Current.Sprint = true;
            yield return Seconds(0.5f);
            Shot(two, "mate_sprint_back");
            scripted.Current.Crouch = true;
            yield return Seconds(0.15f);
            Shot(two, "mate_slide_back");
            yield return Seconds(0.3f);
            Shot(two, "mate_slide_back2");
            scripted.Current.MoveY = 0f;
            scripted.Current.Sprint = false;
            yield return Seconds(1.2f);
            Shot(two, "mate_crouch_back");
        }
    }
}

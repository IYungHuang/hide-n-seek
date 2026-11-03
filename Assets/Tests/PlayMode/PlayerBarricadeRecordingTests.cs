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
    /// Records a player barricading a swing door and an oni coming through it (the user's request, 2026-11-03): with no prop, with
    /// a small crate carried up to the door, and with a single cylinder pushed up to it, for the floor's own Breaker and Stalker. Each frame is the player's own eyes (left)
    /// beside a fixed camera over the door on the player's side (right), JPG at <see cref="Fps"/>; the log gives the seconds the
    /// oni took from its start to its body crossing the door. Needs a graphics device (no -nographics); folder in env
    /// HIDENSEEK_SHOTS; run by name.
    /// </summary>
    public class PlayerBarricadeRecordingTests : PropArenaTests
    {
        public const int Fps = 30;
        private const int W = 960, H = 540;

        private Door door;
        private Vector3 toward;
        private Vector3 side;
        private string folder;
        private int frame;
        private Camera overview;
        private RenderTexture left, right;
        private Texture2D image;
        private readonly StringBuilder log = new StringBuilder("BARRICADE");

        [TearDown]
        public void RecordingTearDown()
        {
            PlayerCameraBob.Enabled = false;
            GrayboxBootstrap.ArchetypesEnabled = false;
            Time.captureFramerate = 0;
        }

        [UnityTest, Explicit("records about a minute of frames; run by name with graphics"), Timeout(900000)]
        public IEnumerator RecordBarricades()
        {
            folder = System.Environment.GetEnvironmentVariable("HIDENSEEK_SHOTS");
            Assert.IsFalse(string.IsNullOrEmpty(folder), "set HIDENSEEK_SHOTS");
            Directory.CreateDirectory(folder);
            PlayerCameraBob.Enabled = true;
            GrayboxBootstrap.ArchetypesEnabled = true;
            yield return PropArena(1, true);
            FindDoor();
            // No room pressure: the scenes are long, and rising spikes would toss the props about.
            rig.Pressure.SafeSeconds = 1000000f;
            OniController breaker = null, stalker = null;
            foreach (OniController each in Object.FindObjectsByType<OniController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (each.Archetype == OniArchetype.Breaker && breaker == null) breaker = each;
                else if (each.Archetype == OniArchetype.Stalker && stalker == null) stalker = each;
            }

            Assert.IsNotNull(breaker, "a Breaker on the floor");
            Assert.IsNotNull(stalker, "a Stalker on the floor");
            foreach (OniController each in new[] { breaker, stalker })
            {
                each.gameObject.SetActive(true);
                Animator animator = each.GetComponentInChildren<Animator>();
                if (animator != null) animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                oni = each;
                Park();
            }

            SetUpCameras();
            Time.captureFramerate = Fps;

            foreach (OniController runner in new[] { breaker, stalker })
            {
                oni = runner;
                string who = runner.Archetype.ToString();
                yield return Scene(who + " / none", null);
                yield return Scene(who + " / crate", PropKind.SmallCrate);
                yield return Scene(who + " / cylinder", PropKind.SingleCylinder);
            }

            Time.captureFramerate = 0;
            Debug.Log(log.ToString());
            File.WriteAllText(Path.Combine(folder, "barricade.txt"), log.ToString());
            Object.Destroy(image);
            left.Release();
            right.Release();
            Object.Destroy(overview.gameObject);
        }

        /// <summary>
        /// The carry pose in play (the user's request, 2026-11-03): a small crate picked up from the floor, carried, turned with and
        /// set down; the player's eyes left, a camera that follows the player from its right side (right).
        /// </summary>
        [UnityTest, Explicit("records about 20 s of frames; run by name with graphics"), Timeout(600000)]
        public IEnumerator RecordCarry()
        {
            folder = System.Environment.GetEnvironmentVariable("HIDENSEEK_SHOTS");
            Assert.IsFalse(string.IsNullOrEmpty(folder), "set HIDENSEEK_SHOTS");
            Directory.CreateDirectory(folder);
            PlayerCameraBob.Enabled = true;
            yield return PropArena(1);
            rig.Pressure.SafeSeconds = 1000000f;
            FindDoor();
            SetUpCameras();
            following = true;
            Time.captureFramerate = Fps;
            Vector3 start = InSpawnRoom(0f, -3f);
            Teleport(rig.Controller, new Vector3(start.x, 0.05f, start.z));
            rig.transform.rotation = Quaternion.LookRotation(Vector3.forward);
            Physics.SyncTransforms();
            PhysicalProp crate = SpawnProp(PropKind.SmallCrate, start + Vector3.forward * 1.6f);
            Pitch(15f);
            yield return Hold(1f);
            yield return WalkToward(Vector3.forward, () => Flat(crate.ClosestPoint(rig.Controller.PhysicalPosition) - rig.Controller.PhysicalPosition).magnitude > 0.85f, 3f);
            yield return PitchTo(45f, 0.6f);
            input.Current.GripHeld = true;
            yield return Hold(1.2f);
            log.Append($"\n carry: grip {rig.Grip.Mode}, pose {rig.Controller.GetComponentInChildren<PlayerBodyView>()?.Pose}");
            yield return Hold(0.5f);
            HandsOnCrate(crate, "standing, looking down");
            yield return PitchTo(65f, 0.8f);
            yield return Hold(1.0f);
            yield return PitchTo(15f, 0.6f);
            yield return WalkToward(Vector3.forward, () => true, 2.0f);
            HandsOnCrate(crate, "walking");
            yield return Turn(-90f, 1.5f);
            yield return WalkToward(Vector3.left, () => true, 1.6f);
            yield return Hold(0.6f);
            yield return PitchTo(50f, 0.8f);
            yield return Hold(0.6f);
            input.Current.GripHeld = false;
            yield return Hold(1.0f);
            input.Current.MoveY = -1f;
            yield return Hold(0.8f);
            input.Current.MoveY = 0f;
            yield return PitchTo(20f, 0.6f);
            yield return Hold(1f);
            Time.captureFramerate = 0;
            Debug.Log(log.ToString());
            File.WriteAllText(Path.Combine(folder, "carry.txt"), log.ToString());
            Object.Destroy(overview.gameObject);
        }

        private bool following;

        /// <summary>Logs where each palm (middle of the hand bone and the middle finger's root) sits in the crate's own frame.</summary>
        private void HandsOnCrate(PhysicalProp crate, string when)
        {
            Animator animator = rig.Controller.GetComponentInChildren<Animator>();
            if (animator == null) return;
            foreach (var side in new[] { (HumanBodyBones.LeftHand, HumanBodyBones.LeftMiddleProximal, "left"), (HumanBodyBones.RightHand, HumanBodyBones.RightMiddleProximal, "right") })
            {
                Transform wrist = animator.GetBoneTransform(side.Item1), knuckle = animator.GetBoneTransform(side.Item2);
                Vector3 palm = (wrist.position + knuckle.position) * 0.5f;
                Vector3 local = crate.transform.InverseTransformPoint(palm);
                log.Append($"\n {when}: {side.Item3} palm in crate frame x {local.x:F3} y {local.y:F3} z {local.z:F3} (crate x +-{PropShapes.SmallCrateHalfX}, y 0..{PropShapes.SmallCrateHeight}, z +-{PropShapes.SmallCrateHalfZ})");
            }
        }

        private IEnumerator WalkToward(Vector3 direction, System.Func<bool> keepGoing, float seconds)
        {
            rig.transform.rotation = Quaternion.LookRotation(direction);
            float until = Time.time + seconds;
            while (Time.time < until && keepGoing())
            {
                input.Current.MoveY = 1f;
                yield return Frame();
            }

            input.Current.MoveY = 0f;
        }

        private IEnumerator Turn(float degrees, float seconds)
        {
            Quaternion from = rig.transform.rotation;
            float t0 = Time.time;
            while (Time.time - t0 < seconds)
            {
                rig.transform.rotation = from * Quaternion.Euler(0f, degrees * Mathf.SmoothStep(0f, 1f, (Time.time - t0) / seconds), 0f);
                yield return Frame();
            }

            rig.transform.rotation = from * Quaternion.Euler(0f, degrees, 0f);
        }

        private IEnumerator PitchTo(float degrees, float seconds)
        {
            float from = rig.Camera.transform.localEulerAngles.x;
            if (from > 180f) from -= 360f;
            float t0 = Time.time;
            while (Time.time - t0 < seconds)
            {
                Pitch(Mathf.Lerp(from, degrees, Mathf.SmoothStep(0f, 1f, (Time.time - t0) / seconds)));
                yield return Frame();
            }

            Pitch(degrees);
        }

        private IEnumerator Scene(string name, PropKind? kind)
        {
            foreach (Door each in map.Doors)
            {
                each.ForceClose();
            }

            Park();
            input.Current = default;
            Vector3 start = door.Midpoint - toward * 4.6f;
            Teleport(rig.Controller, new Vector3(start.x, 0.05f, start.z));
            rig.transform.rotation = Quaternion.LookRotation(toward);
            Pitch(10f);
            Physics.SyncTransforms();
            PhysicalProp prop = null;
            if (kind.HasValue)
            {
                Vector3 at = door.Midpoint - toward * 3.4f;
                prop = SpawnProp(kind.Value, new Vector3(at.x, 0f, at.z), Mathf.Atan2(toward.x, toward.z) * Mathf.Rad2Deg);
            }

            yield return Hold(1f);
            if (prop != null)
            {
                // Up to the prop, take hold, and bring it to the door: a carried crate rides 0.55 m ahead, so the player stops 1.15 m from
                // the door and lets go; a cylinder is pushed until its near face is 0.25 m from the door.
                Pitch(30f);
                // Stop within the hands' reach (0.9 m) but short of the push box in front of the body (about 0.7 m), which would shove it.
                yield return Walk(() => Flat(prop.ClosestPoint(rig.Controller.PhysicalPosition) - rig.Controller.PhysicalPosition).magnitude > 0.85f, 4f);
                input.Current.GripHeld = true;
                yield return Hold(0.6f);
                log.Append($"\n {name}: prop {Ahead(prop.transform.position):F2} m in front of the door, player {Ahead(rig.Controller.PhysicalPosition):F2}, grip {rig.Grip.Mode}");
                if (kind == PropKind.SmallCrate)
                {
                    yield return Walk(() => Ahead(rig.Controller.PhysicalPosition) > 1.15f, 8f);
                }
                else
                {
                    yield return Walk(() => Ahead(prop.ClosestPoint(door.Midpoint)) > 0.25f, 12f);
                }

                yield return Hold(0.4f);
                input.Current.GripHeld = false;
                yield return Hold(0.6f);
                log.Append($", set down {Ahead(prop.ClosestPoint(door.Midpoint)):F2} m from the door");
            }

            // The player steps back to watch.
            Pitch(5f);
            input.Current.MoveY = -1f;
            yield return Hold(1.2f);
            input.Current.MoveY = 0f;
            yield return Hold(0.5f);

            // The Breaker comes from the far room at its chase speed and pushes straight through.
            Vector3 from = door.Midpoint + toward * 4f;
            oni.enabled = true;
            oni.ResetOni();
            oni.MoveTo(new Vector3(from.x, oni.CurrentHeight * 0.5f + 0.05f, from.z));
            oni.transform.rotation = Quaternion.LookRotation(-toward);
            oni.Rigid.linearVelocity = Vector3.zero;
            Physics.SyncTransforms();
            oni.ScriptedFacing = -toward;
            oni.ScriptedPress = -toward * oni.ChaseSpeed;
            float began = Time.time;
            float through = -1f;
            float maxAngle = 0f;
            while (Time.time - began < 9f)
            {
                yield return Frame();
                maxAngle = Mathf.Max(maxAngle, Mathf.Abs(door.Angle));
                float past = -Vector3.Dot(oni.PhysicalPosition - door.Midpoint, toward);
                if (through < 0f && past > 0f)
                {
                    through = Time.time - began;
                }

                if (past > 1.2f)
                {
                    oni.ScriptedPress = Vector3.zero;
                }

                if (through >= 0f && Time.time - began > through + 2.5f)
                {
                    break;
                }
            }

            string moved = prop != null ? $", prop shoved {Flat(prop.transform.position - door.Midpoint).magnitude:F2} m from the door's middle" : "";
            log.Append($"\n {name}: the oni crossed the door after {(through < 0f ? "never (9 s)" : through.ToString("F2") + " s")}, door opened to {maxAngle:F0} degrees{moved}");
            oni.ScriptedPress = null;
            oni.ScriptedFacing = null;
            Park();
            yield return Hold(0.5f);
            if (prop != null)
            {
                Object.Destroy(prop.gameObject);
            }
        }

        /// <summary>Keeps the Breaker out of the way, switched off, at the far end of the far room.</summary>
        private void Park()
        {
            oni.ScriptedPress = null;
            oni.ScriptedFacing = null;
            oni.enabled = false;
            Vector3 away = door.Midpoint + toward * 7f + side * (oni.Archetype == OniArchetype.Stalker ? 2f : -2f);
            oni.MoveTo(new Vector3(away.x, oni.CurrentHeight * 0.5f + 0.05f, away.z));
            oni.Rigid.linearVelocity = Vector3.zero;
            Physics.SyncTransforms();
        }

        /// <summary>Walks the player toward the door's middle while <paramref name="keepGoing"/> holds (at most <paramref name="seconds"/>).</summary>
        private IEnumerator Walk(System.Func<bool> keepGoing, float seconds)
        {
            float until = Time.time + seconds;
            while (Time.time < until && keepGoing())
            {
                Vector3 to = Flat(door.Midpoint - rig.Controller.PhysicalPosition);
                if (to.sqrMagnitude > 1e-4f)
                {
                    rig.transform.rotation = Quaternion.RotateTowards(rig.transform.rotation, Quaternion.LookRotation(to.normalized), 180f * Time.deltaTime);
                }

                input.Current.MoveY = 1f;
                yield return Frame();
            }

            input.Current.MoveY = 0f;
        }

        private IEnumerator Hold(float seconds)
        {
            float until = Time.time + seconds;
            while (Time.time < until)
            {
                yield return Frame();
            }
        }

        /// <summary>How far <paramref name="point"/> is in front of the door, on the player's side (m).</summary>
        private float Ahead(Vector3 point) => -Vector3.Dot(point - door.Midpoint, toward);

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        private void Pitch(float degrees)
        {
            rig.Camera.transform.localEulerAngles = new Vector3(degrees, 0f, 0f);
        }

        private void SetUpCameras()
        {
            left = new RenderTexture(W, H, 24);
            right = new RenderTexture(W, H, 24);
            image = new Texture2D(W * 2, H, TextureFormat.RGB24, false);
            var go = new GameObject("BarricadeOverview");
            overview = go.AddComponent<Camera>();
            overview.enabled = false;
            overview.fieldOfView = 55f;
            overview.nearClipPlane = 0.05f;
            overview.backgroundColor = Color.black;
            overview.clearFlags = CameraClearFlags.SolidColor;
            // Everything but the map's knee-high walls and the throw arc; the player's own body copies (self body, hands) are drawn.
            overview.cullingMask = ~((1 << GrayboxLayers.MapWall) | (1 << GrayboxLayers.FirstViewmodel) | (1 << (GrayboxLayers.FirstViewmodel + 1)));
            Vector3 floorMid = new Vector3(door.Midpoint.x, 0f, door.Midpoint.z);
            go.transform.position = floorMid - toward * 5.2f + side * 1.6f + Vector3.up * 2.8f;
            go.transform.LookAt(floorMid - toward * 1.4f + Vector3.up * 0.4f);
        }

        /// <summary>Waits a frame and writes it: the player's eyes left, the overview right.</summary>
        private IEnumerator Frame()
        {
            yield return null;
            if (following)
            {
                // From the front right of the player, at chest height, looking back at the chest and the hands.
                Transform me = rig.Controller.transform;
                Vector3 chest = rig.Controller.PhysicalPosition + Vector3.up * 1.15f;
                overview.transform.position = chest + me.forward * 0.9f + me.right * 1.9f + Vector3.up * 0.25f;
                overview.transform.LookAt(chest + me.forward * 0.2f - Vector3.up * 0.15f);
            }

            Render(rig.Camera, left, 0);
            Render(overview, right, W);
            image.Apply();
            File.WriteAllBytes(Path.Combine(folder, $"f_{frame++:D5}.jpg"), image.EncodeToJPG(85));
        }

        private void Render(Camera camera, RenderTexture target, int x)
        {
            RenderTexture before = camera.targetTexture;
            camera.targetTexture = target;
            camera.Render();
            camera.targetTexture = before;
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, W, H), x, 0);
            RenderTexture.active = null;
        }

        /// <summary>The first swing door of the spawn room, and the way a body in the spawn room pushes through it.</summary>
        private void FindDoor()
        {
            RoomId spawn = RoomMap.ToId(map.Nearest(game.SpawnPosition));
            foreach (Door each in map.Doors)
            {
                if (each.Kind != DoorKind.StandardSwing)
                {
                    continue;
                }

                if (each.RoomA.Equals(spawn) || each.RoomB.Equals(spawn))
                {
                    door = each;
                    toward = each.RoomA.Equals(spawn) ? each.Normal : -each.Normal;
                    break;
                }
            }

            Assert.IsNotNull(door, "the spawn room has a swing door");
            toward.y = 0f;
            toward.Normalize();
            side = Vector3.Cross(Vector3.up, toward);
        }
    }
}

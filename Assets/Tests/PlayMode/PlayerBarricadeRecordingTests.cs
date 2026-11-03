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
            jitterLog = new StringBuilder("frame,hips_vs_physics,hips_vs_transform,speed");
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
            float pressed = Time.time;
            yield return Hold(LiftRules.GraspSeconds + 0.05f);
            HandsOnCrate(crate, $"picking up, {Time.time - pressed:F2} s (hands should have it)");
            yield return Hold((LiftRules.StandSeconds - LiftRules.GraspSeconds) * 0.5f);
            HandsOnCrate(crate, $"picking up, {Time.time - pressed:F2} s (half way up)");
            yield return Hold(LiftRules.StandSeconds - (Time.time - pressed) + 0.3f);
            log.Append($"\n carry: grip {rig.Grip.Mode}, pose {rig.Controller.GetComponentInChildren<PlayerBodyView>()?.Pose}");
            HandsOnCrate(crate, "stood up, looking down");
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
            File.WriteAllText(Path.Combine(folder, "jitter.csv"), jitterLog.ToString());
            Object.Destroy(overview.gameObject);
        }

        private bool following;
        private StringBuilder jitterLog;

        /// <summary>
        /// Every way a player meets a prop, seen from the side (the user's request, 2026-11-03: "the interaction with things looks
        /// odd; a third-person view shows it more"): sprinting, running and walking into the gas cylinder array, pushing and dragging
        /// the single cylinder, carrying the crate, and walking and sprinting through a swing door. Logs the speed at the hit, how
        /// far the prop tilted and whether it fell. The player's eyes left, a fixed side camera right.
        /// </summary>
        [UnityTest, Explicit("records about 70 s of frames; run by name with graphics"), Timeout(900000)]
        public IEnumerator RecordInteractions()
        {
            folder = System.Environment.GetEnvironmentVariable("HIDENSEEK_SHOTS");
            Assert.IsFalse(string.IsNullOrEmpty(folder), "set HIDENSEEK_SHOTS");
            Directory.CreateDirectory(folder);
            PlayerCameraBob.Enabled = true;
            yield return PropArena(1);
            rig.Pressure.SafeSeconds = 1000000f;
            FindDoor();
            SetUpCameras();
            Time.captureFramerate = Fps;

            yield return IntoProp("sprint, array narrow side", PropKind.GasCylinder, 90f, 6.5f, false, true, false, 0f, 4f);
            yield return IntoProp("sprint, array wide side", PropKind.GasCylinder, 0f, 6.5f, false, true, false, 0f, 4f);
            yield return IntoProp("sprint from 3 m, array narrow side", PropKind.GasCylinder, 90f, 3f, false, true, false, 0f, 3f);
            yield return IntoProp("sprint from 3 m, array wide side", PropKind.GasCylinder, 0f, 3f, false, true, false, 0f, 3f);
            yield return IntoProp("run, array narrow side", PropKind.GasCylinder, 90f, 6.5f, false, false, false, 0f, 4f);
            yield return IntoProp("walk, lean on array", PropKind.GasCylinder, 90f, 2.0f, true, false, false, 0f, 4f);
            yield return IntoProp("walk, push small crate", PropKind.SmallCrate, 0f, 1.2f, true, false, false, 0f, 4f);
            yield return IntoProp("push single cylinder (grip)", PropKind.SingleCylinder, 0f, 1.2f, true, false, true, 0f, 5f);
            yield return IntoProp("drag single cylinder (grip, walk back)", PropKind.SingleCylinder, 0f, 0.9f, true, false, true, -1f, 5f);
            yield return IntoProp("carry crate", PropKind.SmallCrate, 0f, 1.2f, false, false, true, 0f, 5f);
            yield return ThroughDoor("walk through door", false);
            yield return ThroughDoor("sprint through door", true);

            Time.captureFramerate = 0;
            Debug.Log(log.ToString());
            File.WriteAllText(Path.Combine(folder, "interactions.txt"), log.ToString());
            Object.Destroy(overview.gameObject);
        }

        /// <summary>
        /// One meeting with a prop: the prop at the spawn room's middle turned <paramref name="yaw"/>, the player
        /// <paramref name="runUp"/> m short of it going +x; with <paramref name="grip"/> the grip is taken once within reach, and
        /// <paramref name="afterGrip"/> is the move then (1 on, -1 back, 0 = keep going on).
        /// </summary>
        private IEnumerator IntoProp(string name, PropKind kind, float yaw, float runUp, bool walk, bool sprint, bool grip, float afterGrip, float seconds)
        {
            if (!Wanted(name))
            {
                yield break;
            }

            input.Current = default;
            // Each meeting starts rested: a sprint before it would leave the next one winded (walk speed at the most).
            rig.Stamina.ResetStamina();
            Vector3 at = InSpawnRoom(1.5f, 0f);
            PhysicalProp prop = SpawnProp(kind, at, yaw);
            float half = Mathf.Abs(Mathf.Sin(yaw * Mathf.Deg2Rad)) > 0.5f
                ? (kind == PropKind.GasCylinder ? PropShapes.GasCylinderHalfZ : 0.3f)
                : (kind == PropKind.GasCylinder ? PropShapes.GasCylinderHalfX : 0.3f);
            Vector3 start = at - Vector3.right * (half + rig.Controller.Body.Radius + runUp);
            Teleport(rig.Controller, new Vector3(start.x, 0.05f, start.z));
            rig.transform.rotation = Quaternion.LookRotation(Vector3.right);
            Pitch(kind == PropKind.GasCylinder ? 5f : 25f);
            Physics.SyncTransforms();
            overview.transform.position = at - Vector3.right * 1.6f - Vector3.forward * 4.2f + Vector3.up * 1.5f;
            overview.transform.LookAt(at - Vector3.right * 0.9f + Vector3.up * 0.8f);
            yield return Hold(0.8f);
            input.Current.Walk = walk;
            input.Current.Sprint = sprint;
            input.Current.MoveY = 1f;
            float t0 = Time.time, hitSpeed = -1f, tilt = 0f, fastest = 0f;
            bool gripped = false;
            Vector3 from = prop.transform.position;
            float lastSpeed = 0f;
            while (Time.time - t0 < seconds)
            {
                lastSpeed = rig.Controller.PlanarVelocity.magnitude;
                fastest = Mathf.Max(fastest, lastSpeed);
                yield return Frame();
                if (hitSpeed < 0f && prop.Body.linearVelocity.magnitude + prop.Body.angularVelocity.magnitude * 0.5f > 0.05f)
                {
                    hitSpeed = lastSpeed;
                }

                tilt = Mathf.Max(tilt, Vector3.Angle(prop.transform.up, Vector3.up));
                if (grip && !gripped && Flat(prop.ClosestPoint(rig.Controller.PhysicalPosition) - rig.Controller.PhysicalPosition).magnitude < 0.85f)
                {
                    input.Current.MoveY = 0f;
                    yield return Hold(0.3f);
                    input.Current.GripHeld = true;
                    yield return Hold(0.6f);
                    gripped = true;
                    input.Current.MoveY = afterGrip == 0f ? 1f : afterGrip;
                    log.Append($"\n {name}: took hold as {rig.Grip.Mode}");
                }
            }

            input.Current = default;
            yield return Hold(1.0f);
            Vector3 moved = prop.transform.position - from;
            moved.y = 0f;
            log.Append($"\n {name}: fastest {fastest:F2} m/s, at the hit {(hitSpeed < 0f ? "never moved it" : hitSpeed.ToString("F2") + " m/s")}, tilted up to {tilt:F0} degrees, toppled {prop.IsToppled}, moved {moved.magnitude:F2} m");
            Object.Destroy(prop.gameObject);
            yield return Hold(0.3f);
        }

        /// <summary>HIDENSEEK_SCENES (optional, '|'-separated): only the meetings whose name has one of these in it.</summary>
        private static bool Wanted(string name)
        {
            string only = System.Environment.GetEnvironmentVariable("HIDENSEEK_SCENES");
            return string.IsNullOrEmpty(only) || System.Array.Exists(only.Split('|'), part => name.Contains(part));
        }

        private IEnumerator ThroughDoor(string name, bool sprint)
        {
            if (!Wanted(name))
            {
                yield break;
            }

            foreach (Door each in map.Doors)
            {
                each.ForceClose();
            }

            input.Current = default;
            rig.Stamina.ResetStamina();
            Vector3 start = door.Midpoint - toward * 6f;
            Teleport(rig.Controller, new Vector3(start.x, 0.05f, start.z));
            rig.transform.rotation = Quaternion.LookRotation(toward);
            Pitch(5f);
            Physics.SyncTransforms();
            Vector3 floorMid = new Vector3(door.Midpoint.x, 0f, door.Midpoint.z);
            overview.transform.position = floorMid - toward * 3.0f + side * 3.6f + Vector3.up * 1.7f;
            overview.transform.LookAt(floorMid - toward * 0.6f + Vector3.up * 0.9f);
            yield return Hold(0.8f);
            input.Current.Sprint = sprint;
            input.Current.MoveY = 1f;
            float t0 = Time.time, maxAngle = 0f, slowest = 99f, fastest = 0f;
            bool reached = false;
            while (Time.time - t0 < 4.5f && Ahead(rig.Controller.PhysicalPosition) > -2.0f)
            {
                yield return Frame();
                float v = rig.Controller.PlanarVelocity.magnitude;
                fastest = Mathf.Max(fastest, v);
                if (Ahead(rig.Controller.PhysicalPosition) < 1.0f) reached = true;
                if (reached && Ahead(rig.Controller.PhysicalPosition) > -0.5f) slowest = Mathf.Min(slowest, v);
                maxAngle = Mathf.Max(maxAngle, Mathf.Abs(door.Angle));
            }

            input.Current = default;
            yield return Hold(1.0f);
            log.Append($"\n {name}: fastest {fastest:F2} m/s, slowest in the doorway {slowest:F2} m/s, door opened to {maxAngle:F0} degrees, through {Ahead(rig.Controller.PhysicalPosition) < 0f}");
        }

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
                foreach (var tip in new[] { HumanBodyBones.LeftIndexDistal, HumanBodyBones.LeftMiddleDistal, HumanBodyBones.LeftLittleDistal, HumanBodyBones.LeftThumbDistal,
                    HumanBodyBones.RightIndexDistal, HumanBodyBones.RightMiddleDistal, HumanBodyBones.RightLittleDistal, HumanBodyBones.RightThumbDistal })
                {
                    if (tip.ToString().StartsWith("Left") != (side.Item3 == "left")) continue;
                    Transform t = animator.GetBoneTransform(tip);
                    if (t == null) continue;
                    Vector3 l = crate.transform.InverseTransformPoint(t.position);
                    log.Append($"\n    {tip} x {l.x:F3} y {l.y:F3} z {l.z:F3}");
                }
            }

            PlayerBodyView view = rig.Controller.GetComponentInChildren<PlayerBodyView>();
            Animator anim = rig.Controller.GetComponentInChildren<Animator>();
            if (anim != null)
            {
                Vector3 sh = (anim.GetBoneTransform(HumanBodyBones.LeftUpperArm).position + anim.GetBoneTransform(HumanBodyBones.RightUpperArm).position) * 0.5f;
                AnimatorStateInfo st = anim.GetCurrentAnimatorStateInfo(0);
                log.Append($"\n  lift {rig.Grip.LiftSeconds:F2} s (lifting {rig.Grip.IsLifting}), crate centre {crate.Body.worldCenterOfMass.y:F3} m up, shoulders {sh.y:F3} m up and {Vector3.Dot(sh - rig.Controller.PhysicalPosition, rig.transform.forward):F3} ahead, state PickUp {st.IsName("PickUp")} at {st.normalizedTime:F2}");
            }

            if (view != null) log.Append($"\n  frame {frame} beyond reach: right {view.CarryShort[0]:F3} m, left {view.CarryShort[1]:F3} m; crate yaw against the body {Mathf.DeltaAngle(rig.transform.eulerAngles.y, crate.transform.eulerAngles.y):F1} deg, crate tilt {Vector3.Angle(crate.transform.up, Vector3.up):F1} deg, crate centre across {Vector3.Dot(crate.Body.worldCenterOfMass - rig.Controller.PhysicalPosition, rig.transform.right):F3} m");
            // How much of the drawn arms' skin is inside the crate's box, and how deep.
            Bounds box = new Bounds(new Vector3(0f, PropShapes.SmallCrateHeight * 0.5f, 0f), new Vector3(PropShapes.SmallCrateHalfX * 2f, PropShapes.SmallCrateHeight, PropShapes.SmallCrateHalfZ * 2f));
            foreach (SkinnedMeshRenderer skin in rig.Controller.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!skin.name.StartsWith("Body_Arms")) continue;
                var baked = new Mesh();
                skin.BakeMesh(baked, true);
                Vector3[] verts = baked.vertices;
                int inside = 0;
                float deepest = 0f;
                foreach (Vector3 v in verts)
                {
                    Vector3 l = crate.transform.InverseTransformPoint(skin.transform.TransformPoint(v));
                    if (!box.Contains(l)) continue;
                    inside++;
                    float d = Mathf.Min(box.max.x - l.x, l.x - box.min.x, box.max.y - l.y, l.y - box.min.y, Mathf.Min(box.max.z - l.z, l.z - box.min.z));
                    deepest = Mathf.Max(deepest, d);
                }

                log.Append($"\n  {skin.name}: {inside} of {verts.Length} skin vertices inside the crate, {deepest:F3} m deep at most");
                Object.Destroy(baked);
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

        /// <summary>Renders the frame after every LateUpdate, as the game draws it (a coroutine resumes before LateUpdate, where the eyes go down with the head and the lens is drawn back out of things).</summary>
        [DefaultExecutionOrder(10000)]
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

        /// <summary>Waits a frame and writes it: the player's eyes left, the overview right.</summary>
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
            if (overview == null || image == null || rig == null)
            {
                return;
            }

            if (following && jitterLog != null)
            {
                Animator a = rig.Controller.GetComponentInChildren<Animator>();
                Transform hips = a != null ? a.GetBoneTransform(HumanBodyBones.Hips) : null;
                if (hips != null)
                {
                    Vector3 f = rig.transform.forward;
                    jitterLog.Append($"\n{frame},{Vector3.Dot(hips.position - rig.Controller.PhysicalPosition, f):F4},{Vector3.Dot(hips.position - rig.Controller.transform.position, f):F4},{rig.Controller.PlanarVelocity.magnitude:F2}");
                }
            }

            if (following)
            {
                // From the right of the player, at chest height. It follows the drawn (interpolated) body, as every game camera does:
                // following the physics position (50 Hz) on 30 fps frames shook the body by up to 0.1 m a frame against the camera.
                Transform me = rig.Controller.transform;
                Vector3 chest = me.position + Vector3.up * 1.15f;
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
            // The frame is 16:9 whatever the batch window is: the overlays (throw arc, hands) take the same aspect, or the hands are
            // drawn stretched against the world (ViewmodelCamera sets theirs from the window's).
            float aspect = (float)target.width / target.height;
            camera.aspect = aspect;
            RetroIndustrialCameraEffect effect = camera.GetComponent<RetroIndustrialCameraEffect>();
            if (effect != null)
            {
                if (effect.Overlay != null) effect.Overlay.aspect = aspect;
                if (effect.HandsOverlay != null) effect.HandsOverlay.aspect = aspect;
            }

            camera.Render();
            camera.ResetAspect();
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

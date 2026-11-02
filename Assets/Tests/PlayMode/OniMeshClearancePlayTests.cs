using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// How far the drawn skin of the heavy onis (baked skinned-mesh vertices of the walking animation) goes into walls, door posts
    /// and door leaves (D-061, the user's pick of 2026-11-02: the pauldrons are body, the limbs are pushed). The skin is never a
    /// collider (D-039); what keeps it out of things is the oni's collision shapes (capsule, chest armour, shoulder plates) and,
    /// for the limbs, the body-part capsules the solver pushes out (<see cref="BodyPartSolver"/>).
    /// <para>
    /// The bound. Whatever shape covers a vertex is clear of the obstacle (up to the step travel the engine allows, see below), so
    /// a vertex that is inside an obstacle by <c>d</c> and lies <c>out</c> from its nearest covering shape can be no deeper than
    /// <c>out</c>: <c>d &lt;= out + step + gap</c>. The test asserts exactly that for every sampled vertex, which separates
    /// the part of an overlap that is only the skin's excess over the shapes (the capsules approximate the skin at the 80th
    /// percentile of its distance, so some skin always lies outside them) from a covering shape that is itself in the obstacle.
    /// <c>step</c> is the travel of one 50 Hz physics step at the scenario's speed (CLAUDE.md: at the step of a fast impact a body
    /// can be in a wall by up to one step's travel, with or without armour); <c>gap</c> is the solver's
    /// <see cref="BodyPartSolver.ContactGap"/>. Door leaves are boxes 0.08 m thick, which already caps the depth measured into one
    /// at 0.04 m, so leaves are reported and counted but not asserted.
    /// </para>
    /// </summary>
    public class OniMeshClearancePlayTests : GrabArenaTests
    {
        private RoomMap map;
        private Door door;
        private Vector3 toward;

        [TearDown]
        public void MeshTearDown()
        {
            GrayboxBootstrap.ArchetypesEnabled = false;
            BodyPartSolver.PushUpperParts = true;
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        private IEnumerator MeshArena(OniArchetype kind)
        {
            // The visual (model scale) is built with the archetype the bootstrap gives the oni: the Breaker is the first oni with archetypes on.
            GrayboxBootstrap.ArchetypesEnabled = kind == OniArchetype.Breaker;
            yield return Load(1);
            game = GrayboxGame.Instance;
            rig = game.Players[0];
            map = game.Map;
            oni = null;
            foreach (OniController each in Object.FindObjectsOfType<OniController>())
            {
                if (oni == null && each.Archetype == kind)
                {
                    oni = each;
                }
                else
                {
                    each.gameObject.SetActive(false);
                }
            }

            Assert.IsNotNull(oni, "an oni of " + kind);
            input = new ScriptedPlayerInput();
            rig.Controller.InputSource = input;
            game.Run.MarkGrabbed();
            RoomId spawn = RoomMap.ToId(map.Nearest(game.SpawnPosition));
            foreach (Door each in map.Doors)
            {
                if (each.Kind != DoorKind.StandardSwing)
                {
                    continue;
                }

                if (each.RoomA.Equals(spawn)) { door = each; toward = each.Normal; break; }
                if (each.RoomB.Equals(spawn)) { door = each; toward = -each.Normal; break; }
            }

            Assert.IsNotNull(door, "the spawn room has a swing door");
            toward.y = 0f;
            toward.Normalize();
            foreach (Door each in map.Doors)
            {
                each.ForceClose();
            }

            oni.HoldOff(600f);
            foreach (Animator animator in oni.GetComponentsInChildren<Animator>())
            {
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }

            rig.Controller.MoveTo(rig.Controller.transform.position + Vector3.up * 30f);
            rig.Controller.Rigid.isKinematic = true;
        }

        private void Place(Vector3 feet, Vector3 facing)
        {
            oni.transform.rotation = Quaternion.LookRotation(Flat(facing).normalized);
            oni.MoveTo(feet + Vector3.up * (oni.CurrentHeight * 0.5f + 0.02f));
            Physics.SyncTransforms();
        }

        // ------------------------------------------------------------------ the meter

        private enum Region { Torso, Shoulder, UpperArm, Forearm, Thigh, Shin }

        private sealed class Tally
        {
            public float Raw;
            public float Excess;
            public float Unexplained = float.MinValue;
            public int Count;
            public string Where = "";
        }

        /// <summary>Runs after the solver (order 10000) and the body, bakes the skin every frame and measures it against what stands near the oni.</summary>
        [DefaultExecutionOrder(20000)]
        private sealed class Meter : MonoBehaviour
        {
            public OniController Oni;
            public BodyParts Parts;
            public float Allowance;
            public readonly Dictionary<(Region, string), Tally> Tallies = new Dictionary<(Region, string), Tally>();
            public int LeafVertices;
            public float LeafDeepest;
            private Mesh baked;
            private readonly Collider[] near = new Collider[64];
            private readonly List<BoxCollider> solid = new List<BoxCollider>();
            private readonly List<BoxCollider> leaves = new List<BoxCollider>();
            private readonly List<(Vector3 A, Vector3 B, float R)> limbCapsules = new List<(Vector3, Vector3, float)>();

            private static Region RegionOf(string bone, bool aboveJoint)
            {
                if (bone.Contains("Shoulder")) return Region.Shoulder;
                if (bone.Contains("UpperArm")) return aboveJoint ? Region.Shoulder : Region.UpperArm;
                if (bone.Contains("LowerArm") || bone.Contains("Hand")) return Region.Forearm;
                if (bone.Contains("UpperLeg")) return Region.Thigh;
                if (bone.Contains("LowerLeg") || bone.Contains("Foot") || bone.Contains("Toe")) return Region.Shin;
                return Region.Torso;
            }

            /// <summary>The locomotion weights the view set on this frame (idle / walk / run / side right / side left) and the state's rate.</summary>
            private string MixText()
            {
                HeavyOniCharacterView view = Oni.GetComponentInChildren<HeavyOniCharacterView>();
                if (view == null) return "(no heavy view)";
                OniLocomotion.Weights m = view.LastMix;
                return $"[idle {m.Idle:F2} walk {m.Walk:F2} run {m.Run:F2} sideR {m.SideRight:F2} sideL {m.SideLeft:F2}] rate {OniLocomotion.PlaybackRate(view.LastLocal.x, view.LastLocal.y):F2}";
            }

            private static float SegmentDistance(Vector3 p, Vector3 a, Vector3 b)
            {
                Vector3 ab = b - a;
                float t = ab.sqrMagnitude > 1e-9f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
                return Vector3.Distance(p, a + ab * t);
            }

            /// <summary>Distance from the point to the nearest covering shape: the oni's colliders and its pushed limb capsules (0 inside one).</summary>
            private float OutsideCover(Vector3 p)
            {
                float best = float.MaxValue;
                foreach (Collider each in Oni.BodyColliders)
                {
                    if (each != null && each.enabled)
                    {
                        best = Mathf.Min(best, Vector3.Distance(each.ClosestPoint(p), p));
                    }
                }

                foreach ((Vector3 a, Vector3 b, float r) in limbCapsules)
                {
                    best = Mathf.Min(best, Mathf.Max(0f, SegmentDistance(p, a, b) - r));
                }

                return best;
            }

            /// <summary>Which shape covers the point (colliders first, then limb capsules) and how far inside it is, for the report.</summary>
            private string CoverText(Vector3 p)
            {
                string text = "";
                foreach (Collider each in Oni.BodyColliders)
                {
                    if (each != null && each.enabled)
                    {
                        float d = Vector3.Distance(each.ClosestPoint(p), p);
                        if (d < 0.001f) text += each.name + " ";
                    }
                }

                int i = 0;
                foreach ((Vector3 a, Vector3 b, float r) in limbCapsules)
                {
                    if (SegmentDistance(p, a, b) <= r) text += "limb" + i + "(r " + r.ToString("F2") + ") ";
                    i++;
                }

                return text.Length == 0 ? "nothing" : text.Trim();
            }

            private void LateUpdate()
            {
                if (baked == null) baked = new Mesh();
                solid.Clear();
                leaves.Clear();
                int n = Physics.OverlapSphereNonAlloc(Oni.PhysicalPosition, 3.5f, near, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    if (!(near[i] is BoxCollider box) || box.transform.IsChildOf(Oni.transform) || box.GetComponentInParent<IPhysicalBody>() != null)
                    {
                        continue;
                    }

                    if (box.attachedRigidbody == null) solid.Add(box);
                    else if (box.gameObject.layer == Door.LeafLayer) leaves.Add(box);
                }

                limbCapsules.Clear();
                for (int limb = 0; limb < 4; limb++)
                {
                    foreach (BodyPartShape part in new[] { Parts.LimbUpper[limb], Parts.LimbParts[limb, 0], Parts.LimbParts[limb, 1] })
                    {
                        if (part != null) limbCapsules.Add((part.Start, part.End, part.Radius));
                    }
                }

                foreach (SkinnedMeshRenderer skin in Oni.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    skin.BakeMesh(baked, true);
                    Vector3[] verts = baked.vertices;
                    BoneWeight[] weights = skin.sharedMesh.boneWeights;
                    Transform[] bones = skin.bones;
                    Matrix4x4 toWorld = skin.transform.localToWorldMatrix;
                    for (int v = 0; v < verts.Length; v += 2)
                    {
                        BoneWeight w = weights[v];
                        float best = w.weight0;
                        int index = w.boneIndex0;
                        if (w.weight1 > best) { best = w.weight1; index = w.boneIndex1; }
                        if (w.weight2 > best) { best = w.weight2; index = w.boneIndex2; }
                        if (w.weight3 > best) { best = w.weight3; index = w.boneIndex3; }
                        Vector3 p = toWorld.MultiplyPoint3x4(verts[v]);
                        Transform bone = bones[index];
                        Region region = RegionOf(bone.name, p.y >= bone.position.y);
                        foreach (BoxCollider box in solid)
                        {
                            float depth = Depth(box, p);
                            if (depth <= 0f)
                            {
                                continue;
                            }

                            float outside = OutsideCover(p);
                            var key = (region, box.name.Split('_')[0]);
                            if (!Tallies.TryGetValue(key, out Tally tally))
                            {
                                tally = new Tally();
                                Tallies[key] = tally;
                            }

                            tally.Count++;
                            if (depth > tally.Raw)
                            {
                                tally.Raw = depth;
                                tally.Excess = outside;
                                Vector3 rel = Oni.transform.InverseTransformPoint(p);
                                tally.Where = $"covered by {CoverText(p)}; {bone.name} h={p.y:F2} local=({rel.x:F2},{rel.z:F2}) body velocity (right {Oni.LocalPlanarVelocity.x:F2}, forward {Oni.LocalPlanarVelocity.z:F2}) weights {MixText()}";
                            }

                            if (depth - outside > tally.Unexplained)
                            {
                                tally.Unexplained = depth - outside;
                            }
                        }

                        foreach (BoxCollider leaf in leaves)
                        {
                            float depth = Depth(leaf, p);
                            if (depth > 0f)
                            {
                                LeafVertices++;
                                LeafDeepest = Mathf.Max(LeafDeepest, depth);
                            }
                        }
                    }
                }
            }

            /// <summary>How deep the point is inside the box (distance to its nearest face), 0 when outside.</summary>
            private static float Depth(BoxCollider box, Vector3 world)
            {
                Vector3 local = box.transform.InverseTransformPoint(world) - box.center;
                Vector3 half = box.size * 0.5f;
                Vector3 s = box.transform.lossyScale;
                float dx = (half.x - Mathf.Abs(local.x)) * Mathf.Abs(s.x);
                float dy = (half.y - Mathf.Abs(local.y)) * Mathf.Abs(s.y);
                float dz = (half.z - Mathf.Abs(local.z)) * Mathf.Abs(s.z);
                return Mathf.Max(0f, Mathf.Min(dx, Mathf.Min(dy, dz)));
            }
        }

        public enum Walk { ThroughDoorway, DiagonalIntoWall, HeadOnIntoWall, RunThroughDoorway }

        /// <summary>
        /// Half the clear opening between the door posts, from the posts themselves (their inner faces, across the doorway): the door is
        /// 1.8 m between the post faces (the 0.25 m posts stand outside the opening, D-061 draft).
        /// </summary>
        private float OpeningHalf(Vector3 mid, Vector3 along)
        {
            float half = float.MaxValue;
            foreach (BoxCollider box in Object.FindObjectsOfType<BoxCollider>())
            {
                if (!box.name.StartsWith("DoorPost") || Vector3.Distance(Flat(box.bounds.center), mid) > 1.6f)
                {
                    continue;
                }

                for (int c = 0; c < 8; c++)
                {
                    Vector3 corner = box.transform.TransformPoint(box.center + Vector3.Scale(box.size * 0.5f, new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1)));
                    half = Mathf.Min(half, Mathf.Abs(Vector3.Dot(Flat(corner) - mid, along)));
                }
            }

            return half;
        }

        private IEnumerator Run(OniArchetype kind, Walk walk, bool withoutThisChange = false, bool withoutLegs = false)
        {
            yield return MeshArena(kind);
            if (withoutThisChange)
            {
                // The state before the shoulder plates and the shoulder / hip turn existed, for the before / after numbers of the report.
                if (oni.Shoulders != null) oni.Shoulders.enabled = false;
                BodyPartSolver.PushUpperParts = false;
            }

            if (withoutLegs && oni.Legs != null)
            {
                // The state before the lower-body box, for the before / after numbers of the legs.
                oni.Legs.enabled = false;
            }

            Vector3 along = Vector3.Cross(Vector3.up, toward).normalized;
            Vector3 mid = Flat(door.Midpoint);
            // Off centre by what the widest block leaves on each side, less 5 cm: the shoulder plate (at this oni's own shoulder height) passes the post close by.
            float margin = OpeningHalf(mid, along) - oni.Body.ClearanceRadius(oni.Body.ShoulderBottom, oni.Body.ShoulderTop);
            float offset = Mathf.Max(0f, margin - 0.05f);
            Vector3 start;
            Vector3 dir;
            float speed = walk == Walk.RunThroughDoorway ? oni.ChaseSpeed : oni.PatrolSpeed;
            switch (walk)
            {
                case Walk.ThroughDoorway:
                    start = mid - toward * 3f + along * offset;
                    dir = toward;
                    break;
                case Walk.DiagonalIntoWall:
                    start = mid - toward * 3f + along * 2.2f;
                    dir = (toward + along).normalized;
                    break;
                case Walk.HeadOnIntoWall:
                    start = mid - toward * 3f + along * 2.2f;
                    dir = toward;
                    break;
                default:
                    start = mid - toward * 4f + along * offset;
                    dir = toward;
                    break;
            }

            // Standing still while it settles: the oni's own brain would otherwise walk it off its line before the press starts.
            oni.ScriptedPress = Vector3.zero;
            Place(start, dir);
            oni.Rigid.linearVelocity = Vector3.zero;
            yield return Seconds(0.3f);
            Vector3 from = Flat(oni.PhysicalPosition);
            BodyPartSolver.ResetCost();
            Meter meter = oni.gameObject.AddComponent<Meter>();
            meter.Oni = oni;
            meter.Parts = oni.GetComponentInChildren<BodyParts>();
            Assert.IsNotNull(meter.Parts, "the oni's body parts");
            meter.Allowance = speed * Time.fixedDeltaTime + BodyPartSolver.ContactGap;
            oni.ScriptedPress = dir * speed;
            float until = Time.time + (walk == Walk.RunThroughDoorway ? 5f : 7f);
            while (Time.time < until)
            {
                oni.transform.rotation = Quaternion.LookRotation(dir);
                yield return null;
            }

            // The scenario happened: through the door plane, or pressed against a wall it could not pass.
            float reached = Vector3.Dot(Flat(oni.PhysicalPosition) - mid, toward);
            float travelled = Vector3.Distance(from, Flat(oni.PhysicalPosition));
            float speedNow = Flat(oni.Rigid.linearVelocity).magnitude;
            bool doorway = walk == Walk.ThroughDoorway || walk == Walk.RunThroughDoorway;
            if (doorway)
            {
                Assert.Greater(reached, 0.8f, kind + " " + walk + ": the oni's centre is past the door plane (" + reached.ToString("F2") + " m)");
            }
            else
            {
                Assert.Greater(travelled, 1.5f, kind + " " + walk + ": the oni walked to the wall");
                Assert.Less(speedNow, 0.5f, kind + " " + walk + ": and is held there (" + speedNow.ToString("F2") + " m/s)");
            }

            var report = new StringBuilder($"MESHCLEAR {(withoutLegs ? "BEFORELEGS" : withoutThisChange ? "BEFORE" : "AFTER")} {kind} {walk} offset {offset:F2} (margin {margin:F2}) allowance {meter.Allowance:F3}:");
            foreach (var entry in meter.Tallies.OrderBy(e => e.Key.Item1.ToString() + e.Key.Item2))
            {
                report.Append($" [{entry.Key.Item1} vs {entry.Key.Item2}: n={entry.Value.Count} deepest {entry.Value.Raw:F3} (skin {entry.Value.Excess:F3} outside its shapes) unexplained max {entry.Value.Unexplained:F3} at {entry.Value.Where}]");
            }

            report.Append($" [leaf: {meter.LeafVertices} vertices inside, deepest {meter.LeafDeepest:F3} of 0.040] [largest shoulder / hip turn in one correction {BodyPartSolver.LargestUpperTurnDegrees:F1} degrees]");
            Debug.Log(report.ToString());
            foreach (var entry in meter.Tallies)
            {
                if (withoutThisChange)
                {
                    break;
                }

                Assert.LessOrEqual(entry.Value.Unexplained, meter.Allowance,
                    $"{kind} {walk}: {entry.Key.Item1} into {entry.Key.Item2}: the skin goes {entry.Value.Raw:F3} m in, {entry.Value.Excess:F3} m of it outside every covering shape; the rest ({entry.Value.Unexplained:F3} m) is more than one physics step of travel plus the solver gap ({meter.Allowance:F3} m): a shape is inside the obstacle");
            }
        }

        [UnityTest] public IEnumerator StandardWalksThroughADoorwayOffCentre() { yield return Run(OniArchetype.Standard, Walk.ThroughDoorway); }
        [UnityTest, Ignore("Accepted by the user 2026-11-02 (D-062, B-026): the collision boxes are measured at the 80th percentile of the skin, so the outer 20 % (thighs, boots, greaves) can sink 0.05-0.12 m into a wall or post; visible only in first person.")] public IEnumerator StandardWalksDiagonallyIntoAWall() { yield return Run(OniArchetype.Standard, Walk.DiagonalIntoWall); }
        [UnityTest] public IEnumerator StandardWalksHeadOnIntoAWall() { yield return Run(OniArchetype.Standard, Walk.HeadOnIntoWall); }
        [UnityTest] public IEnumerator StandardRunsThroughADoorwayOffCentre() { yield return Run(OniArchetype.Standard, Walk.RunThroughDoorway); }
        [UnityTest, Ignore("Accepted by the user 2026-11-02 (D-062, B-026): the collision boxes are measured at the 80th percentile of the skin, so the outer 20 % (thighs, boots, greaves) can sink 0.05-0.12 m into a wall or post; visible only in first person.")]
        public IEnumerator BreakerWalksThroughADoorwayOffCentre() { yield return Run(OniArchetype.Breaker, Walk.ThroughDoorway); }
        [UnityTest, Ignore("Accepted by the user 2026-11-02 (D-062, B-026): the collision boxes are measured at the 80th percentile of the skin, so the outer 20 % (thighs, boots, greaves) can sink 0.05-0.12 m into a wall or post; visible only in first person.")] public IEnumerator BreakerWalksDiagonallyIntoAWall() { yield return Run(OniArchetype.Breaker, Walk.DiagonalIntoWall); }
        [UnityTest, Ignore("Accepted by the user 2026-11-02 (D-062, B-026): the collision boxes are measured at the 80th percentile of the skin, so the outer 20 % (thighs, boots, greaves) can sink 0.05-0.12 m into a wall or post; visible only in first person.")] public IEnumerator BreakerWalksHeadOnIntoAWall() { yield return Run(OniArchetype.Breaker, Walk.HeadOnIntoWall); }
        [UnityTest]
        public IEnumerator BreakerRunsThroughADoorwayOffCentre() { yield return Run(OniArchetype.Breaker, Walk.RunThroughDoorway); }

        // The same walks without the lower-body box: the "before" of the legs (not run with the suite).
        /// <summary>Diagnostic: an oni pressing at <paramref name="degrees"/> into a wall while it walks along it; logs the motion and what the look plays.</summary>
        [UnityTest, Explicit]
        public IEnumerator DiagWallSlide([Values(OniArchetype.Standard, OniArchetype.Breaker)] OniArchetype kind, [Values(10f, 30f)] float degrees)
        {
            yield return MeshArena(kind);
            Vector3 along = Vector3.Cross(Vector3.up, toward).normalized;
            Vector3 mid = Flat(door.Midpoint);
            float rad = degrees * Mathf.Deg2Rad;
            Vector3 dir = (Mathf.Cos(rad) * along + Mathf.Sin(rad) * toward).normalized;
            Vector3 start = mid - toward * 1.6f + along * 2.5f;
            oni.ScriptedPress = Vector3.zero;
            Place(start, dir);
            oni.Rigid.linearVelocity = Vector3.zero;
            yield return Seconds(0.3f);
            Animator anim = oni.GetComponentInChildren<Animator>();
            oni.ScriptedPress = dir * oni.PatrolSpeed;
            float until = Time.time + 6f, next = 0f;
            var log = new StringBuilder($"WALLDIAG {kind} {degrees} deg into the wall, press {oni.PatrolSpeed:F2}:");
            while (Time.time < until)
            {
                yield return null;
                if (Time.time < next) continue;
                next = Time.time + 0.2f;
                Vector3 v = Flat(oni.Rigid.linearVelocity);
                Vector3 local = oni.transform.InverseTransformDirection(v);
                float wall = Vector3.Dot(Flat(oni.PhysicalPosition) - mid, toward);
                log.Append($"\n t {Time.time:F1} wallDist {-wall:F2} speed {v.magnitude:F2} local ({local.x:F2},{local.z:F2}) side {oni.IsSideStepping}" +
                           $" W idle {anim.GetFloat("WIdle"):F2} walk {anim.GetFloat("WWalk"):F2} run {anim.GetFloat("WRun"):F2} sideR {anim.GetFloat("WSideRight"):F2} sideL {anim.GetFloat("WSideLeft"):F2} rate {anim.GetFloat("LocoRate"):F2}" +
                           $" push {(anim.layerCount > 2 ? anim.GetLayerWeight(2) : -1f):F2} pushing {oni.IsPushingDoor} hands {(oni.Hands != null && oni.Hands.IsOut)}");
            }

            Debug.Log(log.ToString());
        }

        [UnityTest, Explicit] public IEnumerator BeforeLegsStandard([Values(Walk.DiagonalIntoWall, Walk.HeadOnIntoWall)] Walk walk) { yield return Run(OniArchetype.Standard, walk, false, true); }
        [UnityTest, Explicit] public IEnumerator BeforeLegsBreaker([Values(Walk.DiagonalIntoWall, Walk.HeadOnIntoWall)] Walk walk) { yield return Run(OniArchetype.Breaker, walk, false, true); }

        // The same walks without the shoulder plates and the upper-limb turn: the "before" of the report (not run with the suite).
        [UnityTest, Explicit] public IEnumerator BeforeStandard([Values(Walk.ThroughDoorway, Walk.DiagonalIntoWall, Walk.HeadOnIntoWall, Walk.RunThroughDoorway)] Walk walk) { yield return Run(OniArchetype.Standard, walk, true); }
        [UnityTest, Explicit] public IEnumerator BeforeBreaker([Values(Walk.ThroughDoorway, Walk.DiagonalIntoWall, Walk.HeadOnIntoWall, Walk.RunThroughDoorway)] Walk walk) { yield return Run(OniArchetype.Breaker, walk, true); }
    }
}

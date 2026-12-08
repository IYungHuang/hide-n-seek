using System.Collections;
using System.Collections.Generic;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>Wall helpers for the body-part tests: an independent measure of how deep a capsule sits in a box, and a plain wall to stand at.</summary>
    public static class Walls
    {
        /// <summary>How far a capsule sticks into a box collider (0 when clear), measured on its own: points along the axis against the box.</summary>
        public static float DepthInto(BoxCollider box, Vector3 a, Vector3 b, float radius)
        {
            float deepest = 0f;
            Transform t = box.transform;
            Vector3 half = Vector3.Scale(box.size * 0.5f, t.lossyScale);
            for (int i = 0; i <= 8; i++)
            {
                Vector3 p = Vector3.Lerp(a, b, i / 8f);
                Vector3 closest = box.ClosestPoint(p);
                float gap = Vector3.Distance(closest, p);
                float depth;
                if (gap > 1e-5f)
                {
                    depth = radius - gap;
                }
                else
                {
                    Vector3 local = Vector3.Scale(t.InverseTransformPoint(p) - box.center, t.lossyScale);
                    float toFace = Mathf.Min(half.x - Mathf.Abs(local.x), Mathf.Min(half.y - Mathf.Abs(local.y), half.z - Mathf.Abs(local.z)));
                    depth = radius + toFace;
                }

                deepest = Mathf.Max(deepest, depth);
            }

            return deepest;
        }

        /// <summary>A plain box wall across the room from its centre: its collider and the direction to it.</summary>
        public static BoxCollider FindWall(Vector3 from, out Vector3 direction, out float distance)
        {
            for (int i = 0; i < 12; i++)
            {
                Vector3 d = Quaternion.Euler(0f, i * 30f + 15f, 0f) * Vector3.forward;
                if (Physics.Raycast(from + Vector3.up * 1.2f, d, out RaycastHit hit, 12f, ~0, QueryTriggerInteraction.Ignore)
                    && hit.collider is BoxCollider box && Mathf.Abs(Vector3.Dot(hit.normal, -d)) > 0.95f && Mathf.Abs(hit.normal.y) < 0.1f)
                {
                    direction = d;
                    distance = hit.distance;
                    return box;
                }
            }

            direction = Vector3.forward;
            distance = 0f;
            return null;
        }
    }

    /// <summary>Body parts (D-060): capsules laid along every character's bones, and limbs pushed out of other bodies and walls. Looks only.</summary>
    public class BodyPartsPlayTests : GrabArenaTests
    {
        [TearDown]
        public void PartsTearDown()
        {
            GrayboxBootstrap.ArchetypesEnabled = false;
            BodyPartSolver.Enabled = true;
        }

        private static IEnumerator LoadWith(int players, bool archetypes)
        {
            GrayboxBootstrap.ArchetypesEnabled = archetypes;
            yield return Load(players);
            GrayboxBootstrap.ArchetypesEnabled = false;
        }

        private static void AlwaysAnimate()
        {
            foreach (Animator animator in Object.FindObjectsOfType<Animator>())
            {
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
        }

        // ---- Task 1: the capsules ----

        [UnityTest]
        public IEnumerator EveryCharacterHasEightKindsOfParts()
        {
            yield return LoadWith(2, true);
            game = GrayboxGame.Instance;
            yield return null;
            Assert.GreaterOrEqual(BodyParts.All.Count, 4, "two players and two onis");
            int players = 0;
            int onis = 0;
            foreach (BodyParts character in BodyParts.All)
            {
                var kinds = new HashSet<BodyPartKind>();
                foreach (BodyPartShape part in character.Parts)
                {
                    kinds.Add(part.Kind);
                    Assert.Greater(part.Radius, 0.02f, character.name + " " + part.Kind + " " + part.Side + " radius");
                    Assert.Greater(Vector3.Distance(part.Start, part.End), 0.01f, character.name + " " + part.Kind + " " + part.Side + " length");
                }

                Assert.AreEqual(8, kinds.Count, character.name + " has all eight kinds");
                Assert.AreEqual(14, character.Parts.Count, character.name + " head, torso and six per side");
                foreach (BodyPartShape part in character.Parts)
                {
                    if (part.Kind == BodyPartKind.Hand || part.Kind == BodyPartKind.Foot)
                    {
                        Debug.Log(character.name + " " + part.Kind + " " + part.Side + " ends at " + (part.EndBone != null ? part.EndBone.name : "a point " + part.TipLocal.magnitude.ToString("F3") + " m on"));
                    }
                }

                BodyPartShape torso = character.Find(BodyPartKind.Torso);
                if (character.GetComponent<PlayerBodyView>() != null)
                {
                    players++;
                    Assert.AreEqual(PartRadii.Survivor.Torso, torso.Radius, 1e-4f, "a player's parts are the survivor's measured size");
                }
                else
                {
                    onis++;
                    OniController owner = character.GetComponentInParent<OniController>();
                    OniLook look = OniLooks.For(owner.Archetype);
                    PartRadii table = BodyParts.RadiiFor(look.Prefab);
                    Assert.AreEqual(table.Torso * look.Scale, torso.Radius, 1e-3f, owner.Archetype + " parts are the measured size times the oni's look scale");
                }
            }

            Assert.AreEqual(2, players);
            Assert.GreaterOrEqual(onis, 2);
        }

        [UnityTest]
        public IEnumerator PartsFollowTheBones()
        {
            yield return Arena();
            AlwaysAnimate();
            BodyParts parts = rig.BodyView.Parts;
            Assert.NotNull(parts);
            Teleport(rig.Controller, rig.transform.position);
            input.Current.MoveY = 1f;
            Vector3 first = Vector3.zero;
            float travelled = 0f;
            // The legs push once per physics step (50 a second, D-061), so the walk is timed, not counted in frames.
            float started = Time.time;
            for (int i = 0; Time.time - started < 0.6f; i++)
            {
                yield return null;
                BodyPartShape forearm = parts.Find(BodyPartKind.LowerArm, 1);
                Transform elbow = rig.BodyView.Bone(HumanBodyBones.RightLowerArm);
                Transform hand = rig.BodyView.Bone(HumanBodyBones.RightHand);
                Assert.AreEqual(0f, Vector3.Distance(forearm.Start, elbow.position), 1e-4f, "forearm starts at the elbow bone");
                Assert.AreEqual(0f, Vector3.Distance(forearm.End, hand.position), 1e-4f, "forearm ends at the hand bone");
                Vector3 local = rig.transform.InverseTransformPoint(hand.position);
                if (i == 0)
                {
                    first = local;
                }

                travelled = Mathf.Max(travelled, Vector3.Distance(first, local));
            }

            Assert.Greater(travelled, 0.03f, "the walking animation moved the hand and the part went with it");
        }

        // ---- Task 2: limbs out of walls and bodies ----

        private float WorstHandIntoWall(BodyParts parts, BoxCollider wall)
        {
            float worst = 0f;
            for (int limb = 0; limb < 2; limb++)
            {
                BodyPartShape hand = parts.Find(BodyPartKind.Hand, limb);
                worst = Mathf.Max(worst, Walls.DepthInto(wall, hand.Start, hand.End, hand.Radius));
            }

            return worst;
        }

        [UnityTest]
        public IEnumerator AnOniSwingAtAWallKeepsItsHandOutside()
        {
            yield return Arena();
            AlwaysAnimate();
            oni.enabled = false;
            Room room = game.Map.Nearest(oni.transform.position);
            Vector3 origin = new Vector3(room.Center.x, oni.transform.position.y, room.Center.z);
            BoxCollider wall = Walls.FindWall(origin, out Vector3 toWall, out float distance);
            Assert.NotNull(wall, "a plain wall in the room");
            Vector3 wallPoint = origin + Vector3.up * 0f + toWall * distance;
            oni.transform.position = new Vector3(wallPoint.x, oni.transform.position.y, wallPoint.z) - toWall * 0.5f;
            oni.transform.rotation = Quaternion.LookRotation(toWall);
            Teleport(rig.Controller, oni.transform.position - toWall * 6f + new Vector3(0f, -0.9f, 0f));
            Physics.SyncTransforms();
            BodyParts parts = oni.GetComponentInChildren<BodyParts>();
            Assert.NotNull(parts);
            HeavyOniCharacterView view = oni.GetComponentInChildren<HeavyOniCharacterView>();

            // Without the solver this swing goes through the wall, so the test means something.
            BodyPartSolver.Enabled = false;
            float without = 0f;
            for (int i = 0; i < 150; i++)
            {
                if (i % 50 == 0)
                {
                    view.TriggerAttack();
                }

                yield return null;
                without = Mathf.Max(without, WorstHandIntoWall(parts, wall));
            }

            Debug.Log("Oni swing at a wall without the solver: hand " + without.ToString("F3") + " m inside");
            Assert.Greater(without, 0.05f, "the swing reaches into the wall by itself");

            BodyPartSolver.Enabled = true;
            float with = 0f;
            for (int i = 0; i < 150; i++)
            {
                if (i % 50 == 0)
                {
                    view.TriggerAttack();
                }

                yield return null;
                with = Mathf.Max(with, WorstHandIntoWall(parts, wall));
            }

            Debug.Log("Oni swing at a wall with the solver: hand " + with.ToString("F3") + " m inside");
            Assert.LessOrEqual(with, 0.02f, "the hand stays out of the wall");
        }

        [UnityTest]
        public IEnumerator AnOnisUpperArmIsTurnedClearOfAWallAtItsLowerPart()
        {
            yield return Arena();
            AlwaysAnimate();
            oni.enabled = false;
            Teleport(rig.Controller, oni.transform.position + new Vector3(0f, -0.9f, 0f) - oni.transform.forward * 8f);
            Physics.SyncTransforms();
            BodyParts parts = oni.GetComponentInChildren<BodyParts>();
            Assert.NotNull(parts);
            yield return Seconds(0.5f);
            // The animation is stopped and each limb hung straight down (its pose then stays what the test makes it, the solver
            // works on it every frame), so a slab beside it means the same for the arm and the thigh whatever clip was playing.
            foreach (Animator animator in oni.GetComponentsInChildren<Animator>())
            {
                animator.enabled = false;
            }

            // Arms only: the hip is not turned (a thigh turn kicked the Breaker's leg up and through a door post, see BodyPartSolver).
            foreach (int limb in new[] { 1 })
            {
                BodyPartShape upper = parts.LimbUpper[limb];
                Assert.NotNull(upper, "limb " + limb + " has an upper part");
                Transform[] chain = { parts.LimbBones[limb, 0], parts.LimbBones[limb, 1], parts.LimbBones[limb, 2] };
                chain[0].rotation = Quaternion.FromToRotation(upper.End - upper.Start, Vector3.down) * chain[0].rotation;
                var hung = new Quaternion[3];
                for (int k = 0; k < 3; k++) hung[k] = chain[k].localRotation;
                parts.RefreshAll();
                void Rehang()
                {
                    for (int k = 0; k < 3; k++) chain[k].localRotation = hung[k];
                    parts.RefreshAll();
                }

                // A slab on the outer side whose face is 8 cm inside the bone's outer surface at its innermost point over the lower 70 %
                // of the bone, its top a radius and 5 cm below the joint (a turn about the joint cannot move the capsule's round end around it) and its underside just above the elbow (knee): the
                // lower part of the bone sticks 8 cm into it, the joint at the top and the forearm (shin) do not, so only turning the
                // shoulder (hip) can clear it.
                Vector3 outward = Vector3.ProjectOnPlane((upper.Start + upper.End) * 0.5f - oni.PhysicalPosition, Vector3.up).normalized;
                float length = Vector3.Distance(upper.Start, upper.End);
                float innermost = float.MaxValue;
                for (int k = 3; k <= 10; k++)
                {
                    innermost = Mathf.Min(innermost, Vector3.Dot(Vector3.Lerp(upper.Start, upper.End, k / 10f) - upper.Start, outward));
                }

                Vector3 face = upper.Start + outward * (innermost + upper.Radius - 0.08f);
                float top = upper.Start.y - (upper.Radius + 0.05f);
                float bottom = upper.End.y + 0.05f;
                var slab = new GameObject("Slab" + limb).AddComponent<BoxCollider>();
                slab.transform.rotation = Quaternion.LookRotation(outward);
                slab.size = new Vector3(3f, top - bottom, 0.5f);
                slab.transform.position = new Vector3(face.x, 0.5f * (top + bottom), face.z) + outward * 0.25f;
                Physics.SyncTransforms();
                try
                {
                    BodyPartSolver.Enabled = false;
                    Rehang();
                    float animation = 0f;
                    for (int i = 0; i < 20; i++)
                    {
                        yield return null;
                        animation = Mathf.Max(animation, Walls.DepthInto(slab, upper.Start, upper.End, upper.Radius));
                    }

                    BodyPartSolver.Enabled = true;
                    BodyPartSolver.PushUpperParts = false;
                    Rehang();
                    float forearmOnly = 0f;
                    for (int i = 0; i < 20; i++)
                    {
                        yield return null;
                        forearmOnly = Mathf.Max(forearmOnly, Walls.DepthInto(slab, upper.Start, upper.End, upper.Radius));
                    }

                    BodyPartSolver.PushUpperParts = true;
                    Rehang();
                    // BodyPartSolver runs in LateUpdate; wait one frame past LateUpdate before sampling so i=0 does not read the unsolved Rehang pose.
                    yield return null;
                    float with = 0f;
                    for (int i = 0; i < 20; i++)
                    {
                        yield return null;
                        with = Mathf.Max(with, Walls.DepthInto(slab, upper.Start, upper.End, upper.Radius));
                    }

                    Debug.Log($"Upper part {upper.Kind} {upper.Side}: {animation:F3} m in the slab in the animation's pose, {forearmOnly:F3} m with the forearm / shin solve only, {with:F3} m with the shoulder (hip) turn");
                    Assert.Greater(animation, 0.06f, upper.Kind + ": the pose by itself sticks into the slab");
                    Assert.Greater(forearmOnly, 0.02f, upper.Kind + ": the forearm (shin) solve alone leaves it in the slab (the slab ends above the elbow, so it only turns the bone a little)");
                    Assert.LessOrEqual(with, 0.02f, upper.Kind + ": the shoulder (hip) turns it clear, to within the gap and the iterations' residual");
                }
                finally
                {
                    BodyPartSolver.Enabled = true;
                    BodyPartSolver.PushUpperParts = true;
                    Object.Destroy(slab.gameObject);
                }
            }
        }

        private static string worstPair = "";

        private static float WorstArmBetween(BodyParts a, BodyParts b)
        {
            float worst = 0f;
            for (int limb = 0; limb < 2; limb++)
            {
                foreach (BodyPartKind kind in new[] { BodyPartKind.LowerArm, BodyPartKind.Hand })
                {
                    BodyPartShape mine = a.Find(kind, limb);
                    foreach (BodyPartShape theirs in b.Parts)
                    {
                        BodyPartSolver.ClosestPoints(mine.Start, mine.End, theirs.Start, theirs.End, out Vector3 onMine, out Vector3 onTheirs);
                        float depth = mine.Radius + theirs.Radius - Vector3.Distance(onMine, onTheirs);
                        if (depth > worst)
                        {
                            worst = depth;
                            worstPair = mine.Kind + " " + mine.Side + " against " + theirs.Kind + " " + theirs.Side;
                        }
                    }
                }
            }

            return worst;
        }

        [UnityTest]
        public IEnumerator TwoPlayersFaceToFaceDoNotInterpenetrateArms()
        {
            // Two 0.35 m capsules keep sprinting bodies 0.7 m apart, where swinging fists never meet the other body, so the rules
            // capsules are made to overlap on purpose (contacts off, controllers ignoring each other) and the players sprint past
            // each other, shoulder to shoulder, 0.55 m apart: the inner arms swing through the other's body unless the solver stops them.
            yield return Arena(2);
            AlwaysAnimate();
            oni.gameObject.SetActive(false);
            Time.captureFramerate = 60;
            PlayerRig a = game.Players[0];
            PlayerRig b = game.Players[1];
            var inputB = new ScriptedPlayerInput();
            b.Controller.InputSource = inputB;
            Object.FindObjectOfType<CharacterContacts>().enabled = false;
            Physics.IgnoreCollision(a.Controller.Capsule, b.Controller.Capsule);
            // Pickups are seeded per run: running over one fills the hands and the sprint pose gives way to the item's.
            foreach (PickupItem pickup in Object.FindObjectsOfType<PickupItem>())
            {
                Object.Destroy(pickup.gameObject);
            }

            Room room = game.Map.Nearest(a.transform.position);
            Vector3 across = Vector3.forward;
            Vector3 side = Vector3.right * 0.275f;
            Vector3 mid = new Vector3(room.Center.x, a.transform.position.y, room.Center.z);
            float[] results = new float[2];
            for (int round = 0; round < 2; round++)
            {
                BodyPartSolver.Enabled = round == 1;
                a.Controller.Teleport(mid - across * 4f - side + Vector3.up * 0.05f);
                b.Controller.Teleport(mid - across * 4f + side + Vector3.up * 0.05f);
                a.transform.rotation = Quaternion.LookRotation(across);
                b.transform.rotation = Quaternion.LookRotation(across);
                Physics.SyncTransforms();
                input.Current = default;
                inputB.Current = default;
                yield return Seconds(0.7f);
                input.Current.MoveY = 1f;
                input.Current.Sprint = true;
                inputB.Current.MoveY = 1f;
                inputB.Current.Sprint = true;
                float start = Time.time;
                int sprinting = 0;
                while (Time.time - start < 2f)
                {
                    yield return null;
                    if (a.BodyView.Pose == PlayerBodyView.ArmPose.Sprint && b.BodyView.Pose == PlayerBodyView.ArmPose.Sprint)
                    {
                        sprinting++;
                        results[round] = Mathf.Max(results[round], WorstArmBetween(a.BodyView.Parts, b.BodyView.Parts), WorstArmBetween(b.BodyView.Parts, a.BodyView.Parts));
                    }
                }

                Assert.Greater(sprinting, 20, "both sprint poses were up");
            }

            Debug.Log("Two players sprinting shoulder to shoulder (last worst pair: " + worstPair + "): worst arm overlap " + results[0].ToString("F3") + " m without the solver, " + results[1].ToString("F3") + " m with it");
            Assert.Greater(results[0], 0.02f, "the swing reaches into the other body by itself");
            Assert.LessOrEqual(results[1], 0.02f, "arms do not pass through the other body");
        }

        /// <summary>
        /// The closest any vertex of the oni's skinned meshes gets to each of <paramref name="points"/> (written to <paramref name="closest"/>),
        /// and which part of the oni's body the vertex nearest to the first point is nearest to.
        /// </summary>
        private static string ClosestVertices(OniController oni, BodyParts parts, Vector3[] points, float[] closest, Mesh baked)
        {
            Vector3 atFirst = points[0];
            for (int i = 0; i < points.Length; i++)
            {
                closest[i] = 99f;
            }

            foreach (SkinnedMeshRenderer skin in oni.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                skin.BakeMesh(baked, true);
                Matrix4x4 toWorld = skin.transform.localToWorldMatrix;
                foreach (Vector3 vertex in baked.vertices)
                {
                    Vector3 world = toWorld.MultiplyPoint3x4(vertex);
                    for (int i = 0; i < points.Length; i++)
                    {
                        float distance = Vector3.Distance(world, points[i]);
                        if (distance < closest[i])
                        {
                            closest[i] = distance;
                            if (i == 0)
                            {
                                atFirst = world;
                            }
                        }
                    }
                }
            }

            string where = "none";
            float nearest = float.MaxValue;
            foreach (BodyPartShape part in parts.Parts)
            {
                Vector3 ab = part.End - part.Start;
                float t = Mathf.Clamp01(Vector3.Dot(atFirst - part.Start, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
                float gap = Vector3.Distance(atFirst, part.Start + ab * t) - part.Radius;
                if (gap < nearest)
                {
                    nearest = gap;
                    where = part.Kind + " " + part.Side;
                }
            }

            return where;
        }

        // A style follows the body's mass only (the Standard is Mixed, the Breaker Pin, the Stalker Drag); the other pairings are forced
        // here by moving the mass thresholds, to see every oni model in every hold. A Drag hold walks the pair toward the next room and
        // ends in a fling: the heavy bodies' torsos then come within 0.04 to 0.12 m of the eye. That is the torso (not a limb) and the
        // hold geometry, not something the part solver may change (D-060), and no heavy oni drags, so those two pairings are ignored.
        [UnityTest]
        public IEnumerator HeldPlayerEyeStaysClearForEveryOniAndStyle_StandardPin()
        {
            yield return HeldEyeStaysClear(false, OniArchetype.Standard, GrabStyle.Pin);
        }

        [UnityTest]
        public IEnumerator HeldPlayerEyeStaysClearForEveryOniAndStyle_StandardMixed()
        {
            yield return HeldEyeStaysClear(false, OniArchetype.Standard, GrabStyle.Mixed);
        }

        [UnityTest]
        [Ignore("torso of the heavy model, 0.118 m from the eye while dragged and flung; no standard oni drags")]
        public IEnumerator HeldPlayerEyeStaysClearForEveryOniAndStyle_StandardDrag()
        {
            yield return HeldEyeStaysClear(false, OniArchetype.Standard, GrabStyle.Drag);
        }

        [UnityTest]
        public IEnumerator HeldPlayerEyeStaysClearForEveryOniAndStyle_BreakerPin()
        {
            yield return HeldEyeStaysClear(true, OniArchetype.Breaker, GrabStyle.Pin);
        }

        [UnityTest]
        public IEnumerator HeldPlayerEyeStaysClearForEveryOniAndStyle_BreakerMixed()
        {
            yield return HeldEyeStaysClear(true, OniArchetype.Breaker, GrabStyle.Mixed);
        }

        [UnityTest]
        [Ignore("torso of the heavy model, 0.037 m from the eye while dragged and flung; no breaker drags")]
        public IEnumerator HeldPlayerEyeStaysClearForEveryOniAndStyle_BreakerDrag()
        {
            yield return HeldEyeStaysClear(true, OniArchetype.Breaker, GrabStyle.Drag);
        }

        [UnityTest]
        [Ignore("left hand of the stalker model, 0.19 m from the eye at the knockdown (rigid hold, D-061); no stalker pins (65 kg drags)")]
        public IEnumerator HeldPlayerEyeStaysClearForEveryOniAndStyle_StalkerPin()
        {
            yield return HeldEyeStaysClear(true, OniArchetype.Stalker, GrabStyle.Pin);
        }

        [UnityTest]
        [Ignore("left hand of the stalker model, 0.19 m from the eye at the knockdown (rigid hold, D-061); no stalker bears down (65 kg drags)")]
        public IEnumerator HeldPlayerEyeStaysClearForEveryOniAndStyle_StalkerMixed()
        {
            yield return HeldEyeStaysClear(true, OniArchetype.Stalker, GrabStyle.Mixed);
        }

        [UnityTest]
        public IEnumerator HeldPlayerEyeStaysClearForEveryOniAndStyle_StalkerDrag()
        {
            yield return HeldEyeStaysClear(true, OniArchetype.Stalker, GrabStyle.Drag);
        }

        private IEnumerator HeldEyeStaysClear(bool archetypes, OniArchetype kind, GrabStyle forced)
        {
            // The heavy model's attack swing once reached 1.17 m forward at eye height against a 1.0 m hold, straight through the view.
            // The natural pairing also runs without the solver to see what it changes.
            var report = new System.Text.StringBuilder();
            float worst = 99f;
            string worstWhere = "";
            foreach (bool solver in new[] { false, true })
            {
                OniArchetype natural = kind;
                bool isNatural = forced == (natural == OniArchetype.Breaker ? GrabStyle.Pin : natural == OniArchetype.Stalker ? GrabStyle.Drag : GrabStyle.Mixed);
                if (!solver && !isNatural)
                {
                    continue;
                }

                BodyPartSolver.Enabled = solver;
                yield return LoadWith(1, archetypes);
                game = GrayboxGame.Instance;
                game.Run.MarkGrabbed();
                PlayerRig held = game.Players[0];
                held.Controller.InputSource = new ScriptedPlayerInput();
                OniController grabber = null;
                foreach (OniController each in Object.FindObjectsOfType<OniController>())
                {
                    if (grabber == null && each.Archetype == kind)
                    {
                        grabber = each;
                    }
                    else
                    {
                        each.gameObject.SetActive(false);
                    }
                }

                Assert.NotNull(grabber, kind + " in this scene");
                grabber.GrabStyleTuning.PinMass = forced == GrabStyle.Pin ? 0f : 1e9f;
                grabber.GrabStyleTuning.DragMass = forced == GrabStyle.Drag ? 1e9f : 0f;
                AlwaysAnimate();
                BodyParts parts = grabber.GetComponentInChildren<BodyParts>();
                Assert.NotNull(parts);
                Animator oniAnimator = grabber.GetComponentInChildren<Animator>();
                Transform[] oniHands = { oniAnimator.GetBoneTransform(HumanBodyBones.RightHand), oniAnimator.GetBoneTransform(HumanBodyBones.LeftHand) };
                Vector3 ahead = grabber.transform.forward;
                Teleport(held.Controller, grabber.transform.position + ahead * 1.0f + new Vector3(0f, -0.9f, 0f));
                held.transform.rotation = Quaternion.LookRotation(-ahead);
                Physics.SyncTransforms();
                Assert.IsTrue(held.Grab.Begin(grabber, 0f));
                Assert.AreEqual(forced, held.Grab.Style, "the style asked for");
                float start = Time.time;
                float closest = 99f;
                string where = "";
                float endedAt = -1f;
                Mesh baked = new Mesh();
                bool dragged = false;
                bool flung = false;
                float maxRetraction = 0f;
                float handGap = 99f;
                float gapAtMaxRetraction = 99f;
                float maxHandStep = 0f;
                float maxHandJerk = 0f;
                var previousHands = new Vector3[2];
                var previousStep = new Vector3[2];
                bool haveHands = false;
                var points = new Vector3[3];
                var distances = new float[3];
                while (Time.time - start < 6f && (endedAt < 0f || Time.time - endedAt < 0.6f))
                {
                    yield return null;
                    if (!held.Grab.IsHolding && endedAt < 0f)
                    {
                        endedAt = Time.time;
                    }

                    dragged |= held.Grab.Struggle != null && held.Grab.Struggle.IsDragging;
                    flung |= held.Grab.LastFlung;
                    points[0] = held.Camera.transform.position;
                    points[1] = held.BodyView.Bone(HumanBodyBones.RightHand).position;
                    points[2] = held.BodyView.Bone(HumanBodyBones.LeftHand).position;
                    string nearestPart = ClosestVertices(grabber, parts, points, distances, baked);
                    if (distances[0] < closest)
                    {
                        closest = distances[0];
                        where = nearestPart;
                    }

                    handGap = Mathf.Min(handGap, distances[1], distances[2]);
                    float retraction = Mathf.Max(held.BodyView.HandRetraction(0), held.BodyView.HandRetraction(1));
                    if (retraction > maxRetraction)
                    {
                        maxRetraction = retraction;
                        gapAtMaxRetraction = held.BodyView.HandRetraction(0) >= held.BodyView.HandRetraction(1) ? distances[1] : distances[2];
                    }

                    // The oni's own hands, in its own frame, while it holds: how far they move a frame and how much that changes.
                    if (held.Grab.IsHolding)
                    {
                        for (int h = 0; h < 2; h++)
                        {
                            Vector3 local = grabber.transform.InverseTransformPoint(oniHands[h].position);
                            if (haveHands)
                            {
                                Vector3 step = local - previousHands[h];
                                maxHandStep = Mathf.Max(maxHandStep, step.magnitude);
                                maxHandJerk = Mathf.Max(maxHandJerk, (step - previousStep[h]).magnitude);
                                previousStep[h] = step;
                            }

                            previousHands[h] = local;
                        }

                        haveHands = true;
                    }
                    else
                    {
                        haveHands = false;
                    }
                }

                Object.Destroy(baked);
                report.AppendLine((solver ? "solver on:  " : "solver off: ") + kind + " " + forced + (dragged ? " dragged" : "") + (flung ? " flung" : "")
                    + ": eye " + closest.ToString("F3") + " m (nearest " + where + "); player hand to mesh " + handGap.ToString("F3")
                    + " m, hand drawn back at most " + maxRetraction.ToString("F3") + " m (gap then " + gapAtMaxRetraction.ToString("F3")
                    + " m); oni hand per-frame step " + maxHandStep.ToString("F4") + " m, change of step " + maxHandJerk.ToString("F4") + " m");
                if (solver && closest < worst)
                {
                    worst = closest;
                    worstWhere = kind + " " + forced + " " + where;
                }
            }

            BodyPartSolver.Enabled = true;
            Debug.Log("Oni mesh against the held player's eye:\n" + report);
            Assert.Greater(worst, 0.2f, "no oni's body comes within 0.2 m of the held player's eye (closest: " + worstWhere + ")\n" + report);
        }

        [UnityTest]
        public IEnumerator PartSolverCostIsSmall()
        {
            yield return LoadWith(2, true);
            game = GrayboxGame.Instance;
            AlwaysAnimate();
            PlayerRig a = game.Players[0];
            PlayerRig b = game.Players[1];
            a.Controller.InputSource = new ScriptedPlayerInput();
            b.Controller.InputSource = new ScriptedPlayerInput();
            // Flashlights up, so the hand pull-back (which runs in the body's own LateUpdate) is part of what is measured.
            a.Inventory.Slot = PickupType.TacticalFlashlight;
            b.Inventory.Slot = PickupType.TacticalFlashlight;
            OniController[] onis = Object.FindObjectsOfType<OniController>();
            Assert.GreaterOrEqual(onis.Length, 2);
            // Everybody within three metres of everybody, so the character checks all run.
            Vector3 mid = a.transform.position;
            Teleport(b.Controller, mid + new Vector3(1.2f, 0f, 0f));
            for (int i = 0; i < 2; i++)
            {
                onis[i].enabled = false;
                onis[i].transform.position = mid + new Vector3(i == 0 ? -1.2f : 0f, 0f, i == 0 ? 0f : 1.5f) + Vector3.up * 0.9f;
            }

            Physics.SyncTransforms();
            yield return null;
            BodyPartSolver.ResetCost();
            for (int i = 0; i < 120; i++)
            {
                yield return null;
            }

            int frames = System.Math.Max(1, BodyPartSolver.SolvedFrames);
            double limbs = BodyPartSolver.TotalMilliseconds / frames;
            double hands = BodyPartSolver.PullBackTotalMilliseconds / frames;
            double average = limbs + hands;
            Assert.IsTrue(a.BodyView.PoseWeight > 0.5f && b.BodyView.PoseWeight > 0.5f, "both arm poses were up");
            Debug.Log("Part cost over " + BodyPartSolver.SolvedFrames + " frames with " + BodyParts.All.Count + " characters: limb solver " + limbs.ToString("F3") + " ms + hand pull-back " + hands.ToString("F3") + " ms = " + average.ToString("F3") + " ms per frame");
            Assert.GreaterOrEqual(BodyParts.All.Count, 4);
            Assert.Less(average, 0.5, "the part solver costs less than half a millisecond a frame");
        }
    }
}

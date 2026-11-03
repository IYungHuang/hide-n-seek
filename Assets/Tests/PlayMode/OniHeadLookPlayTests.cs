using System.Collections;
using System.Collections.Generic;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// The oni's head follows where its rules say it looks (<see cref="OniHeadLook"/>, <see cref="HeadTurn"/>; the user's pick,
    /// 2026-11-02): looks only, the cone is never delayed. Tolerances: the head's flat forward is read from the bone after the clip and
    /// the look, so the difference to the sight is the look's own lag plus the integration of a 50 Hz physics and a frame loop; 4 degrees.
    /// </summary>
    public class OniHeadLookPlayTests : GrabArenaTests
    {
        private const float Tolerance = 4f;
        private Animator animator;
        private OniHeadLook look;
        private Vector3 facing = Vector3.right;

        [TearDown]
        public void HeadTearDown()
        {
            GrayboxBootstrap.ArchetypesEnabled = false; // the fixture's default (it was left on, and every later test met a Breaker and a Stalker)
        }

        private IEnumerator OniArena(OniArchetype kind)
        {
            GrayboxBootstrap.ArchetypesEnabled = kind != OniArchetype.Standard;
            yield return Load(1);
            game = GrayboxGame.Instance;
            rig = game.Players[0];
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
            animator = oni.GetComponentInChildren<Animator>();
            if (animator == null)
            {
                Assert.Ignore("no model for " + kind);
            }

            look = animator.GetComponent<OniHeadLook>();
            Assert.IsNotNull(look, "the view attaches the head look");
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            oni.HoldOff(600f);
            oni.TurnSharpness = 0f; // a stopped oni still turns toward its goal, far faster than a head does; these checks need a fixed facing
            Teleport(rig.Controller, rig.Controller.transform.position + Vector3.right * 30f);
            Vector3 centre = game.Map.Get(new RoomId(1, 1)).Center;
            oni.transform.rotation = Quaternion.LookRotation(facing);
            oni.MoveTo(centre + Vector3.up * (oni.CurrentHeight * 0.5f + 0.02f));
            Physics.SyncTransforms();
            yield return Press(Vector3.zero, 0f, 0.5f);
        }

        private Vector3 Right => Vector3.Cross(Vector3.up, facing);

        private IEnumerator Press(Vector3 direction, float speed, float seconds)
        {
            oni.ScriptedFacing = facing;
            oni.ScriptedPress = direction * speed;
            float until = Time.time + seconds;
            while (Time.time < until)
            {
                yield return null;
            }
        }

        // The face against the sight as far round as the face can stand from the pelvis (HeadTurn.RangeFor: about 69 degrees for the heavy
        // oni's helmet, so a side step's quarter turn shows as about 69).
        private float HeadVsSight()
        {
            float pelvis = oni.transform.eulerAngles.y;
            float sight = Mathf.Atan2(oni.SightDirection.x, oni.SightDirection.z) * Mathf.Rad2Deg;
            float reachable = HeadTurn.ClampToPelvis(pelvis, sight, look.Ranges.RangeFor(look.FaceShareOfHead));
            float face = Mathf.Atan2(look.FaceForward.x, look.FaceForward.z) * Mathf.Rad2Deg;
            return Mathf.Abs(HeadTurn.DeltaAngle(face, reachable));
        }

        [UnityTest]
        public IEnumerator AStandingHeavyOniLooksAlongItsFacing()
        {
            yield return OniArena(OniArchetype.Standard);
            yield return Press(Vector3.zero, 0f, 2f);
            Assert.Greater(look.Weight, 0.99f);
            Debug.Log($"[HeadLook] DIAG head {look.HeadForward} sight {oni.SightDirection} lookYaw {look.LookYaw} pelvis {oni.transform.eulerAngles.y} model fwd {look.transform.forward} speed {oni.PlanarVelocity.magnitude} auth {look.Authored}");
            Assert.Less(HeadVsSight(), Tolerance, "idle does not look around");
        }

        [UnityTest]
        public IEnumerator AWalkingHeavyOniLooksAlongItsSight()
        {
            yield return OniArena(OniArchetype.Standard);
            yield return Press(facing, 1.2f, 3f);
            Assert.Greater(oni.PlanarVelocity.magnitude, 0.5f, "setup: it walks");
            Assert.Less(HeadVsSight(), Tolerance);
        }

        [UnityTest]
        public IEnumerator ASideSteppingOniTurnsItsHeadToTheTravelAtTheHumanSpeed()
        {
            yield return OniArena(OniArchetype.Standard);
            yield return Press(Vector3.zero, 0f, 1f);
            Assert.Less(HeadVsSight(), Tolerance, "setup: head ahead");

            oni.ScriptedFacing = facing;
            oni.ScriptedPress = Right * 1f;
            float start = Time.time;
            float maxSpeed = 0f;
            float seconds10 = -1f;
            float jumpAt = -1f;
            float headAtJump = 0f;
            bool coneJumpedAtOnce = false;
            while (Time.time - start < 4f)
            {
                yield return null;
                maxSpeed = Mathf.Max(maxSpeed, look.LastTurnSpeed);
                bool sideways = oni.IsSideStepping && oni.PlanarVelocity.magnitude > HeavyOniCharacterView.StandingSpeed;
                if (jumpAt < 0f && sideways)
                {
                    jumpAt = Time.time;
                    headAtJump = HeadVsSight();
                    coneJumpedAtOnce = Vector3.Angle(oni.SightDirection, oni.PlanarVelocity) < 1f;
                }

                if (jumpAt >= 0f && seconds10 < 0f && HeadVsSight() < 10f)
                {
                    seconds10 = Time.time - jumpAt;
                }
            }

            Debug.Log($"[HeadLook] side step: sight jumps at {jumpAt - start:F2} s, head {headAtJump:F0} deg off at the jump, within 10 deg after {seconds10:F2} s, within {Tolerance} deg at the end {HeadVsSight():F1}, peak turn speed {maxSpeed:F0} deg/s, model turn time for 90 deg {HeadTurn.TurnSeconds(90f):F2} s");
            Assert.GreaterOrEqual(jumpAt, 0f, "setup: the sight turned with the travel");
            Assert.IsTrue(coneJumpedAtOnce, "the cone is the travel at once, whatever the head does");
            Assert.Greater(headAtJump, 30f, "the head lags the cone (looks only)");
            Assert.LessOrEqual(maxSpeed, HeadTurn.PeakSpeed + 1f, "never faster than the human peak");
            Assert.Greater(maxSpeed, 0.5f * HeadTurn.PeakSpeed, "it does turn at a human pace");
            Assert.Less(HeadVsSight(), Tolerance, "after the turn time the head looks along the travel");
        }

        [UnityTest]
        public IEnumerator TheLookDoesNotChangeTheSightTheRulesUse()
        {
            yield return OniArena(OniArchetype.Standard);
            yield return Press(Right, 1f, 1.5f);
            Assert.IsTrue(oni.IsSideStepping, "setup");
            Vector3 withLook = oni.SightDirection;
            bool seesWith = Sees();
            look.Disabled = true;
            yield return Seconds(0.5f);
            Assert.AreEqual(0f, look.Weight, 1e-3f);
            Vector3 without = oni.SightDirection;
            Assert.Less(Vector3.Angle(withLook, without), 1f, "the sight is the travel with or without the head's help");
            Assert.AreEqual(seesWith, Sees());
            look.Disabled = false;
        }

        private bool Sees()
        {
            Teleport(rig.Controller, oni.PhysicalPosition + Right * 5f + Vector3.down * 0.9f);
            Physics.SyncTransforms();
            return oni.EvaluateSight(rig);
        }

        [UnityTest]
        public IEnumerator TheLookFadesOutForARoarWholeOrUpperAndBackAfter()
        {
            yield return OniArena(OniArchetype.Standard);
            // Upper-body roar while walking.
            yield return Press(facing, 1.2f, 2f);
            Assert.Greater(look.Weight, 0.99f);
            oni.TriggerRoar();
            yield return Seconds(HeadTurn.FadeOutSeconds + 0.1f);
            Assert.AreEqual(0f, look.Weight, 1e-3f, "faded out for the upper-body roar");
            Assert.IsTrue(look.Authored);
            yield return Seconds(0.4f);
            Assert.AreEqual(0f, look.Weight, 1e-3f, "and stays out while it roars");
            yield return Until(() => look.Weight > 0.99f, 20f);
            Debug.Log($"[HeadLook] DIAG roar end: weight {look.Weight} base {animator.GetCurrentAnimatorStateInfo(0).shortNameHash == Animator.StringToHash("Locomotion")} trans {animator.IsInTransition(0)} upperW {animator.GetLayerWeight(1)} stunned {oni.IsStunned} grabbing {oni.IsGrabbing}");
            Assert.Greater(look.Weight, 0.99f, "and fades back in after");

            // Whole-body roar standing.
            oni.ScriptedPress = Vector3.zero;
            yield return Seconds(1.5f);
            oni.TriggerRoar();
            yield return Seconds(HeadTurn.FadeOutSeconds + 0.1f);
            Assert.AreEqual(0f, look.Weight, 1e-3f, "faded out for the whole-body roar");
            yield return Until(() => look.Weight > 0.99f, 20f);
            Assert.Greater(look.Weight, 0.99f);
        }

        [UnityTest]
        public IEnumerator TheLookFadesOutForAnAttack()
        {
            yield return OniArena(OniArchetype.Standard);
            yield return Press(Vector3.zero, 0f, 1f);
            oni.GetComponentInChildren<HeavyOniCharacterView>().TriggerAttack();
            yield return Seconds(HeadTurn.FadeOutSeconds + 0.1f);
            Assert.AreEqual(0f, look.Weight, 1e-3f);
            yield return Until(() => look.Weight > 0.99f, 20f);
            Assert.Greater(look.Weight, 0.99f);
        }

        [UnityTest]
        public IEnumerator AStalkerWalksAndSideStepsWithItsHeadOnTheSight()
        {
            yield return OniArena(OniArchetype.Stalker);
            Assert.IsNotNull(oni.GetComponentInChildren<StalkerOniCharacterView>(), "setup: the stalker's model");
            yield return Press(facing, 1.5f, 3f);
            Assert.Greater(oni.PlanarVelocity.magnitude, 0.5f);
            Assert.Less(HeadVsSight(), Tolerance, "walking");
            yield return Press(Right, 1f, 3f);
            Debug.Log($"[HeadLook] stalker side step: sideStepping {oni.IsSideStepping}, head vs sight {HeadVsSight():F1}");
            Assert.Less(HeadVsSight(), Tolerance, "side step");
        }

        [UnityTest]
        public IEnumerator TheHelmetIsTurnedOntoTheSightByTheTrunkMakingUpTheRest()
        {
            yield return OniArena(OniArchetype.Standard);
            yield return Press(Right, 1f, 3f);
            Assert.IsTrue(oni.IsSideStepping);
            Transform headBone = System.Array.Find(animator.GetComponentsInChildren<Transform>(), b => b.name == "Head");
            Transform chestBone = System.Array.Find(animator.GetComponentsInChildren<Transform>(), b => b.name == "Chest");
            Debug.Log($"[HeadLook] DIAG humanoid chest {animator.GetBoneTransform(HumanBodyBones.Chest)?.name} upperChest {animator.GetBoneTransform(HumanBodyBones.UpperChest)?.name} spine {animator.GetBoneTransform(HumanBodyBones.Spine)?.name} neck {animator.GetBoneTransform(HumanBodyBones.Neck)?.name} head {animator.GetBoneTransform(HumanBodyBones.Head)?.name}");
            SkinnedMeshRenderer skin = null;
            var helmet = new List<int>();
            foreach (SkinnedMeshRenderer candidate in animator.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                List<int> found = HelmetVertices(candidate, headBone, chestBone);
                Debug.Log($"[HeadLook] DIAG skin {candidate.name}: {found.Count} helmet vertices of {candidate.sharedMesh.vertexCount}");
                if (found.Count > helmet.Count)
                {
                    helmet = found;
                    skin = candidate;
                }
            }

            Assert.Greater(helmet.Count, 50, "setup: found the helmet's vertices (head 0.4, chest 0.6)");
            yield return HelmetTurn(skin, helmet);
        }

        private static List<int> HelmetVertices(SkinnedMeshRenderer skin, Transform headBone, Transform chestBone)
        {
            BoneWeight[] weights = skin.sharedMesh.boneWeights;
            Transform[] bones = skin.bones;
            var helmet = new List<int>();
            for (int v = 0; v < weights.Length; v++)
            {
                float onHead = 0f, onChest = 0f;
                AddWeight(weights[v].boneIndex0, weights[v].weight0, bones, headBone, chestBone, ref onHead, ref onChest);
                AddWeight(weights[v].boneIndex1, weights[v].weight1, bones, headBone, chestBone, ref onHead, ref onChest);
                AddWeight(weights[v].boneIndex2, weights[v].weight2, bones, headBone, chestBone, ref onHead, ref onChest);
                AddWeight(weights[v].boneIndex3, weights[v].weight3, bones, headBone, chestBone, ref onHead, ref onChest);
                if (onHead > 0.3f && onHead < 0.5f && onChest > 0.5f)
                {
                    helmet.Add(v);
                }
            }

            if (helmet.Count == 0)
            {
                var stats = new Dictionary<string, int>();
                for (int v = 0; v < weights.Length; v++)
                {
                    float onHead = 0f, onChest = 0f;
                    AddWeight(weights[v].boneIndex0, weights[v].weight0, bones, headBone, chestBone, ref onHead, ref onChest);
                    AddWeight(weights[v].boneIndex1, weights[v].weight1, bones, headBone, chestBone, ref onHead, ref onChest);
                    AddWeight(weights[v].boneIndex2, weights[v].weight2, bones, headBone, chestBone, ref onHead, ref onChest);
                    AddWeight(weights[v].boneIndex3, weights[v].weight3, bones, headBone, chestBone, ref onHead, ref onChest);
                    if (onHead > 0f)
                    {
                        string key = $"head {Mathf.Round(onHead * 10f) / 10f} chest {Mathf.Round(onChest * 10f) / 10f}";
                        stats[key] = stats.TryGetValue(key, out int n) ? n + 1 : 1;
                    }
                }

                foreach (KeyValuePair<string, int> pair in stats)
                {
                    Debug.Log($"[HeadLook] DIAG weights {pair.Key}: {pair.Value}");
                }

                Debug.Log($"[HeadLook] DIAG head bone {headBone.name} chest bone {chestBone.name} in skin: {System.Array.IndexOf(bones, headBone)} {System.Array.IndexOf(bones, chestBone)}");
            }

            return helmet;
        }

        private IEnumerator HelmetTurn(SkinnedMeshRenderer skin, List<int> helmet)
        {
            yield return null;
            var baked = new Mesh();
            skin.BakeMesh(baked, true);
            Vector3[] withLook = Positions(baked, skin, helmet);
            float headWith = Mathf.Atan2(look.HeadForward.x, look.HeadForward.z) * Mathf.Rad2Deg;
            float faceWith = Mathf.Atan2(look.FaceForward.x, look.FaceForward.z) * Mathf.Rad2Deg;
            float faceVsSight = HeadVsSight();
            Transform chest = System.Array.Find(animator.GetComponentsInChildren<Transform>(), b => b.name == "Chest");
            Transform spine = animator.GetBoneTransform(HumanBodyBones.Spine);
            Quaternion chestWith = chest.rotation;
            Quaternion spineWith = spine.rotation;
            animator.Update(0f); // the plain clip at the same instant
            skin.BakeMesh(baked, true);
            Vector3[] plain = Positions(baked, skin, helmet);
            float headPlain = Mathf.Atan2(look.HeadForward.x, look.HeadForward.z) * Mathf.Rad2Deg;
            float facePlain = Mathf.Atan2(look.FaceForward.x, look.FaceForward.z) * Mathf.Rad2Deg;
            float faceTurn = HeadTurn.DeltaAngle(facePlain, faceWith);

            float headTurn = HeadTurn.DeltaAngle(headPlain, headWith);
            float helmetTurn = YawBetween(plain, withLook);
            float chestTurn = HeadTurn.DeltaAngle(0f, (chestWith * Quaternion.Inverse(chest.rotation)).eulerAngles.y);
            float spineTurn = HeadTurn.DeltaAngle(0f, (spineWith * Quaternion.Inverse(spine.rotation)).eulerAngles.y);
            Debug.Log($"[HeadLook] added by the look: spine {spineTurn:F1}, chest {chestTurn:F1} (carried), head bone world {headTurn:F1}; sight is {Vector3.SignedAngle(oni.transform.forward, oni.SightDirection, Vector3.up):F0} deg off the body; plain clip head {HeadTurn.DeltaAngle(Mathf.Atan2(oni.transform.forward.x, oni.transform.forward.z) * Mathf.Rad2Deg, headPlain):F1} off the body");
            Debug.Log($"[HeadLook] helmet: {helmet.Count} vertices; head bone turned {headTurn:F1} deg by the look, the helmet's vertices {helmetTurn:F1} deg ({helmetTurn / headTurn * 100f:F0} % of it)");
            Assert.Greater(Mathf.Abs(headTurn), 10f, "setup: the look turns the head");
            Assert.AreEqual(Mathf.Sign(headTurn), Mathf.Sign(helmetTurn), "the helmet turns the same way");
            Debug.Log($"[HeadLook] face (0.4 head, 0.6 chest) turned {faceTurn:F1} deg by the look; helmet vertices {helmetTurn:F1}; face vs sight {faceVsSight:F1} deg (within the reachable)");
            Assert.Less(Mathf.Abs(helmetTurn), Mathf.Abs(headTurn), "the head bone turns further than the helmet shows (0.4 head, 0.6 chest)");
            Assert.AreEqual(faceTurn, helmetTurn, 0.15f * Mathf.Abs(faceTurn) + 1f, "the helmet's vertices turn as the face rule says");
            Assert.Less(faceVsSight, Tolerance, "and the helmet looks along the sight as far round as it can (the trunk makes up the rest)");
        }

        private static void AddWeight(int index, float weight, Transform[] bones, Transform head, Transform chest, ref float onHead, ref float onChest)
        {
            if (weight <= 0f) return;
            if (bones[index] == head) onHead += weight;
            if (bones[index] == chest) onChest += weight;
        }

        private static Vector3[] Positions(Mesh baked, SkinnedMeshRenderer skin, List<int> indices)
        {
            Vector3[] all = baked.vertices;
            Matrix4x4 toWorld = skin.transform.localToWorldMatrix;
            var result = new Vector3[indices.Count];
            for (int i = 0; i < indices.Count; i++)
            {
                result[i] = toWorld.MultiplyPoint3x4(all[indices[i]]);
            }

            return result;
        }

        /// <summary>The yaw (degrees) that best turns the first cloud into the second about the vertical through the centroid (2D Procrustes).</summary>
        private static float YawBetween(Vector3[] a, Vector3[] b)
        {
            Vector2 ca = Vector2.zero, cb = Vector2.zero;
            for (int i = 0; i < a.Length; i++)
            {
                ca += new Vector2(a[i].x, a[i].z);
                cb += new Vector2(b[i].x, b[i].z);
            }

            ca /= a.Length;
            cb /= b.Length;
            float dot = 0f, cross = 0f;
            for (int i = 0; i < a.Length; i++)
            {
                Vector2 p = new Vector2(a[i].x, a[i].z) - ca;
                Vector2 q = new Vector2(b[i].x, b[i].z) - cb;
                dot += p.x * q.x + p.y * q.y;
                cross += p.x * q.y - p.y * q.x;
            }

            // A positive Unity yaw turns +z toward +x (clockwise from above); the cross above is counter-clockwise in (x, z).
            return -Mathf.Atan2(cross, dot) * Mathf.Rad2Deg;
        }
    }
}

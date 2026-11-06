using System.Collections;
using HideNSeek.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// Shared setup of the door push tests: a closed swing door in the spawn room, one oni of the wanted archetype three metres short of it.
    /// The heavy onis push a door with their hands, relaxed (the user's pick, 2026-11-02): the arms box comes out toward a leaf within
    /// reach (<see cref="PushHands"/>, the measured palms), the upper-body push layer follows that rule state, and the head look keeps
    /// its neck and head. Looks follow contacts: the layer rises with the hands and falls when they leave the leaf.
    /// </summary>
    public abstract class PushDoorArenaTests : GrabArenaTests
    {
        /// <summary>Half of the door leaf's thickness (Door.LeafThickness 0.08 m).</summary>
        protected const float LeafHalfThickness = 0.04f;

        protected Door door;
        protected Vector3 toward;
        protected Animator animator;
        protected OniHeadLook look;
        protected HeavyOniCharacterView view;

        [TearDown]
        public void PushTearDown()
        {
            // Back to the test default (PlayModeSetUp): left on, every later test got a Breaker and a Stalker instead of standard onis.
            GrayboxBootstrap.ArchetypesEnabled = false;
        }

        protected static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        protected IEnumerator DoorArena(OniArchetype kind)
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
            view = oni.GetComponentInChildren<HeavyOniCharacterView>();
            look = animator != null ? animator.GetComponent<OniHeadLook>() : null;
            if (animator != null)
            {
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }

            RoomId spawn = RoomMap.ToId(game.Map.Nearest(game.SpawnPosition));
            foreach (Door each in game.Map.Doors)
            {
                each.ForceClose();
                if (door != null || each.Kind != DoorKind.StandardSwing)
                {
                    continue;
                }

                if (each.RoomA.Equals(spawn))
                {
                    door = each;
                    toward = each.Normal;
                }
                else if (each.RoomB.Equals(spawn))
                {
                    door = each;
                    toward = -each.Normal;
                }
            }

            Assert.IsNotNull(door, "the spawn room has a swing door");
            toward.y = 0f;
            toward.Normalize();
            oni.HoldOff(600f);
            oni.TurnSharpness = 0f;
            Vector3 away = door.Midpoint - toward * 12f;
            Teleport(rig.Controller, new Vector3(away.x, 0.05f, away.z));
            Vector3 start = door.Midpoint - toward * 3f;
            oni.transform.rotation = Quaternion.LookRotation(toward);
            oni.MoveTo(new Vector3(start.x, oni.CurrentHeight * 0.5f + 0.02f, start.z));
            Physics.SyncTransforms();
            oni.ScriptedFacing = toward;
            oni.ScriptedPress = Vector3.zero;
            yield return Seconds(0.5f);
        }

        /// <summary>The deepest the two colliders overlap right now (0 when they do not).</summary>
        protected static float Overlap(Collider a, Collider b)
        {
            if (a == null || b == null || !a.enabled || !b.enabled || Physics.GetIgnoreCollision(a, b))
            {
                return 0f;
            }

            return Physics.ComputePenetration(
                a, a.transform.position, a.transform.rotation, b, b.transform.position, b.transform.rotation, out _, out float depth)
                ? depth : 0f;
        }

        protected float Along(Vector3 point) => Vector3.Dot(point - door.Midpoint, toward);

        /// <summary>Records which of the oni's colliders the physics engine first reports touching a door leaf, and the leaf's angle right then.</summary>
        private sealed class LeafTouchRecorder : MonoBehaviour
        {
            public Collider First;
            public float AngleAtFirst = -1f;

            private void OnCollisionEnter(Collision collision) => Note(collision);

            private void OnCollisionStay(Collision collision) => Note(collision);

            private void Note(Collision collision)
            {
                if (First != null || !collision.collider.name.StartsWith("Leaf"))
                {
                    return;
                }

                First = collision.GetContact(0).thisCollider;
                AngleAtFirst = Mathf.Abs(Mathf.DeltaAngle(0f, collision.collider.attachedRigidbody.rotation.eulerAngles.y));
            }
        }

        /// <summary>Walks into the closed door and records what the test needs; ends once the oni is 2.5 m past it (or the time is up).</summary>
        protected sealed class Walk
        {
            public Collider FirstTouch;
            public float LeafAngleAtFirstTouch = -1f;
            public float ArmourToLeafAtFirstTouch = -1f;
            public float PeakPushWeight;
            public float PeakLeafAngle;
            public float HeadVsSightWhilePushing = -1f;
            public float LookWeightWhilePushing = -1f;
            public bool PushingSeen;
            public bool PushingBeforeTouch;
            public bool Passed;
        }

        protected IEnumerator WalkInto(Walk walk, float speed)
        {
            Collider[] leaves = { door.LeafCollider(0), door.LeafCollider(1) };
            LeafTouchRecorder recorder = oni.gameObject.AddComponent<LeafTouchRecorder>();
            oni.ScriptedPress = toward * speed;
            float until = Time.time + 12f;
            while (Time.time < until && Along(oni.transform.position) < 2.5f)
            {
                yield return new WaitForFixedUpdate();
                float angle = 0f;
                foreach (Collider leaf in leaves)
                {
                    if (leaf != null)
                    {
                        angle = Mathf.Max(angle, Mathf.Abs(Mathf.DeltaAngle(0f, leaf.attachedRigidbody.rotation.eulerAngles.y)));
                    }
                }

                walk.PeakLeafAngle = Mathf.Max(walk.PeakLeafAngle, angle);
                if (walk.FirstTouch == null && recorder.First != null)
                {
                    walk.FirstTouch = recorder.First;
                    walk.LeafAngleAtFirstTouch = recorder.AngleAtFirst;
                    float face = oni.Armour != null ? oni.Body.ArmourFront : oni.Body.Radius;
                    walk.ArmourToLeafAtFirstTouch = -Along(oni.transform.position) - face - LeafHalfThickness;
                }

                if (oni.IsPushingDoor)
                {
                    walk.PushingSeen = true;
                    walk.PushingBeforeTouch |= walk.FirstTouch == null;
                    if (animator.layerCount > HeavyOniCharacterView.PushLayer)
                    {
                        float weight = animator.GetLayerWeight(HeavyOniCharacterView.PushLayer);
                        if (weight >= walk.PeakPushWeight)
                        {
                            walk.PeakPushWeight = weight;
                        }

                        if (weight > 0.99f && look != null)
                        {
                            walk.HeadVsSightWhilePushing = Mathf.Max(walk.HeadVsSightWhilePushing, Vector3.Angle(look.FaceForward, oni.SightDirection));
                            walk.LookWeightWhilePushing = walk.LookWeightWhilePushing < 0f ? look.Weight : Mathf.Min(walk.LookWeightWhilePushing, look.Weight);
                        }
                    }
                }
            }

            walk.Passed = Along(oni.transform.position) >= 2.5f;
            Object.Destroy(recorder);
        }
    }

    public class OniPushDoorPlayTests : PushDoorArenaTests
    {
        [UnityTest]
        public IEnumerator TheArmsBoxIsTheMeasuredPalmsAndComesOutOnlyTowardADoorLeafWithinReach([ValueSource(nameof(Kinds))] OniArchetype kind)
        {
            yield return DoorArena(kind);
            BodySpec body = oni.Body;
            Assert.IsNotNull(oni.Hands, kind + " has an arms box (an armoured oni keeps it for doors)");
            Assert.IsTrue(oni.Hands.ForDoors);
            Assert.IsFalse(oni.Hands.ForProps, "the armour is the chest for a prop; the hands are for doors only");
            Assert.IsFalse(oni.Hands.IsOut, "standing in the open the hands are away");
            Assert.IsFalse(oni.IsPushingDoor);

            oni.ScriptedPress = toward * oni.PatrolSpeed;
            bool sized = false;
            float until = Time.time + 8f;
            while (Time.time < until && !sized)
            {
                yield return new WaitForFixedUpdate();
                if (oni.Hands.IsOutForDoor)
                {
                    BoxCollider box = (BoxCollider)oni.Hands.Collider;
                    float feet = oni.Capsule.center.y - oni.Capsule.height * 0.5f;
                    Assert.AreEqual(2f * body.Radius, box.size.x, 1e-4f, "as wide as the capsule (the player's arms)");
                    Assert.AreEqual(PushHands.Thickness, box.size.y, 1e-4f, "as thick as an arm");
                    Assert.AreEqual(PushHands.Depth, box.size.z, 1e-4f);
                    Assert.AreEqual(body.ShoulderHeight, box.center.y - feet, 1e-3f, "at the measured shoulder height");
                    // No further than a torso half depth and a bent arm, and a step short of it when it has just met the leaf (the hands stop at the leaf).
                    float reach = body.TorsoHalfDepth + body.ArmReach * GrabGeometry.ReachBend;
                    Assert.LessOrEqual(box.center.z + box.size.z * 0.5f, reach + 1e-4f, "front face: at most a torso half depth and a bent arm");
                    Assert.Greater(box.center.z + box.size.z * 0.5f, reach - 0.1f, "front face: at the first touch of a leaf that was out of reach");
                    Assert.Greater(box.center.z + box.size.z * 0.5f, body.ArmourFront, "in front of the chest armour");
                    Assert.AreSame(oni.Rigid, box.attachedRigidbody, "part of the oni's rigid body");
                    sized = true;
                }
            }

            Assert.IsTrue(sized, "the hands came out toward the closed door");
            Assert.LessOrEqual(-Along(oni.transform.position), PushHands.DoorFront(body) + 0.2f, "and only once the leaf was about an arm's length ahead");
        }

        public static OniArchetype[] Kinds => new[] { OniArchetype.Standard, OniArchetype.Breaker };

        /// <summary>
        /// Arms do not reach through a door post: a Breaker walking along a wall with a post ahead and a leaf at the edge of its reach held
        /// itself off the post with solid hands and stood there pressing for about 16 s (OniNeverStandsStillExceptWhileScanning, 7 of 8 runs of one seed).
        /// </summary>
        [UnityTest]
        public IEnumerator TheHandsStayInWhenADoorPostIsInTheirWay()
        {
            yield return DoorArena(OniArchetype.Breaker);
            Vector3 along = (door.HingeB - door.HingeA).normalized;
            Vector3 at = door.Midpoint - toward * 1.4f + along * 1.025f;
            oni.transform.rotation = Quaternion.LookRotation(toward);
            oni.MoveTo(new Vector3(at.x, oni.CurrentHeight * 0.5f + 0.02f, at.z));
            oni.ScriptedPress = toward * oni.PatrolSpeed;
            float until = Time.time + 0.5f;
            while (Time.time < until)
            {
                yield return new WaitForFixedUpdate();
                Assert.IsFalse(oni.Hands.IsOut, "the post is in the hands' way");
            }

            oni.ScriptedPress = Vector3.zero;
        }

        [UnityTest]
        public IEnumerator AnOniWalkingIntoAClosedDoorRaisesThePushLayerAndTheLeafMeetsTheHandsFirst([ValueSource(nameof(Kinds))] OniArchetype kind)
        {
            yield return DoorArena(kind);
            Assert.IsNotNull(view, "a heavy model with the view");
            Assert.Greater(animator.layerCount, HeavyOniCharacterView.PushLayer, "the controller has the push layer (Hide-N-Seek > Rebuild Heavy Oni Animator)");
            Assert.AreEqual(0f, animator.GetLayerWeight(HeavyOniCharacterView.PushLayer), 1e-4f, "away from a door the layer is out");

            var walk = new Walk();
            yield return WalkInto(walk, oni.PatrolSpeed);

            Debug.Log($"MEASURE push {kind}: first touch {(walk.FirstTouch != null ? walk.FirstTouch.name : "none")} at leaf angle {walk.LeafAngleAtFirstTouch:F2}, " +
                      $"chest face to leaf {walk.ArmourToLeafAtFirstTouch:F2} m, peak leaf angle {walk.PeakLeafAngle:F1}, peak push weight {walk.PeakPushWeight:F2}, " +
                      $"head vs sight {walk.HeadVsSightWhilePushing:F1}, look weight {walk.LookWeightWhilePushing:F2}");
            Assert.IsTrue(walk.Passed, "the oni walked through the door");
            Assert.IsNotNull(walk.FirstTouch);
            Assert.AreSame(oni.Hands.Collider, walk.FirstTouch, "the leaf first met the hands, not the armour, shoulders, legs or capsule");
            // The leaf has moved at most the one physics step in which the hands met it: speed x step plus the contact offset, at the
            // shortest lever a palm can touch it (from the hinge at the doorway's edge to the nearest edge of the hands' span).
            float lever = door.Definition.OpeningWidth * 0.5f - oni.Body.Radius;
            float bound = (oni.PatrolSpeed * Time.fixedDeltaTime + Physics.defaultContactOffset) / lever * Mathf.Rad2Deg;
            Assert.LessOrEqual(walk.LeafAngleAtFirstTouch, bound, "the leaf was shut but for one step when the hands met it: it starts to turn there");
            Assert.Greater(walk.ArmourToLeafAtFirstTouch, PushHands.DoorFront(oni.Body) - oni.Body.ArmourFront - 0.25f, "so the chest is still an arm's length from it");
            Assert.IsTrue(walk.PushingBeforeTouch || walk.PushingSeen, "the rule state said pushing");
            Assert.Greater(walk.PeakLeafAngle, 20f, "the door was pushed open");
            Assert.Greater(walk.PeakPushWeight, 0.99f, "the push layer came fully in");
            // The barge keeps its trunk turned 30 degrees (the shoulder leads) and the heavy onis' neck turns only 30 degrees, of which
            // the helmet shows 0.4 (OniLooks.HeavyHeadRanges, the user's pick, 2026-11-03), so while it shoulders a door the helmet is
            // turned toward the sight but stays up to the pose's twist off it.
            Assert.Less(walk.HeadVsSightWhilePushing, 30f, "the head turns toward the sight as far as the neck goes while the hands push");
            Assert.Greater(walk.LookWeightWhilePushing, 0.99f, "the head look is not faded out by the push layer");

            yield return Seconds(0.6f);
            Assert.IsFalse(oni.IsPushingDoor, "past the door the hands are away");
            Assert.Less(animator.GetLayerWeight(HeavyOniCharacterView.PushLayer), 0.01f, "and the layer is back out");
        }

        /// <summary>
        /// The heavy oni's one-handed barge (the user's pick, 2026-11-03) reaches the oni as authored: the right hand ahead of its own
        /// shoulder at chest height, the left arm down at the side, the trunk turned so the right shoulder leads. (The two-handed
        /// draft once came out about 25 degrees to one side because its file's hips bone was yawed; poses are moved onto the
        /// survivor's rig by joint directions since.)
        /// </summary>
        [UnityTest]
        public IEnumerator TheOneHandedPushHasTheRightHandAheadOfItsShoulderAndTheRightShoulderLeading([ValueSource(nameof(Kinds))] OniArchetype kind)
        {
            yield return DoorArena(kind);
            view.ForcePush = true;
            oni.ScriptedPress = Vector3.zero;
            yield return Seconds(1f);
            Vector3 Local(HumanBodyBones bone) => oni.transform.InverseTransformPoint(animator.GetBoneTransform(bone).position);
            Vector3 lh = Local(HumanBodyBones.LeftHand), rh = Local(HumanBodyBones.RightHand);
            Vector3 lu = Local(HumanBodyBones.LeftUpperArm), ru = Local(HumanBodyBones.RightUpperArm);
            Debug.Log($"MEASURE one-hand pose {kind}: left hand {lh} right hand {rh} left shoulder {lu} right shoulder {ru}");
            Assert.Greater(rh.z - ru.z, 0.3f, "the right hand is out in front of its shoulder");
            Assert.Less(Mathf.Abs(rh.x - ru.x), 0.25f, "nearly straight ahead of it");
            Assert.Less(ru.y - rh.y, 0.5f, "at chest to shoulder height");
            Assert.Greater(lu.y - lh.y, 0.3f, "the left hand is down at the side");
            Assert.Less(lh.z - lu.z, 0.3f, "not pushing");
            Assert.Greater(ru.z, lu.z, "the right shoulder leads");
        }

        [UnityTest]
        public IEnumerator ARoarOnTheUpperBodyWinsOverThePush()
        {
            yield return DoorArena(OniArchetype.Standard);
            // Slowly, so the hands stay on the leaf for a few seconds.
            oni.ScriptedPress = toward * 0.5f;
            yield return Until(() => oni.IsPushingDoor && animator.GetLayerWeight(HeavyOniCharacterView.PushLayer) > 0.99f, 8f);
            Assert.IsTrue(oni.IsPushingDoor, "setup: the hands are on the door");
            Assert.Greater(animator.GetLayerWeight(HeavyOniCharacterView.PushLayer), 0.99f, "setup: the push layer is in");

            oni.TriggerRoar();
            yield return Seconds(0.5f);
            Assert.IsTrue(oni.IsPushingDoor, "still at the door");
            Assert.Greater(animator.GetLayerWeight(1), 0.99f, "the upper body roars");
            Assert.Less(animator.GetLayerWeight(HeavyOniCharacterView.PushLayer), 0.01f, "the roar takes the arms: the push layer is out");
            Assert.IsTrue(look.Authored, "the roar is an authored head performance: the look steps aside as before");
        }

        [UnityTest]
        public IEnumerator TheStalkerPushesADoorWithItsHandsInTheHeavyOnisPose()
        {
            // The user's pick, 2026-11-03: the Stalker plays the same push pose.
            yield return DoorArena(OniArchetype.Stalker);
            Assert.IsTrue(oni.Body.PushesDoorsWithHands);
            Assert.IsNotNull(oni.Hands);
            Assert.IsTrue(oni.Hands.ForDoors);
            var stalkerView = oni.GetComponentInChildren<StalkerOniCharacterView>();
            Assert.IsNotNull(stalkerView, "the Stalker model with its view");
            Assert.Greater(animator.layerCount, StalkerOniCharacterView.PushLayer, "the controller has the push layer (Hide-N-Seek > Rebuild Stalker Animator)");

            oni.ScriptedPress = toward * 0.5f;
            yield return Until(() => oni.IsPushingDoor && animator.GetLayerWeight(StalkerOniCharacterView.PushLayer) > 0.99f, 8f);
            Assert.IsTrue(oni.IsPushingDoor, "its hands are on the door");
            Assert.Greater(animator.GetLayerWeight(StalkerOniCharacterView.PushLayer), 0.99f, "and the push pose is in");
            Assert.IsFalse(look.Authored, "the push layer is not a head performance: the look keeps the head");
        }
    }
}

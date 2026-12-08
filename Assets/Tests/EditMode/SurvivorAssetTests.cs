using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace HideNSeek.Tests
{
    /// <summary>The player's full-body model and its clips: import flags and the Animator controller the body view drives.</summary>
    public class SurvivorAssetTests
    {
        private const string Folder = "Assets/Art/Characters/Survivor";
        private const string ModelPath = Folder + "/Survivor.fbx";
        private const string ControllerPath = Folder + "/Survivor.controller";
        private static readonly string[] LoopClips = { "Idle", "Walking", "Running", "FastRun", "CrouchedWalking", "CrouchIdle" };
        private static readonly string[] OneShotClips = { "RunningSlide", "StumbleBackwards" };

        private static string ClipPath(string name) => Folder + "/Animations/" + name + ".fbx";

        private static AnimationClip LoadClip(string name)
        {
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(ClipPath(name)))
            {
                AnimationClip clip = asset as AnimationClip;
                if (clip != null && !clip.name.StartsWith("__preview__"))
                {
                    return clip;
                }
            }

            return null;
        }

        [Test]
        public void TheModelIsHumanoid()
        {
            ModelImporter importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            Assert.NotNull(importer, "the survivor model is imported");
            Assert.AreEqual(ModelImporterAnimationType.Human, importer.animationType);
            Avatar avatar = AssetDatabase.LoadAssetAtPath<Avatar>(ModelPath);
            Assert.NotNull(avatar, "an avatar comes with the model");
            Assert.IsTrue(avatar.isValid && avatar.isHuman, "the avatar is a valid humanoid");
        }

        [Test]
        public void TheModelHasABodyArmsAndAHead()
        {
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            Assert.NotNull(model);
            Assert.NotNull(FindChild(model.transform, "Body"), "Body (headless)");
            Assert.NotNull(FindChild(model.transform, "Body_Head"), "Body_Head (head and hair)");
            Transform arms = FindChild(model.transform, "Body_Arms");
            Assert.NotNull(arms, "Body_Arms (forearms and hands)");
            Assert.IsInstanceOf<SkinnedMeshRenderer>(arms.GetComponent<Renderer>());
            Assert.Greater(arms.GetComponent<SkinnedMeshRenderer>().sharedMesh.triangles.Length / 3, 3000, "arms have their own faces");
        }

        [Test]
        public void EveryClipIsHumanoid()
        {
            foreach (string name in LoopClips)
            {
                AssertClipImport(name);
            }

            foreach (string name in OneShotClips)
            {
                AssertClipImport(name);
            }
        }

        private static void AssertClipImport(string name)
        {
            ModelImporter importer = AssetImporter.GetAtPath(ClipPath(name)) as ModelImporter;
            Assert.NotNull(importer, name);
            Assert.AreEqual(ModelImporterAnimationType.Human, importer.animationType, name);
            Avatar avatar = AssetDatabase.LoadAssetAtPath<Avatar>(ClipPath(name));
            Assert.IsTrue(avatar != null && avatar.isValid && avatar.isHuman, name + " has a valid humanoid avatar");
        }

        [Test]
        public void LoopClipsLoop()
        {
            foreach (string name in LoopClips)
            {
                AnimationClip clip = LoadClip(name);
                Assert.NotNull(clip, name);
                Assert.IsTrue(clip.isLooping, name + " loops");
            }

            foreach (string name in OneShotClips)
            {
                AnimationClip clip = LoadClip(name);
                Assert.NotNull(clip, name);
                Assert.IsFalse(clip.isLooping, name + " plays once");
            }
        }

        [Test]
        public void ClipsDoNotMoveTheRoot()
        {
            foreach (string name in LoopClips)
            {
                AssertBaked(name, false);
            }

            foreach (string name in OneShotClips)
            {
                AssertBaked(name, true);
            }
        }

        [Test]
        public void ClipsRetargetAgainstTheModelsRestPose()
        {
            // A skin-less clip file's own pose made a bad avatar rest (the sprint's left foot came out twisted 60 and rolled 90 degrees).
            Avatar model = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Avatar>().First();
            Dictionary<string, Quaternion> rest = model.humanDescription.skeleton.ToDictionary(b => b.name, b => b.rotation);
            foreach (string name in LoopClips.Concat(OneShotClips))
            {
                ModelImporter importer = AssetImporter.GetAtPath(ClipPath(name)) as ModelImporter;
                foreach (string bone in new[] { "mixamorig:LeftFoot", "mixamorig:RightFoot", "mixamorig:LeftLeg", "mixamorig:RightLeg" })
                {
                    SkeletonBone clipBone = importer.humanDescription.skeleton.First(b => b.name == bone);
                    Assert.Less(Quaternion.Angle(clipBone.rotation, rest[bone]), 0.1f, name + " " + bone + " rests as the model does");
                }
            }
        }

        private static void AssertBaked(string name, bool travel)
        {
            ModelImporter importer = AssetImporter.GetAtPath(ClipPath(name)) as ModelImporter;
            Assert.NotNull(importer, name);
            ModelImporterClipAnimation[] clips = importer.clipAnimations;
            Assert.IsNotEmpty(clips, name + " has an explicit clip setting");
            foreach (ModelImporterClipAnimation clip in clips)
            {
                // Loops keep their travel out of the pose (baked, the sprint's body swung sideways and the feet skated).
                Assert.AreEqual(travel, clip.lockRootPositionXZ, name + " XZ baked into the pose: " + travel);
                Assert.IsTrue(clip.lockRootHeightY, name + " Y baked into the pose");
                Assert.IsTrue(clip.lockRootRotation, name + " rotation baked into the pose");
            }
        }

        [Test]
        public void TheControllerHasTheParameters()
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            Assert.NotNull(controller, "the survivor controller exists");
            AssertParameter(controller, "Speed", AnimatorControllerParameterType.Float);
            AssertParameter(controller, "Crouched", AnimatorControllerParameterType.Bool);
            AssertParameter(controller, "Sliding", AnimatorControllerParameterType.Bool);
            AssertParameter(controller, "KnockedDown", AnimatorControllerParameterType.Trigger);
            AssertParameter(controller, "Held", AnimatorControllerParameterType.Bool);

            AnimatorControllerLayer layer = controller.layers[0];
            Assert.IsTrue(layer.iKPass, "the hands are placed by IK");
            string[] names = new string[layer.stateMachine.states.Length];
            for (int i = 0; i < names.Length; i++)
            {
                names[i] = layer.stateMachine.states[i].state.name;
            }

            foreach (string state in new[] { "Locomotion", "Crouch", "Slide", "Stumble" })
            {
                Assert.Contains(state, names, "state " + state);
            }
        }

        [Test]
        public void TheLocomotionTreeFollowsSpeed()
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            Assert.NotNull(controller);
            BlendTree tree = StateMotion(controller, "Locomotion") as BlendTree;
            Assert.NotNull(tree, "Locomotion is a blend tree");
            Assert.AreEqual(BlendTreeType.Direct, tree.blendType);
            string[] expectedParams =
            {
                HideNSeek.Core.SurvivorLocomotion.WeightIdle,
                HideNSeek.Core.SurvivorLocomotion.WeightWalk,
                HideNSeek.Core.SurvivorLocomotion.WeightRun,
                HideNSeek.Core.SurvivorLocomotion.WeightFastRun,
                HideNSeek.Core.SurvivorLocomotion.WeightWalkBack,
                HideNSeek.Core.SurvivorLocomotion.WeightRunBack,
                HideNSeek.Core.SurvivorLocomotion.WeightSideRight,
                HideNSeek.Core.SurvivorLocomotion.WeightSideLeft
            };
            Assert.AreEqual(8, tree.children.Length);
            for (int i = 0; i < 8; i++)
            {
                AssertParameter(controller, expectedParams[i], AnimatorControllerParameterType.Float);
                Assert.AreEqual(expectedParams[i], tree.children[i].directBlendParameter);
                Assert.NotNull(tree.children[i].motion as AnimationClip, expectedParams[i]);
            }

            BlendTree crouch = StateMotion(controller, "Crouch") as BlendTree;
            Assert.NotNull(crouch, "Crouch is a blend tree");
            Assert.AreEqual(2, crouch.children.Length);
            Assert.AreEqual(0f, crouch.children[0].threshold, 0.001f);
            Assert.AreEqual(1.4f, crouch.children[1].threshold, 0.001f);
        }

        private static Motion StateMotion(AnimatorController controller, string state)
        {
            foreach (ChildAnimatorState child in controller.layers[0].stateMachine.states)
            {
                if (child.state.name == state)
                {
                    return child.state.motion;
                }
            }

            return null;
        }

        private static void AssertParameter(AnimatorController controller, string name, AnimatorControllerParameterType type)
        {
            foreach (AnimatorControllerParameter parameter in controller.parameters)
            {
                if (parameter.name == name)
                {
                    Assert.AreEqual(type, parameter.type, name);
                    return;
                }
            }

            Assert.Fail("missing parameter " + name);
        }

        private static Transform FindChild(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name)
                {
                    return t;
                }
            }

            return null;
        }

        [Test]
        public void TheTexturesAreThere()
        {
            Assert.IsTrue(File.Exists(Folder + "/Textures/Survivor_P1.png"));
            Assert.IsTrue(File.Exists(Folder + "/Textures/Survivor_P2.png"));
        }
    }
}

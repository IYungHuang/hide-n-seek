using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace HideNSeek.Tests
{
    /// <summary>
    /// The survivor's kick clip (<c>KickWall.fbx</c>, tools/blender/survivor_kick.py) as it plays in the game, against what it is in Blender: the
    /// joints of the Humanoid-retargeted model at each key, relative to the hips, in the model's own frame. The whole point is that the retarget
    /// (UseModelRestPose, the avatar's rest) has not changed any limb's turn, which a different rest has done to other clips before.
    /// </summary>
    public class KickWallClipPlayTests
    {
        private const string DataPath = "Assets/Tests/PlayMode/Data/KickWallJoints.csv";

        private static Dictionary<float, Dictionary<string, Vector3>> ReadKeys()
        {
            var keys = new Dictionary<float, Dictionary<string, Vector3>>();
            string[] lines = File.ReadAllLines(DataPath);
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i]))
                {
                    continue;
                }

                string[] f = lines[i].Split(',');
                float t = float.Parse(f[0], CultureInfo.InvariantCulture);
                if (!keys.TryGetValue(t, out var row))
                {
                    row = new Dictionary<string, Vector3>();
                    keys[t] = row;
                }

                row[f[1]] = new Vector3(float.Parse(f[2], CultureInfo.InvariantCulture), float.Parse(f[3], CultureInfo.InvariantCulture), float.Parse(f[4], CultureInfo.InvariantCulture));
            }

            return keys;
        }

        private IEnumerator LoadModel(System.Action<GameObject, Animator> then)
        {
            EditorSceneManager.LoadSceneInPlayMode(
                "Assets/Scenes/Graybox.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            yield return null;
            yield return null;
            GrayboxBootstrap bootstrap = Object.FindObjectOfType<GrayboxBootstrap>();
            Assert.IsNotNull(bootstrap.PlayerBodyModel, "the survivor model is assigned to the bootstrap");
            GameObject model = Object.Instantiate(bootstrap.PlayerBodyModel, new Vector3(200f, 0f, 200f), Quaternion.identity);
            foreach (Collider collider in model.GetComponentsInChildren<Collider>(true))
            {
                Object.Destroy(collider);
            }

            Animator animator = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
            animator.runtimeAnimatorController = bootstrap.PlayerBodyController;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            then(model, animator);
        }

        private static Transform Find(GameObject model, string joint)
        {
            string name = "mixamorig:" + joint;
            foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name)
                {
                    return t;
                }
            }

            return null;
        }

        [UnityTest]
        public IEnumerator TheKickClipIsInTheGameWhatItIsInBlender()
        {
            GameObject model = null;
            Animator animator = null;
            yield return LoadModel((m, a) => { model = m; animator = a; });
            var keys = ReadKeys();
            AnimationClip kickClip = System.Array.Find(animator.runtimeAnimatorController.animationClips, c => c.name == CrackClip);
            Assert.IsNotNull(kickClip, "the controller plays the kick clip");
            Assert.AreEqual(HideNSeek.Core.CrackRules.KickSeconds, kickClip.length, 0.02f, "one cycle of the clip is one kick");
            Transform hips = Find(model, "Hips");
            {
                var sb = new System.Text.StringBuilder("KICKREST model default pose, relative to hips (unity axes): ");
                foreach (string j in new[] { "Spine2", "Head", "LeftUpLeg", "LeftLeg", "LeftFoot", "RightUpLeg", "RightHand", "LeftHand" })
                {
                    sb.Append(j).Append(' ').Append((Find(model, j).position - hips.position).ToString("F4")).Append("; ");
                }

                Debug.Log(sb);
            }
            Transform toe = Find(model, "RightToeBase");
            Assert.IsNotNull(hips);
            float worst = 0f;
            string worstAt = "";
            float worstLeg = 0f;
            var perJoint = new Dictionary<string, float>();
            Vector3? firstShift = null;
            foreach (var key in keys)
            {
                animator.Play(CrackClip, 0, Mathf.Clamp01(key.Key / HideNSeek.Core.CrackRules.KickSeconds));
                animator.Update(0f);
                Vector3 hipsAt = hips.position - model.transform.position;
                foreach (var joint in key.Value)
                {
                    if (joint.Key == "HipsAbsolute")
                    {
                        continue;
                    }

                    Vector3 got;
                    if (joint.Key == "RightToeTip")
                    {
                        // The toe bone's tail is the tip: the bone's own length along its axis to its child, or the bone itself when it has none.
                        Transform tip = toe.childCount > 0 ? toe.GetChild(0) : null;
                        got = (tip != null ? tip.position : toe.position) - hips.position;
                    }
                    else
                    {
                        got = Find(model, joint.Key).position - hips.position;
                    }

                    float off = Vector3.Distance(got, joint.Value);
                    perJoint[joint.Key] = Mathf.Max(perJoint.TryGetValue(joint.Key, out float seen) ? seen : 0f, off);
                    if (off > worst)
                    {
                        worst = off;
                        worstAt = joint.Key + " at " + key.Key.ToString("F3");
                    }

                    if (joint.Key.Contains("Leg") || joint.Key.Contains("Foot") || joint.Key.Contains("Toe"))
                    {
                        worstLeg = Mathf.Max(worstLeg, off);
                    }
                }

                LogAngles(model, key.Key, key.Value, hips);
                Vector3 want = key.Value["HipsAbsolute"];
                // The importer bakes the clip's centre of mass over the root (a constant offset of the whole body in x and z, 6 cm here); the
                // travel of the hips about that, and their height, are the clip's.
                Vector3 shift = new Vector3(hipsAt.x - want.x, 0f, hipsAt.z - want.z);
                firstShift ??= shift;
                float hipsOff = Vector3.Distance(hipsAt - firstShift.Value, want);

                perJoint["HipsAbsolute"] = Mathf.Max(perJoint.TryGetValue("HipsAbsolute", out float h) ? h : 0f, hipsOff);
            }

            var report = new System.Text.StringBuilder();
            foreach (var pair in perJoint)
            {
                report.Append(pair.Key).Append(' ').Append(pair.Value.ToString("F4")).Append("; ");
            }

            Debug.Log("KICKCLIP worst joint offset " + worst.ToString("F4") + " m (" + worstAt + "), legs " + worstLeg.ToString("F4") + ". Per joint: " + report);
            Assert.That(worst, Is.LessThan(0.01f), "every joint of the kick is where Blender has it, to 1 cm: " + worstAt);
            Assert.That(perJoint["HipsAbsolute"], Is.LessThan(0.01f), "the hips travel is kept (the clip is baked in place, not root motion)");
            Object.Destroy(model);
        }

        private static void LogAngles(GameObject model, float t, Dictionary<string, Vector3> want, Transform hips)
        {
            if (Mathf.Abs(t * 30f - Mathf.Round(t * 30f)) > 0.01f || ((int)Mathf.Round(t * 30f) % 6) != 0)
            {
                return;
            }

            string Angle(string a, string b)
            {
                Vector3 got = Find(model, b).position - Find(model, a).position;
                Vector3 expected = want[b] - want[a];
                return a + ">" + b + " " + Vector3.Angle(got, expected).ToString("F1");
            }

            Vector3 Axis(string a, string b)
            {
                Vector3 got = (Find(model, b).position - Find(model, a).position).normalized;
                Vector3 expected = (want[b] - want[a]).normalized;
                Quaternion.FromToRotation(got, expected).ToAngleAxis(out float ang, out Vector3 axis);
                return axis * ang;
            }

            Debug.Log("KICKAXIS t " + t.ToString("F2") + " hipline " + Axis("RightUpLeg", "LeftUpLeg").ToString("F1") + " spine " + Axis("Hips", "Spine2").ToString("F1") + " thigh " + Axis("LeftUpLeg", "LeftLeg").ToString("F1") + " forearm " + Axis("RightForeArm", "RightHand").ToString("F1"));
            Vector3 gotHip = Find(model, "LeftUpLeg").position - Find(model, "RightUpLeg").position;
            Vector3 wantHip = want["LeftUpLeg"] - want["RightUpLeg"];
            Debug.Log("KICKANG t " + t.ToString("F2") + ": hipline " + Vector3.Angle(gotHip, wantHip).ToString("F1") + ", " + Angle("Hips", "Spine2") + ", " + Angle("RightUpLeg", "RightLeg") + ", " + Angle("RightLeg", "RightFoot")
                + ", " + Angle("LeftUpLeg", "LeftLeg") + ", " + Angle("LeftLeg", "LeftFoot") + ", " + Angle("Spine2", "Head") + ", " + Angle("LeftArm", "LeftForeArm") + ", " + Angle("RightForeArm", "RightHand"));
        }

        private static string CrackClip => HideNSeek.Core.CrackRules.KickClip;
    }
}

using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace HideNSeek.EditorTools
{
    /// <summary>The ground speed (m/s, model scale 1) each heavy oni locomotion clip carries, in the character's frame.</summary>
    public readonly struct OniClipSpeeds
    {
        public readonly float Walk;
        public readonly float Run;
        public readonly float SideStepRight;
        public readonly float SideStepForward;
        /// <summary>The backward walk's and run's forward travel speed (negative: they go backwards).</summary>
        public readonly float WalkBack;
        public readonly float RunBack;

        public OniClipSpeeds(float walk, float run, float sideStepRight, float sideStepForward, float walkBack, float runBack)
        {
            Walk = walk;
            Run = run;
            SideStepRight = sideStepRight;
            SideStepForward = sideStepForward;
            WalkBack = walkBack;
            RunBack = runBack;
        }
    }

    /// <summary>
    /// Measures how fast the ground slides under each heavy oni locomotion clip (the speed at which its planted feet do not
    /// skate), instead of guessing it. The model is instantiated at scale 1 and every clip is sampled at its own frames.
    /// <list type="bullet">
    /// <item>Walk and run carry their travel: the hips' forward travel over one cycle (the last instant of the loop minus the first)
    /// divided by the clip length. Cross-check: Unity's own root motion of the same clips (an Animator with root motion on, one cycle) gives
    /// 1.62 and 3.36 m/s, within 2 %, on the previous import of the walk.</item>
    /// <item>The side step is authored in place (Mixamo "In Place": its hips travel 0.01 m per cycle), so it has no travel to
    /// read. A planted foot does not move in the world, so the body moves, relative to that foot, at the speed the foot
    /// moves backwards relative to the hips: for each foot, the frames where its ankle is within 2 cm of its lowest are
    /// the stance, and the speed is minus the least-squares slope of (ankle - hips) over them. Both feet are averaged. The
    /// same method on the walk gives 1.8 to 2.4 m/s against the 1.65 of its travel (the ankle rolls over the foot and the
    /// sole skates a little), so the side step's 0.46 carries the same kind of uncertainty (the left and right feet agree
    /// within 2 %).</item>
    /// </list>
    /// Written to <c>Logs/oni-locomotion-speeds.txt</c> by the menu item; <c>OniLocomotionTests</c> fails when a clip changes
    /// and the numbers in <c>HideNSeek.Core.OniLocomotion</c> are not copied again. A model scaled by s moves its feet s times
    /// as fast; the view divides the body's velocity by its scale before it reads these.
    /// </summary>
    public static class OniLocomotionMeasure
    {
        /// <summary>Half-thickness of the band above its lowest point in which an ankle counts as planted (a 2 cm sole contact).</summary>
        public const float StanceBand = 0.02f;

        private const float ClipEndMargin = 1e-4f;

        [MenuItem("Hide-N-Seek/Measure Oni Locomotion Speeds")]
        public static void Report()
        {
            OniClipSpeeds s = Measure();
            string text = $"walk {s.Walk:F3} m/s, run {s.Run:F3} m/s, side step right {s.SideStepRight:F3} m/s (forward component {s.SideStepForward:F3}), walk back {s.WalkBack:F3} m/s, run back {s.RunBack:F3} m/s, scale 1\n";
            // How far the reading moves with the choices of the method: the band that counts as planted, and each foot alone.
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterPipeline.CharacterModelPath);
            foreach (float band in new[] { 0.01f, 0.02f, 0.03f })
            {
                Vector2 both = StanceSpeed(prefab, "HeavyOni_SideStep", band);
                Vector2 left = StanceSpeed(prefab, "HeavyOni_SideStep", band, 0);
                Vector2 right = StanceSpeed(prefab, "HeavyOni_SideStep", band, 1);
                text += $"  band {band * 100f:F0} cm: both (right {both.x:F3}, forward {both.y:F3}); left foot ({left.x:F3}, {left.y:F3}); right foot ({right.x:F3}, {right.y:F3})\n";
            }

            // The stance method on the forward walk (whose travel is known) shows how far it reads off.
            Vector2 walkStance = StanceSpeed(prefab, "HeavyOni_Walk");
            Vector2 runStance = StanceSpeed(prefab, "HeavyOni_Run");
            text += $"  stance method on the forward clips: walk {walkStance.y:F3} (travel {s.Walk:F3}), run {runStance.y:F3} (travel {s.Run:F3})\n";
            OniClipSpeeds st = MeasureStalker();
            text += $"Stalker model: walk {st.Walk:F3}, run {st.Run:F3}, side step right {st.SideStepRight:F3} (forward {st.SideStepForward:F3}), walk back {st.WalkBack:F3}, run back {st.RunBack:F3}\n";

            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/oni-locomotion-speeds.txt", text);
            Debug.Log("[OniLocomotionMeasure] " + text);
        }

        /// <summary>
        /// The Stalker's clips on the Stalker's model: its own walk and run (travel), the heavy oni's side step (stance feet, as on the
        /// heavy oni) and backward walk and run (travel) retargeted to it (the user's pick, 2026-11-03).
        /// </summary>
        public static OniClipSpeeds MeasureStalker()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterPipeline.StalkerModelPath);
            float walk = HipsTravel(prefab, HideNSeek.Core.OniLocomotion.StalkerWalkClip, "Stalker/" + HideNSeek.Core.OniLocomotion.StalkerWalkClip);
            float run = HipsTravel(prefab, HideNSeek.Core.OniLocomotion.StalkerRunClip, "Stalker/" + HideNSeek.Core.OniLocomotion.StalkerRunClip);
            Vector2 side = StanceSpeed(prefab, "HeavyOni_SideStep");
            float walkBack = HipsTravel(prefab, HideNSeek.Core.OniLocomotion.WalkBackClip);
            float runBack = HipsTravel(prefab, HideNSeek.Core.OniLocomotion.RunBackClip);
            return new OniClipSpeeds(walk, run, side.x, side.y, walkBack, runBack);
        }

        public static OniClipSpeeds Measure()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterPipeline.CharacterModelPath);
            float walk = HipsTravel(prefab, "HeavyOni_Walk");
            float run = HipsTravel(prefab, "HeavyOni_Run");
            Vector2 side = StanceSpeed(prefab, "HeavyOni_SideStep");
            // The backward clips carry their travel (Mixamo without "In Place"), so they are read like the walk (negative: backwards).
            float walkBack = HipsTravel(prefab, HideNSeek.Core.OniLocomotion.WalkBackClip);
            float runBack = HipsTravel(prefab, HideNSeek.Core.OniLocomotion.RunBackClip);
            return new OniClipSpeeds(walk, run, side.x, side.y, walkBack, runBack);
        }

        private static float HipsTravel(GameObject prefab, string clipName, string file = null)
        {
            AnimationClip clip = Load(file ?? clipName, clipName);
            GameObject go = NewModel(prefab);
            try
            {
                Transform hips = Hips(go);
                // Sampling exactly at the length wraps to the start of the loop: stop a tenth of a millisecond short.
                float end = clip.length - ClipEndMargin;
                clip.SampleAnimation(go, 0f);
                float first = go.transform.InverseTransformPoint(hips.position).z;
                clip.SampleAnimation(go, end);
                float last = go.transform.InverseTransformPoint(hips.position).z;
                return (last - first) / end;
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>Speed (right, forward) of the ground under the body, from the stance feet of an in-place clip.</summary>
        private static Vector2 StanceSpeed(GameObject prefab, string clipName, float band = StanceBand, int onlyFoot = -1)
        {
            AnimationClip clip = Load(clipName, clipName);
            return StanceSpeed(prefab, clip, band, onlyFoot);
        }

        private static Vector2 StanceSpeed(GameObject prefab, AnimationClip clip, float band, int onlyFoot)
        {
            GameObject go = NewModel(prefab);
            try
            {
                var animator = go.GetComponent<Animator>() ?? go.GetComponentInChildren<Animator>();
                Transform hips = Hips(go);
                Transform[] ankles =
                {
                    animator.GetBoneTransform(HumanBodyBones.LeftFoot), animator.GetBoneTransform(HumanBodyBones.RightFoot)
                };
                int n = Mathf.RoundToInt(clip.length * clip.frameRate);
                var rel = new Vector3[2][];
                var height = new float[2][];
                for (int k = 0; k < 2; k++)
                {
                    rel[k] = new Vector3[n];
                    height[k] = new float[n];
                }

                for (int f = 0; f < n; f++)
                {
                    clip.SampleAnimation(go, f / clip.frameRate);
                    Vector3 h = go.transform.InverseTransformPoint(hips.position);
                    for (int k = 0; k < 2; k++)
                    {
                        Vector3 a = go.transform.InverseTransformPoint(ankles[k].position);
                        rel[k][f] = a - h;
                        height[k][f] = a.y;
                    }
                }

                Vector2 sum = Vector2.zero;
                for (int k = 0; k < 2; k++)
                {
                    if (onlyFoot >= 0 && k != onlyFoot) continue;
                    float low = float.MaxValue;
                    for (int f = 0; f < n; f++) low = Mathf.Min(low, height[k][f]);

                    // The stance may wrap past the last frame: start the count at the first frame that is not planted.
                    int start = 0;
                    while (start < n && height[k][start] <= low + band) start++;
                    var times = new List<float>();
                    var xs = new List<float>();
                    var zs = new List<float>();
                    for (int i = 0; i < n; i++)
                    {
                        int f = (start + i) % n;
                        if (height[k][f] <= low + band)
                        {
                            times.Add(i / clip.frameRate);
                            xs.Add(rel[k][f].x);
                            zs.Add(rel[k][f].z);
                        }
                    }

                    sum += new Vector2(-Slope(times, xs), -Slope(times, zs));
                }

                return onlyFoot >= 0 ? sum : sum / 2f;
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>The model as the views play it: no root motion (the clip's travel is not applied to the transform).</summary>
        private static GameObject NewModel(GameObject prefab)
        {
            GameObject go = (GameObject)Object.Instantiate(prefab);
            var animator = go.GetComponent<Animator>() ?? go.GetComponentInChildren<Animator>();
            animator.applyRootMotion = false;
            animator.runtimeAnimatorController = null;
            return go;
        }

        private static float Slope(List<float> t, List<float> y)
        {
            int n = t.Count;
            float mt = 0f, my = 0f;
            for (int i = 0; i < n; i++) { mt += t[i]; my += y[i]; }
            mt /= n; my /= n;
            float num = 0f, den = 0f;
            for (int i = 0; i < n; i++) { num += (t[i] - mt) * (y[i] - my); den += (t[i] - mt) * (t[i] - mt); }
            return num / den;
        }

        private static Transform Hips(GameObject go)
        {
            var animator = go.GetComponent<Animator>() ?? go.GetComponentInChildren<Animator>();
            return animator.GetBoneTransform(HumanBodyBones.Hips);
        }

        private static AnimationClip Load(string file, string clipName)
        {
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath($"{CharacterPipeline.AnimDir}/{file}.fbx"))
            {
                if (o is AnimationClip c && c.name == clipName)
                {
                    return c;
                }
            }
            return null;
        }
    }
}

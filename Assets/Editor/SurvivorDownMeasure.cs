using UnityEditor;
using UnityEngine;

namespace HideNSeek.EditorTools
{
    /// <summary>
    /// When the survivor's down clips reach their marks, read from the clips themselves (pinned by <c>SurvivorDownClipTests</c>):
    /// the fall (<c>Dying</c>) is on the ground the first frame its head is within 5 cm of its lowest; the rise (<c>GettingUp2</c>) is
    /// standing the first frame its hips are within 5 cm of the height they end at.
    /// </summary>
    public static class SurvivorDownMeasure
    {
        public static float FallGroundSeconds() => FirstTime("Dying", (head, hips, lowHead, endHips) => head <= lowHead + 0.05f);

        public static float RiseStandSeconds() => FirstTime("GettingUp2", (head, hips, lowHead, endHips) => hips >= endHips - 0.05f);

        private static float FirstTime(string name, System.Func<float, float, float, float, bool> reached)
        {
            AnimationClip clip = null;
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath($"{SurvivorImport.Folder}/Animations/{name}.fbx"))
            {
                if (o is AnimationClip c && !c.name.StartsWith("__preview")) clip = c;
            }

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SurvivorImport.ModelPath);
            GameObject go = (GameObject)Object.Instantiate(prefab);
            try
            {
                Animator animator = go.GetComponentInChildren<Animator>();
                Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
                Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                int n = Mathf.RoundToInt(clip.length * clip.frameRate);
                var heads = new float[n + 1];
                var hipsY = new float[n + 1];
                float lowHead = float.MaxValue;
                for (int f = 0; f <= n; f++)
                {
                    clip.SampleAnimation(go, Mathf.Min(f / clip.frameRate, clip.length - 1e-4f));
                    heads[f] = go.transform.InverseTransformPoint(head.position).y;
                    hipsY[f] = go.transform.InverseTransformPoint(hips.position).y;
                    lowHead = Mathf.Min(lowHead, heads[f]);
                }

                for (int f = 0; f <= n; f++)
                {
                    if (reached(heads[f], hipsY[f], lowHead, hipsY[n]))
                    {
                        return f / clip.frameRate;
                    }
                }

                return clip.length;
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [MenuItem("Hide-N-Seek/Measure Survivor Down Clips")]
        public static void Report()
        {
            Debug.Log($"[SurvivorDownMeasure] fall on the ground at {FallGroundSeconds():F3} s, rise standing at {RiseStandSeconds():F3} s");
        }
    }
}

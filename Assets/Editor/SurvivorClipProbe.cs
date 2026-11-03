using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace HideNSeek.EditorTools
{
    /// <summary>By hand: lengths and the head's height and travel over the survivor's down / get-up clips (Logs/survivor-clip-probe.txt).</summary>
    public static class SurvivorClipProbe
    {
        [MenuItem("Hide-N-Seek/Probe Survivor Down Clips")]
        public static void Report()
        {
            var text = new StringBuilder();
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SurvivorImport.ModelPath);
            foreach (string name in new[] { "Dying", "GettingUp", "GettingUp2", "InjuredStumbleIdle", "InjuredWalk", "InjuredIdle", "StumbleBackwards" })
            {
                AnimationClip clip = null;
                foreach (Object o in AssetDatabase.LoadAllAssetsAtPath($"{SurvivorImport.Folder}/Animations/{name}.fbx"))
                {
                    if (o is AnimationClip c && !c.name.StartsWith("__preview")) clip = c;
                }

                if (clip == null)
                {
                    text.AppendLine(name + ": no clip");
                    continue;
                }

                GameObject go = (GameObject)Object.Instantiate(prefab);
                Animator animator = go.GetComponentInChildren<Animator>();
                animator.applyRootMotion = false;
                Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
                Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                text.Append($"{name}: length {clip.length:F2} s, frames {clip.length * clip.frameRate:F0}, loop {clip.isLooping}, human {clip.humanMotion}\n  head y / hips y / hips (x,z) by time:");
                int steps = 12;
                for (int i = 0; i <= steps; i++)
                {
                    float t = clip.length * i / steps;
                    clip.SampleAnimation(go, Mathf.Min(t, clip.length - 1e-4f));
                    Vector3 h = go.transform.InverseTransformPoint(head.position);
                    Vector3 p = go.transform.InverseTransformPoint(hips.position);
                    text.Append($"\n   t {t:F2}: head {h.y:F2} hips {p.y:F2} ({p.x:F2},{p.z:F2}) head-forward {Vector3.Dot(head.up, go.transform.forward):F2}");
                }

                text.AppendLine();
                Object.DestroyImmediate(go);
            }

            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/survivor-clip-probe.txt", text.ToString());
            Debug.Log("[SurvivorClipProbe]\n" + text);
        }
    }
}

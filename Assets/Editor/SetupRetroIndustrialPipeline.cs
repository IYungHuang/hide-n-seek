using System.IO;
using UnityEditor;
using UnityEngine;

namespace HideNSeek.EditorTools
{
    [InitializeOnLoad]
    public static class SetupRetroIndustrialPipeline
    {
        static SetupRetroIndustrialPipeline()
        {
            Setup();
        }

        [MenuItem("HideNSeek/Setup Post Process Material")]
        public static void Setup()
        {
            Shader shader = Shader.Find("HideNSeek/RetroIndustrialPostProcess");
            if (shader == null)
            {
                Debug.LogWarning("[SetupRetroIndustrialPipeline] Shader HideNSeek/RetroIndustrialPostProcess not found yet.");
                return;
            }

            if (!Directory.Exists("Assets/Resources"))
            {
                Directory.CreateDirectory("Assets/Resources");
            }

            string matPath = "Assets/Resources/RetroIndustrialMaterial.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(shader) { name = "RetroIndustrialMaterial" };
                AssetDatabase.CreateAsset(mat, matPath);
                Debug.Log($"[SetupRetroIndustrialPipeline] Created material asset at {matPath}");
            }
            else
            {
                if (mat.shader != shader)
                {
                    mat.shader = shader;
                    EditorUtility.SetDirty(mat);
                }
            }

            // Ensure shader is in AlwaysIncludedShaders
            SerializedObject graphicsSettings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]);
            SerializedProperty alwaysIncluded = graphicsSettings.FindProperty("m_AlwaysIncludedShaders");
            bool found = false;
            for (int i = 0; i < alwaysIncluded.arraySize; i++)
            {
                var element = alwaysIncluded.GetArrayElementAtIndex(i);
                if (element.objectReferenceValue == shader)
                {
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                alwaysIncluded.InsertArrayElementAtIndex(alwaysIncluded.arraySize);
                alwaysIncluded.GetArrayElementAtIndex(alwaysIncluded.arraySize - 1).objectReferenceValue = shader;
                graphicsSettings.ApplyModifiedProperties();
                Debug.Log("[SetupRetroIndustrialPipeline] Added HideNSeek/RetroIndustrialPostProcess to AlwaysIncludedShaders.");
            }

            AssetDatabase.SaveAssets();
        }
    }
}

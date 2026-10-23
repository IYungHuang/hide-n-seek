using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace HideNSeek.EditorTools
{
    public static class GrayboxMacBuilder
    {
        private const string ScenePath = "Assets/Scenes/Graybox.unity";
        private const string OutputPath = "Builds/macOS/Hide-n-Seek.app";

        [MenuItem("Hide-N-Seek/Build macOS App")]
        public static void Build()
        {
            if (!File.Exists(ScenePath))
            {
                Debug.LogError("Graybox scene is missing: " + ScenePath);
                EditorApplication.Exit(1);
                return;
            }

            PlayerSettings.companyName = "HideNSeek";
            PlayerSettings.productName = "Hide-n-Seek";
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Standalone, "com.hidenseek.graybox");
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultIsNativeResolution = false;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;

            EnsureStandardShaderIncluded();

            string outputDirectory = Path.GetDirectoryName(OutputPath);
            if (!string.IsNullOrEmpty(outputDirectory))
            {
                Directory.CreateDirectory(outputDirectory);
            }

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = OutputPath,
                target = BuildTarget.StandaloneOSX,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            Debug.Log(
                "macOS build result: " + summary.result +
                " | size: " + summary.totalSize +
                " bytes | output: " + summary.outputPath
            );

            AssetDatabase.SaveAssets();
            EditorApplication.Exit(summary.result == BuildResult.Succeeded ? 0 : 1);
        }

        private static void EnsureStandardShaderIncluded()
        {
            Shader standard = Shader.Find("Standard");
            if (standard == null)
            {
                Debug.LogError("Could not find the built-in Standard shader.");
                EditorApplication.Exit(1);
                return;
            }

            UnityEngine.Object graphicsSettings =
                AssetDatabase.LoadAssetAtPath<UnityEngine.Object>("ProjectSettings/GraphicsSettings.asset");

            if (graphicsSettings == null)
            {
                Debug.LogError("Could not load ProjectSettings/GraphicsSettings.asset.");
                EditorApplication.Exit(1);
                return;
            }

            SerializedObject serializedSettings = new SerializedObject(graphicsSettings);
            SerializedProperty alwaysIncluded = serializedSettings.FindProperty("m_AlwaysIncludedShaders");

            if (alwaysIncluded == null)
            {
                Debug.LogError("Could not find m_AlwaysIncludedShaders in GraphicsSettings.");
                EditorApplication.Exit(1);
                return;
            }

            for (int i = 0; i < alwaysIncluded.arraySize; i++)
            {
                if (alwaysIncluded.GetArrayElementAtIndex(i).objectReferenceValue == standard)
                {
                    return;
                }
            }

            alwaysIncluded.InsertArrayElementAtIndex(alwaysIncluded.arraySize);
            alwaysIncluded.GetArrayElementAtIndex(alwaysIncluded.arraySize - 1).objectReferenceValue = standard;
            serializedSettings.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
            Debug.Log("Added Standard shader to Always Included Shaders.");
        }
    }
}

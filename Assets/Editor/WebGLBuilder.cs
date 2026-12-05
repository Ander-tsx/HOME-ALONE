using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace HomeAlone.EditorTools
{
    /// <summary>
    /// One-click WebGL build for GitHub Pages: HomeAlone > Build WebGL (Pages).
    /// Output goes to Builds/WebGL, ready to be published (see .github/workflows/pages.yml and README).
    /// </summary>
    public static class WebGLBuilder
    {
        const string OutDir = "Builds/WebGL";

        [MenuItem("HomeAlone/Build WebGL (Pages)")]
        public static void Build()
        {
            ConfigureForWeb();
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Main.unity" },
                locationPathName = OutDir,
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(opts);
            if (report.summary.result == BuildResult.Succeeded)
            {
                File.WriteAllText(Path.Combine(OutDir, ".nojekyll"), "");
                Debug.Log("WebGL build OK: " + OutDir + " (" + (report.summary.totalSize / (1024 * 1024)) + " MB)");
            }
            else
            {
                Debug.LogError("WebGL build failed: " + report.summary.result);
            }
        }

        public static void ConfigureForWeb()
        {
            // GitHub Pages cannot set Content-Encoding for .br/.gz, so keep the JS decompression fallback.
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.initialMemorySize = 512;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.None;
            PlayerSettings.WebGL.nameFilesAsHashes = false;
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.WebGL, ManagedStrippingLevel.High);
            PlayerSettings.SetIncrementalIl2CppBuild(NamedBuildTarget.WebGL, true);
            PlayerSettings.productName = "HOME ALONE";
            PlayerSettings.runInBackground = true;
            EnsureAlwaysIncluded("Universal Render Pipeline/Lit");
            EnsureAlwaysIncluded("Universal Render Pipeline/Unlit");
            EnsureAlwaysIncluded("Universal Render Pipeline/Particles/Unlit");
        }

        static void EnsureAlwaysIncluded(string shaderName)
        {
            var shader = Shader.Find(shaderName);
            if (shader == null) return;
            var gs = AssetDatabase.LoadAssetAtPath<Object>("ProjectSettings/GraphicsSettings.asset");
            var so = new SerializedObject(gs);
            var arr = so.FindProperty("m_AlwaysIncludedShaders");
            for (int i = 0; i < arr.arraySize; i++)
                if (arr.GetArrayElementAtIndex(i).objectReferenceValue == shader) return;
            arr.arraySize++;
            arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = shader;
            so.ApplyModifiedProperties();
        }
    }
}

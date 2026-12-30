using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ToyArmy.EditorTools
{
    /// <summary>
    /// Builds the version that plays in a browser, into Builds/Web:
    /// Unity.exe -batchmode -quit -projectPath . -buildTarget WebGL -executeMethod ToyArmy.EditorTools.WebBuild.Build
    /// </summary>
    public static class WebBuild
    {
        const string Output = "Builds/Web";
        const string ScenePath = "Assets/Scenes/Game.unity";

        [MenuItem("Toy Army/Build web version")]
        public static void Build()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL))
                throw new Exception("Web Build Support is not installed. Add it to this Unity version in Unity Hub: Installs, Manage, Add modules.");

            PlayerSettings.productName = "Toy Army Battle";
            PlayerSettings.defaultWebScreenWidth = 1280;
            PlayerSettings.defaultWebScreenHeight = 720;
            // GitHub Pages can't be told that files are compressed, so the page unpacks them itself.
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            // Unity has a reported bug when this is on together with the fallback above.
            PlayerSettings.WebGL.dataCaching = false;

            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { Scene() },
                locationPathName = Output,
                target = BuildTarget.WebGL,
                targetGroup = BuildTargetGroup.WebGL
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new Exception($"The web build ended as {report.summary.result} with {report.summary.totalErrors} errors.");
            // Tells GitHub Pages to serve the files exactly as they are.
            File.WriteAllText(Path.Combine(Output, ".nojekyll"), "");
            Debug.Log($"Web version built in {Path.GetFullPath(Output)}, {report.summary.totalSize / 1000000} MB.");
        }

        /// <summary>The game starts itself in any scene, so an empty one is enough.</summary>
        static string Scene()
        {
            if (!File.Exists(ScenePath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new Exception("Could not save " + ScenePath);
            }
            return ScenePath;
        }
    }
}

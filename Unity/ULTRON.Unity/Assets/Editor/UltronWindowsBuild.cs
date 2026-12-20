using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Ultron.Unity;

namespace Ultron.Editor
{
    public static class UltronWindowsBuild
    {
        public static void Build()
        {
            const string scenePath = "Assets/Scenes/Bootstrap.unity";
            var projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            Directory.CreateDirectory(Path.Combine(projectRoot, "Assets", "Scenes"));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("ULTRON Runtime");
            root.AddComponent<UltronBootstrap>();
            if (!EditorSceneManager.SaveScene(scene, scenePath))
                throw new BuildFailedException("Could not save bootstrap scene.");

            var output = Path.Combine(projectRoot, "Build", "Windows", "ULTRON.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var options = new BuildPlayerOptions
            {
                scenes = new[] { scenePath },
                locationPathName = output,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException("Windows player build failed: " + report.summary.result);
            Debug.Log("ULTRON_WINDOWS_PLAYER_SUCCESS bytes=" + report.summary.totalSize + " output=" + output);
        }
    }
}
using System;
using System.IO;
using Maskyr.Networking;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Maskyr.Editor
{
    public static class DedicatedBuild
    {
        private const string ScenePath="Assets/Maskyr/Scenes/DedicatedCourtyard.unity";

        [MenuItem("Maskyr/Build dedicated scene worker")]
        public static void BuildServer()
        {
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            var target=EditorUserBuildSettings.activeBuildTarget;
            var file=target switch
            {
                BuildTarget.StandaloneWindows64=>"MaskyrServer.exe",
                BuildTarget.StandaloneLinux64=>"MaskyrServer.x86_64",
                _=>throw new InvalidOperationException("Select Windows or Linux dedicated server build support.")
            };
            if(PlayerSettings.GetScriptingBackend(NamedBuildTarget.Server)!=ScriptingImplementation.Mono2x)
                throw new InvalidOperationException("Select Mono for the dedicated server preview.");
            if(!AssetDatabase.IsValidFolder("Assets/Maskyr/Scenes"))
                AssetDatabase.CreateFolder("Assets/Maskyr","Scenes");
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            new GameObject("Dedicated simulation").AddComponent<SceneWorker>();
            if(!EditorSceneManager.SaveScene(scene,ScenePath))throw new InvalidOperationException("Dedicated scene save failed.");
            var folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../Builds/DedicatedServer",target.ToString()));
            Directory.CreateDirectory(folder);
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes=new[]{ScenePath},target=target,subtarget=(int)StandaloneBuildSubtarget.Server,
                locationPathName=Path.Combine(folder,file),options=BuildOptions.Development
            });
            if(report.summary.result!=BuildResult.Succeeded)
                throw new InvalidOperationException("Dedicated worker build failed: "+report.summary.result);
            Debug.Log("Dedicated worker build succeeded: "+report.summary.outputPath);
        }
    }
}

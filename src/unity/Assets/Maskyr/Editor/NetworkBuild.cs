using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Maskyr.Editor
{
    public static class NetworkBuild
    {
        // Explicit desktop preview build only; never alters the existing build scene list.
        [MenuItem("Maskyr/Build local network client")]
        public static void BuildClient()
        {
            var target=EditorUserBuildSettings.activeBuildTarget;
            string file=target switch
            {
                BuildTarget.StandaloneWindows64=>"Maskyr.exe",
                BuildTarget.StandaloneLinux64=>"Maskyr.x86_64",
                BuildTarget.StandaloneOSX=>"Maskyr.app",
                _=>throw new InvalidOperationException("Select a supported desktop build target.")
            };
            if(PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone)!=ScriptingImplementation.Mono2x)
                throw new InvalidOperationException("Local native networking preview requires the desktop Mono scripting backend.");
            NetworkArenaScene.Create();
            const string scene="Assets/Maskyr/Scenes/NetworkArena.unity";
            if(!AssetDatabase.LoadAssetAtPath<SceneAsset>(scene))
                throw new InvalidOperationException("Network arena scene generation did not complete.");
            var folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../Builds/NetworkClient",target.ToString()));
            Directory.CreateDirectory(folder);
            var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes=new[]{scene},target=target,subtarget=(int)StandaloneBuildSubtarget.Player,locationPathName=Path.Combine(folder,file),
                options=BuildOptions.Development
            });
            if(report.summary.result!=BuildResult.Succeeded)
                throw new InvalidOperationException("Local network preview build failed: "+report.summary.result);
            Debug.Log("Maskyr local network client build succeeded: "+report.summary.outputPath);
        }
    }
}

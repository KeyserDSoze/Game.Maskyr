using System;
using Maskyr.Gameplay;
using Maskyr.Networking;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Maskyr.Editor
{
    public static class NetworkArenaScene
    {
        [MenuItem("Maskyr/Create local network arena")]
        public static void Create()
        {
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            const string folder="Assets/Maskyr/Scenes",path=folder+"/NetworkArena.unity";
            if(AssetDatabase.LoadAssetAtPath<SceneAsset>(path))
            {EditorSceneManager.OpenScene(path);return;}
            if(!AssetDatabase.IsValidFolder(folder))AssetDatabase.CreateFolder("Assets/Maskyr","Scenes");
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name="Flat protocol arena";floor.transform.position=new Vector3(0,-.25f,0);
            floor.transform.localScale=new Vector3(24,.5f,20);
            var cameraObject=new GameObject("Network camera");cameraObject.tag="MainCamera";
            cameraObject.transform.position=new Vector3(0,12,-16);
            cameraObject.transform.LookAt(Vector3.zero);
            cameraObject.AddComponent<Camera>();cameraObject.AddComponent<AudioListener>();
            var follow=cameraObject.AddComponent<FollowCamera>();
            new GameObject("Local network client").AddComponent<NetworkPracticeClient>().Configure(follow);
            var sun=new GameObject("Sun");sun.transform.rotation=Quaternion.Euler(45,-35,0);
            var light=sun.AddComponent<Light>();light.type=LightType.Directional;light.shadows=LightShadows.Soft;
            if(!EditorSceneManager.SaveScene(scene,path))throw new InvalidOperationException("Network scene save failed.");
        }
    }
}

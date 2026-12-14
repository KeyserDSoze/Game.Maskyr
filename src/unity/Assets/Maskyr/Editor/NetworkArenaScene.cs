using System;
using Maskyr.Gameplay;
using Maskyr.Networking;
using Maskyr.Rules;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Maskyr.Editor
{
    public static class NetworkArenaScene
    {
        // Never overwrite the old preview or standalone art study.
        public static string ScenePath
        {
            get
            {
                var pipeline=GraphicsSettings.currentRenderPipeline;
                bool hdrp=pipeline&&pipeline.GetType().Name.Contains("HDRenderPipeline");
                return "Assets/Maskyr/Scenes/NetworkArenaArtV5"+(hdrp?"HDRP":"BuiltIn")+".unity";
            }
        }
        [MenuItem("Maskyr/Create local network arena")]
        public static void Create()
        {
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            const string folder="Assets/Maskyr/Scenes";
            string path=ScenePath;
            if(AssetDatabase.LoadAssetAtPath<SceneAsset>(path))
            {EditorSceneManager.OpenScene(path);return;}
            if(!AssetDatabase.IsValidFolder(folder))AssetDatabase.CreateFolder("Assets/Maskyr","Scenes");
            var surfaces=new NetworkSurfaceLibrary();
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var prefab=NetworkCourtyardArt.GetOrCreate(surfaces);
            NetworkArtAudit.Validate(prefab,surfaces);
            var art=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);
            art.SetActive(false);
            var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name="Flat protocol arena";floor.transform.position=new Vector3(0,-.25f,0);
            floor.transform.localScale=new Vector3(24,.5f,20);
            floor.GetComponent<Renderer>().sharedMaterial=surfaces.Surface("Flat stone",SurfaceKind.Limestone,new Color(.66f,.58f,.48f),4);
            var cameraObject=new GameObject("Network camera");cameraObject.tag="MainCamera";
            cameraObject.transform.position=new Vector3(0,12,-16);
            cameraObject.transform.LookAt(Vector3.zero);
            var camera=cameraObject.AddComponent<Camera>();camera.fieldOfView=55;camera.farClipPlane=100;
            cameraObject.AddComponent<AudioListener>();
            var follow=cameraObject.AddComponent<FollowCamera>();follow.EnableCollision(true);
            var smoke=surfaces.SmokeMaterial();
            var avatar=surfaces.Surface("Avatar textile template",SurfaceKind.Linen,Color.white,2);
            var client=new GameObject("Local network client").AddComponent<NetworkPracticeClient>();
            client.Configure(follow,art,floor,smoke,avatar);
            client.ConfigurePalette(surfaces.AvatarPalette());
            var sun=new GameObject("Warm afternoon sun");sun.transform.rotation=Quaternion.Euler(38,-35,0);
            var light=sun.AddComponent<Light>();light.type=LightType.Directional;light.shadows=LightShadows.Soft;
            NetworkLighting.Setup(surfaces,camera,light);
            if(!EditorSceneManager.SaveScene(scene,path))throw new InvalidOperationException("Network scene save failed.");
            AssetDatabase.SaveAssets();
        }
    }
}

using System;
using Maskyr.Art;
using Maskyr.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Maskyr.Editor
{
    internal static class NetworkArtReviewScene
    {
        [MenuItem("Maskyr/Graphics/Create network art review scene")]
        public static void Create()
        {
            if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            var surfaces=new NetworkSurfaceLibrary();
            string path="Assets/Maskyr/Scenes/HollowCityNetworkReviewV1"+(surfaces.Hdrp?"HDRP":"BuiltIn")+".unity";
            if(AssetDatabase.LoadAssetAtPath<SceneAsset>(path)){EditorSceneManager.OpenScene(path);return;}
            if(!AssetDatabase.IsValidFolder("Assets/Maskyr/Scenes"))AssetDatabase.CreateFolder("Assets/Maskyr","Scenes");
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var prefab=NetworkCourtyardArt.GetOrCreate(surfaces);
            NetworkArtAudit.Validate(prefab,surfaces);
            PrefabUtility.InstantiatePrefab(prefab,scene);
            var palette=surfaces.AvatarPalette();
            for(int i=0;i<4;i++)
            {
                var actor=new GameObject("Review archetype "+i);
                actor.transform.position=new Vector3(-3.7f+i*1.6f,1,4.5f);
                actor.transform.rotation=Quaternion.Euler(0,180,0);
                var controller=actor.AddComponent<CharacterController>();controller.height=2;controller.radius=.4f;
                actor.AddComponent<PlayerMotor>().enabled=false;
                var visual=actor.AddComponent<AvatarPresentation>();
                visual.ConfigurePalette(palette);visual.SetArchetype(i);
            }
            var cameraObject=new GameObject("Fixed art review camera");cameraObject.tag="MainCamera";
            cameraObject.transform.position=new Vector3(0,4.2f,-8.7f);
            cameraObject.transform.LookAt(new Vector3(0,1.2f,3));
            var camera=cameraObject.AddComponent<Camera>();camera.fieldOfView=55;camera.farClipPlane=100;
            cameraObject.AddComponent<AudioListener>();cameraObject.AddComponent<ArtReviewTour>();
            var sun=new GameObject("Warm afternoon sun");sun.transform.rotation=Quaternion.Euler(38,-35,0);
            var light=sun.AddComponent<Light>();light.type=LightType.Directional;
            NetworkLighting.Setup(surfaces,camera,light);
            if(!EditorSceneManager.SaveScene(scene,path))throw new InvalidOperationException("Art review scene save failed.");
            AssetDatabase.SaveAssets();
        }
    }
}

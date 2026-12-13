using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Maskyr.Gameplay;
using Maskyr.Localization;

namespace Maskyr.Editor
{
    public static class DevelopmentScene
    {
        [MenuItem("Maskyr/Create development courtyard")]
        public static void Create()
        {
            const string folder = "Assets/Maskyr/Scenes";
            const string path = folder + "/DevelopmentCourtyard.unity";
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/Maskyr", "Scenes");
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null)
            {
                if (Application.isBatchMode || EditorUtility.DisplayDialog("Maskyr", "Open existing development courtyard?", "Open", "Cancel"))
                    EditorSceneManager.OpenScene(path);
                return;
            }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Cube("Courtyard", new Vector3(0,-0.5f,0), new Vector3(28,1,24));
            for (int i = 0; i < 6; i++)
            {
                Cube("West facade "+i, new Vector3(-12,3,-10+i*4),new Vector3(3,6,3));
                Cube("East facade "+i, new Vector3(12,3,-10+i*4),new Vector3(3,6,3));
            }
            Cube("Central fountain blockout",new Vector3(0,0.5f,3),new Vector3(3,1,3));
            var actor = new GameObject("Local player");
            actor.transform.position = new Vector3(0,1,-5);
            var controller = actor.AddComponent<CharacterController>();
            controller.height=2; controller.radius=0.4f;
            actor.AddComponent<PlayerMotor>();
            var input=actor.AddComponent<LocalInput>();
            var visual=GameObject.CreatePrimitive(PrimitiveType.Capsule);
            visual.name="Placeholder character";
            visual.transform.SetParent(actor.transform,false);
            Object.DestroyImmediate(visual.GetComponent<Collider>());
            var cameraObject=new GameObject("Third person camera");
            cameraObject.tag="MainCamera";
            cameraObject.transform.position=new Vector3(0,4.5f,-11);
            cameraObject.transform.LookAt(actor.transform.position+Vector3.up);
            cameraObject.AddComponent<Camera>();
            cameraObject.AddComponent<AudioListener>();
            cameraObject.AddComponent<FollowCamera>().SetTarget(actor.transform);
            input.SetView(cameraObject.transform);
            var sun=new GameObject("Sun");
            sun.transform.rotation=Quaternion.Euler(45,-35,0);
            var light=sun.AddComponent<Light>(); light.type=LightType.Directional; light.intensity=1;
            new GameObject("Localized prototype overlay").AddComponent<PrototypeOverlay>();
            EditorSceneManager.SaveScene(scene,path);
            EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(path,true)};
            AssetDatabase.SaveAssets();
        }
        private static void Cube(string name,Vector3 position,Vector3 scale)
        {
            var cube=GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name=name; cube.transform.position=position; cube.transform.localScale=scale;
        }
    }
}

using System;
using System.Collections.Generic;
using Maskyr.Art;
using Maskyr.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace Maskyr.Editor
{
    // Original procedural art study; deliberately separate from the gameplay courtyard.
    public static class HollowCityScene
    {
        private const string Folder="Assets/Maskyr/GeneratedArt";
        private const string ScenePath="Assets/Maskyr/Scenes/HollowCityArtStudy.unity";

        [MenuItem("Maskyr/Create Hollow City art study")]
        public static void Create()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if(AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath))
            {
                EditorSceneManager.OpenScene(ScenePath);
                return;
            }
            EnsureFolder("Assets/Maskyr","GeneratedArt");
            EnsureFolder("Assets/Maskyr","Scenes");
            var shader=ChooseShader();
            if(!shader) throw new InvalidOperationException("No compatible lit shader. Configure HDRP Wizard or use Built-in.");
            var stoneTexture=Texture("Stone",true,18);
            var plasterTexture=Texture("Plaster",false,41);
            var stone=Material("Warm limestone",shader,new Color(.66f,.57f,.43f),stoneTexture,.25f);
            var pale=Material("Ivory plaster",shader,new Color(.87f,.77f,.61f),plasterTexture,.15f);
            var ochre=Material("Ochre plaster",shader,new Color(.79f,.49f,.26f),plasterTexture,.18f);
            var wood=Material("Walnut timber",shader,new Color(.24f,.13f,.065f),plasterTexture,.23f);
            var tile=Material("Terracotta",shader,new Color(.47f,.20f,.12f),stoneTexture,.22f);
            var fabric=Material("Market linen",shader,new Color(.68f,.20f,.14f),plasterTexture,.2f);
            var dark=Material("Recess",shader,new Color(.075f,.058f,.044f),null,.12f);
            var water=Material("Fountain water study",shader,new Color(.18f,.39f,.39f),null,.85f);
            var arch=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"/Arch.asset");
            if(!arch) { arch=ArchMesh.Create(1.5f,.3f,.45f,24); AssetDatabase.CreateAsset(arch,Folder+"/Arch.asset"); }

            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var city=new GameObject("Hollow City — original art study").transform;
            Box(city,"Foundation",new Vector3(0,-.35f,0),new Vector3(24,.5f,22),stone,true);
            // Separate walkable slab avoids a collider per paving stone.
            Box(city,"Walkable paving collision",new Vector3(0,-.1f,0),new Vector3(24,.2f,22),stone,true).GetComponent<Renderer>().enabled=false;
            BuildPaving(city,shader,stoneTexture);

            // Arcade facade with a walkable portico behind columns and real arch-shaped mesh.
            for(int i=0;i<5;i++)
            {
                float x=-8+4*i;
                Box(city,"Arcade back wall",new Vector3(x,3.8f,9.3f),new Vector3(3.96f,7.6f,.55f),i%2==0?pale:ochre,true);
                Box(city,"Upper storey",new Vector3(x,5.75f,7.9f),new Vector3(3.96f,3.3f,2.4f),pale,true);
                Box(city,"Cornice",new Vector3(x,7.48f,7.5f),new Vector3(4.05f,.22f,3.2f),stone,false);
                Box(city,"Roof edge",new Vector3(x,7.8f,7.85f),new Vector3(4.1f,.35f,3.45f),tile,true);
                Box(city,"Upper window recess",new Vector3(x,5.9f,6.65f),new Vector3(1.1f,1.65f,.14f),dark,false);
                Box(city,"Window sill",new Vector3(x,5.02f,6.55f),new Vector3(1.4f,.18f,.45f),stone,false);
                Box(city,"Shutter left",new Vector3(x-.72f,5.9f,6.6f),new Vector3(.38f,1.65f,.12f),wood,false);
                Box(city,"Shutter right",new Vector3(x+.72f,5.9f,6.6f),new Vector3(.38f,1.65f,.12f),wood,false);
                var archObject=new GameObject("Limestone arch");
                archObject.transform.SetParent(city,false); archObject.transform.localPosition=new Vector3(x,2.55f,6.6f);
                archObject.AddComponent<MeshFilter>().sharedMesh=arch;
                archObject.AddComponent<MeshRenderer>().sharedMaterial=stone;
                archObject.AddComponent<MeshCollider>().sharedMesh=arch;
                Box(city,"Arch infill",new Vector3(x,4.24f,6.6f),new Vector3(3.98f,.38f,.46f),stone,true);
                Box(city,"Pillar",new Vector3(x-2,1.3f,6.6f),new Vector3(.58f,2.6f,.67f),stone,true);
                Box(city,"Pillar plinth",new Vector3(x-2,.16f,6.6f),new Vector3(.8f,.32f,.85f),stone,true);
            }
            Box(city,"End pillar",new Vector3(10,1.3f,6.6f),new Vector3(.58f,2.6f,.67f),stone,true);

            for(int side=-1;side<=1;side+=2)
            for(int i=0;i<4;i++)
            {
                float z=-7.5f+i*4;
                Box(city,"Side house",new Vector3(side*11,3.45f,z),new Vector3(3,6.9f,3.96f),i%2==0?ochre:pale,true);
                Box(city,"Roof",new Vector3(side*11,7.02f,z),new Vector3(3.3f,.28f,4.1f),tile,false);
                Box(city,"Door recess",new Vector3(side*9.47f,1.2f,z),new Vector3(.13f,2.4f,1.15f),wood,false);
                Box(city,"Upper window",new Vector3(side*9.44f,4.6f,z),new Vector3(.15f,1.5f,1.15f),dark,false);
                Box(city,"Horizontal trim",new Vector3(side*9.38f,3.05f,z),new Vector3(.3f,.2f,4.0f),stone,false);
            }
            for(int s=-1;s<=1;s+=2)
            {
                var stall=new GameObject("Market stall").transform;
                stall.SetParent(city,false); stall.localPosition=new Vector3(s*5,0,-2.5f);
                Box(stall,"Counter",new Vector3(0,1,0),new Vector3(2.6f,.18f,1.2f),wood,true);
                for(int x=-1;x<=1;x+=2)
                for(int z=-1;z<=1;z+=2)
                    Box(stall,"Post",new Vector3(x*1.15f,1.25f,z*.53f),new Vector3(.13f,2.5f,.13f),wood,true);
                var awning=Box(stall,"Linen awning",new Vector3(0,2.55f,0),new Vector3(2.9f,.09f,1.7f),fabric,false);
                awning.transform.localRotation=Quaternion.Euler(12,0,0);
                for(int k=0;k<4;k++)
                    Box(stall,"Goods crate",new Vector3(-.84f+k*.55f,1.2f,0),new Vector3(.42f,.27f,.46f),wood,false);
            }
            Cylinder(city,"Fountain basin",new Vector3(0,.35f,1.8f),new Vector3(2.6f,.35f,2.6f),stone,true);
            Cylinder(city,"Water surface study",new Vector3(0,.72f,1.8f),new Vector3(2.2f,.025f,2.2f),water,false);
            Cylinder(city,"Central pedestal",new Vector3(0,1,1.8f),new Vector3(.65f,.7f,.65f),stone,true);
            var sound=new GameObject("Fountain ambience");
            sound.transform.SetParent(city,false);sound.transform.localPosition=new Vector3(0,.8f,1.8f);
            sound.AddComponent<CourtyardAmbience>();

            var player=new GameObject("Art study walker");
            player.transform.position=new Vector3(0,1,-7);
            var cc=player.AddComponent<CharacterController>(); cc.height=2;cc.radius=.4f;
            player.AddComponent<PlayerMotor>();var input=player.AddComponent<LocalInput>();
            PlaceholderAvatar.AddTo(player);PlaceholderAvatar.SetAppearance(player,0);
            var cameraObject=new GameObject("Art review camera"); cameraObject.tag="MainCamera";
            cameraObject.transform.position=new Vector3(0,3.6f,-10);
            cameraObject.transform.LookAt(new Vector3(0,2.5f,4));
            var camera=cameraObject.AddComponent<Camera>();camera.fieldOfView=55;camera.farClipPlane=100;
            cameraObject.AddComponent<AudioListener>();
            input.SetView(cameraObject.transform);
            var follow=cameraObject.AddComponent<FollowCamera>();follow.SetTarget(player.transform);
            var sun=new GameObject("Warm afternoon sun");
            sun.transform.rotation=Quaternion.Euler(38,-35,0);
            var light=sun.AddComponent<Light>();light.type=LightType.Directional;
            light.color=new Color(1,.83f,.65f);light.intensity=1.15f;light.shadows=LightShadows.Soft;
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new Color(.58f,.66f,.78f);
            RenderSettings.ambientEquatorColor=new Color(.37f,.34f,.31f);
            RenderSettings.ambientGroundColor=new Color(.19f,.17f,.15f);
            if(!EditorSceneManager.SaveScene(scene,ScenePath)) throw new InvalidOperationException("Art scene save failed.");
            AssetDatabase.SaveAssets();
            Selection.activeGameObject=city.gameObject;
        }

        [MenuItem("Maskyr/Upgrade current art study walker")]
        public static void UpgradeWalker()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=ScenePath) return;
            var walker=Object.FindFirstObjectByType<LocalInput>();
            if(!walker) return;
            PlaceholderAvatar.SetAppearance(walker.gameObject,0);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        private static Shader ChooseShader()
        {
            var pipeline=GraphicsSettings.currentRenderPipeline;
            if(!pipeline) return Shader.Find("Standard");
            if(pipeline.GetType().Name.Contains("HDRenderPipeline")) return Shader.Find("HDRP/Lit");
            return null;
        }
        private static void EnsureFolder(string parent,string name)
        { if(!AssetDatabase.IsValidFolder(parent+"/"+name)) AssetDatabase.CreateFolder(parent,name); }
        private static Texture2D Texture(string name,bool masonry,int seed)
        {
            string path=Folder+"/"+name+".asset";
            var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if(texture) return texture;
            texture=SurfaceTexture.Create(256,seed,masonry);AssetDatabase.CreateAsset(texture,path);return texture;
        }
        private static Material Material(string name,Shader shader,Color color,Texture2D texture,float smoothness)
        {
            string path=Folder+"/"+name+".mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(material)
            {
                if(material.shader!=shader) throw new InvalidOperationException("Generated materials use another render pipeline. Migrate materials before rebuilding.");
                return material;
            }
            material=new Material(shader){name=name};
            if(material.HasProperty("_Color")) material.SetColor("_Color",color);
            if(material.HasProperty("_BaseColor")) material.SetColor("_BaseColor",color);
            if(texture)
            {
                if(material.HasProperty("_MainTex")) material.SetTexture("_MainTex",texture);
                if(material.HasProperty("_BaseColorMap")) material.SetTexture("_BaseColorMap",texture);
            }
            if(material.HasProperty("_Metallic")) material.SetFloat("_Metallic",0);
            if(material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness",smoothness);
            if(material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness",smoothness);
            AssetDatabase.CreateAsset(material,path);return material;
        }
        private static GameObject Box(Transform parent,string name,Vector3 position,Vector3 scale,Material material,bool collision)
            => Primitive(PrimitiveType.Cube,parent,name,position,scale,material,collision);
        private static GameObject Cylinder(Transform parent,string name,Vector3 position,Vector3 scale,Material material,bool collision)
            => Primitive(PrimitiveType.Cylinder,parent,name,position,scale,material,collision);
        private static GameObject Primitive(PrimitiveType type,Transform parent,string name,Vector3 position,Vector3 scale,Material material,bool collision)
        {
            var item=GameObject.CreatePrimitive(type);item.name=name;item.transform.SetParent(parent,false);
            item.transform.localPosition=position;item.transform.localScale=scale;
            item.GetComponent<Renderer>().sharedMaterial=material;
            if(!collision) Object.DestroyImmediate(item.GetComponent<Collider>());
            return item;
        }
        private static void BuildPaving(Transform city,Shader shader,Texture2D texture)
        {
            // Persist shared meshes/materials, rather than 528 per-stone objects or
            // editor-only material property blocks that disappear on scene reload.
            var sample=GameObject.CreatePrimitive(PrimitiveType.Cube);
            var cubeMesh=sample.GetComponent<MeshFilter>().sharedMesh;
            var groups=new List<CombineInstance>[4];
            for(int i=0;i<groups.Length;i++) groups[i]=new List<CombineInstance>();
            var random=new System.Random(33);
            for(int z=0;z<22;z++)
            for(int x=0;x<24;x++)
            {
                float offset=(z%2)*.22f;
                groups[random.Next(groups.Length)].Add(new CombineInstance
                {
                    mesh=cubeMesh,
                    transform=Matrix4x4.TRS(new Vector3(-11.5f+x+offset,-.025f,-10.5f+z),
                        Quaternion.identity,new Vector3(.965f,.05f,.965f))
                });
            }
            try
            {
                for(int i=0;i<groups.Length;i++)
                {
                    string path=Folder+"/Paving "+i+".asset";
                    var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    if(!mesh)
                    {
                        mesh=new Mesh {name="Paving batch "+i};
                        mesh.CombineMeshes(groups[i].ToArray(),true,true);
                        AssetDatabase.CreateAsset(mesh,path);
                    }
                    float tint=.8f+i*.065f;
                    var material=Material("Paving tone "+i,shader,new Color(.66f*tint,.57f*tint,.43f*tint),texture,.25f);
                    var batch=new GameObject("Paving batch "+i);
                    batch.transform.SetParent(city,false);
                    batch.AddComponent<MeshFilter>().sharedMesh=mesh;
                    batch.AddComponent<MeshRenderer>().sharedMaterial=material;
                    batch.isStatic=true;
                }
            }
            finally { Object.DestroyImmediate(sample); }
        }
    }
}

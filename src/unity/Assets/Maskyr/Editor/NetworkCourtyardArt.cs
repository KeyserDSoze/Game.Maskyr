using System;
using System.Collections.Generic;
using Maskyr.Art;
using Maskyr.Networking;
using Maskyr.Rules;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Maskyr.Editor
{
    // One playable courtyard; dressing is derived from the exact simulation footprints.
    internal static class NetworkCourtyardArt
    {
        public static GameObject GetOrCreate(NetworkSurfaceLibrary surfaces)
        {
            string path=surfaces.Folder+"/HollowCourtyardV3.prefab";
            var saved=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if(saved)return saved;
            var root=new GameObject("The Hollow City — network courtyard");
            try
            {
                var stone=surfaces.Surface("Limestone",SurfaceKind.Limestone,new Color(.72f,.63f,.50f),1.5f);
                var pale=surfaces.Surface("Ivory plaster",SurfaceKind.Plaster,new Color(.86f,.77f,.64f));
                var ochre=surfaces.Surface("Ochre plaster",SurfaceKind.Plaster,new Color(.78f,.51f,.28f));
                var timber=surfaces.Surface("Walnut",SurfaceKind.Timber,new Color(.32f,.19f,.105f));
                var roof=surfaces.Surface("Terracotta",SurfaceKind.Terracotta,new Color(.57f,.24f,.13f),2);
                var linen=surfaces.Surface("Market linen",SurfaceKind.Linen,new Color(.67f,.23f,.16f),2);
                var dark=surfaces.Solid("Recess",new Color(.095f,.075f,.055f),.1f);
                var water=surfaces.Solid("Water study",new Color(.21f,.42f,.44f),.85f);
                // Only this invisible root has colliders, identical to the dedicated world.
                CourtyardBlockout.Build(root.transform,false);
                var art=new GameObject("Visual architecture").transform;art.SetParent(root.transform,false);
                Paving(art,surfaces);
                var obstacles=ArenaLayout.Obstacles;
                for(int i=0;i<obstacles.Length;i++)
                {
                    var o=obstacles[i];
                    if(i==0)
                    {
                        Box(art,"Square fountain plinth",new Vector3(o.X,.14f,o.Z),new Vector3(o.Width,.28f,o.Depth),stone);
                        for(int s=-1;s<=1;s+=2)
                        {
                            Box(art,"Square basin rim",new Vector3(o.X+s*(o.Width/2-.085f),.74f,o.Z),
                                new Vector3(.17f,.92f,o.Depth),stone);
                            Box(art,"Square basin rim",new Vector3(o.X,.74f,o.Z+s*(o.Depth/2-.085f)),
                                new Vector3(o.Width-.34f,.92f,.17f),stone);
                        }
                        Cylinder(art,"Carved basin",new Vector3(o.X,.55f,o.Z),new Vector3(2.6f,.37f,2.6f),stone);
                        Cylinder(art,"Water surface",new Vector3(o.X,.94f,o.Z),new Vector3(2.20f,.016f,2.20f),water);
                        Cylinder(art,"Central finial",new Vector3(o.X,1.055f,o.Z),new Vector3(.38f,.145f,.38f),stone);
                        var sound=new GameObject("Fountain water");sound.transform.SetParent(art,false);
                        sound.transform.localPosition=new Vector3(o.X,.9f,o.Z);sound.AddComponent<CourtyardAmbience>();
                    }
                    else if(o.Height>=4)
                    {
                        var center=new Vector3(o.X,o.Height/2,o.Z);
                        Box(art,"House masonry core",center,new Vector3(o.Width,o.Height,o.Depth),i%2==0?ochre:pale);
                        Box(art,"Limestone lower course",new Vector3(o.X,.36f,o.Z),new Vector3(o.Width,.72f,o.Depth),stone);
                        Box(art,"Belt course",new Vector3(o.X,2.65f,o.Z),new Vector3(o.Width+.02f,.16f,o.Depth),stone);
                        Box(art,"Cornice",new Vector3(o.X,o.Height-.15f,o.Z),new Vector3(o.Width+.12f,.25f,o.Depth+.12f),stone);
                        Box(art,"Terracotta cap",new Vector3(o.X,o.Height+.13f,o.Z),new Vector3(o.Width+.30f,.26f,o.Depth+.25f),roof);
                        float face=o.X-Mathf.Sign(o.X)*(o.Width/2-.012f);
                        Box(art,"Recessed doorway",new Vector3(face,.99f,o.Z),new Vector3(.022f,1.98f,1.05f),timber);
                        Box(art,"Upper window recess",new Vector3(face,3.8f,o.Z),new Vector3(.022f,1.16f,.78f),dark);
                        for(int s=-1;s<=1;s+=2)
                            Box(art,"Window shutter",new Vector3(face,3.8f,o.Z+s*.55f),new Vector3(.024f,1.15f,.29f),timber);
                    }
                    else if(o.Width>1&&o.Depth>1)
                    {
                        // A low closed market stall. No post extends into a traversable cell.
                        Box(art,"Market counter",new Vector3(o.X,o.Height/2,o.Z),new Vector3(o.Width,o.Height,o.Depth),timber);
                        Box(art,"Counter stone",new Vector3(o.X,o.Height-.04f,o.Z),new Vector3(o.Width,.08f,o.Depth),stone);
                        // Canopy lives over the blocked footprint, not over the walking route.
                        for(int x=-1;x<=1;x+=2)
                        for(int z=-1;z<=1;z+=2)
                            Box(art,"Canopy upright",new Vector3(o.X+x*(o.Width/2-.08f),1.65f,o.Z+z*(o.Depth/2-.08f)),
                                new Vector3(.09f,1.3f,.09f),timber);
                        Box(art,"Linen canopy",new Vector3(o.X,2.34f,o.Z),new Vector3(o.Width,.06f,o.Depth),linen);
                    }
                    else
                    {
                        Box(art,"Perimeter limestone wall",new Vector3(o.X,o.Height/2,o.Z),new Vector3(o.Width,o.Height,o.Depth),stone);
                        Box(art,"Perimeter coping",new Vector3(o.X,o.Height+.08f,o.Z),new Vector3(o.Width,.16f,o.Depth),stone);
                    }
                }
                // Architecture beyond the playable perimeter is scenery only.
                for(int i=0;i<6;i++)
                {
                    float x=-10+i*4;
                    Box(art,"Distant palazzo",new Vector3(x,3.9f,12.4f),new Vector3(3.9f,7.8f,3.4f),i%2==0?pale:ochre);
                    Box(art,"Palazzo cornice",new Vector3(x,7.62f,10.72f),new Vector3(3.98f,.23f,.26f),stone);
                    Box(art,"Palazzo roof",new Vector3(x,8.0f,12.4f),new Vector3(4.05f,.4f,3.6f),roof);
                    for(int j=-1;j<=1;j+=2)
                    {
                        Box(art,"Palazzo window",new Vector3(x+j*.9f,5.25f,10.68f),new Vector3(.70f,1.2f,.025f),dark);
                        Box(art,"Palazzo shutter",new Vector3(x+j*.9f-.45f,5.25f,10.66f),new Vector3(.18f,1.2f,.025f),timber);
                    }
                }
                var wind=new GameObject("Courtyard wind bed");wind.transform.SetParent(art,false);
                wind.transform.localPosition=new Vector3(0,3,-7);
                wind.AddComponent<CourtyardAmbience>().Configure(SoundscapeKind.Wind,187,.16f,25);
                var market=new GameObject("Market rustle bed");market.transform.SetParent(art,false);
                market.transform.localPosition=new Vector3(4,1,7);
                market.AddComponent<CourtyardAmbience>().Configure(SoundscapeKind.Market,293,.19f,16);
                saved=PrefabUtility.SaveAsPrefabAsset(root,path);
                if(!saved)throw new InvalidOperationException("Network courtyard prefab could not be saved.");
                AssetDatabase.SaveAssets();return saved;
            }
            finally{Object.DestroyImmediate(root);}
        }

        private static GameObject Box(Transform root,string name,Vector3 position,Vector3 scale,Material material)
            => Primitive(root,name,PrimitiveType.Cube,position,scale,material);
        private static GameObject Cylinder(Transform root,string name,Vector3 position,Vector3 scale,Material material)
            => Primitive(root,name,PrimitiveType.Cylinder,position,scale,material);
        private static GameObject Primitive(Transform root,string name,PrimitiveType type,Vector3 position,Vector3 scale,Material material)
        {
            var item=GameObject.CreatePrimitive(type);item.name=name;item.transform.SetParent(root,false);
            item.transform.localPosition=position;item.transform.localScale=scale;
            item.GetComponent<Renderer>().sharedMaterial=material;
            Object.DestroyImmediate(item.GetComponent<Collider>());
            item.isStatic=true;return item;
        }
        private static void Paving(Transform root,NetworkSurfaceLibrary surfaces)
        {
            var source=GameObject.CreatePrimitive(PrimitiveType.Cube);
            var mesh=source.GetComponent<MeshFilter>().sharedMesh;
            var groups=new List<CombineInstance>[4];
            for(int i=0;i<4;i++)groups[i]=new List<CombineInstance>();
            var random=new System.Random(87);
            try
            {
                for(int z=0;z<20;z++)
                for(int x=0;x<24;x++)
                    groups[random.Next(4)].Add(new CombineInstance
                    {mesh=mesh,transform=Matrix4x4.TRS(new Vector3(x-11.5f,-.024f,z-9.5f),Quaternion.identity,new Vector3(.976f,.048f,.976f))});
                // Thin dark mortar bed prevents gaps from exposing the camera collision slab.
                Box(root,"Paving mortar",new Vector3(0,-.061f,0),new Vector3(24,.075f,20),
                    surfaces.Solid("Mortar",new Color(.27f,.245f,.215f),.12f));
                for(int i=0;i<4;i++)
                {
                    string path=surfaces.Folder+"/NetworkPaving"+i+".asset";
                    var combined=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    if(!combined)
                    {
                        combined=new Mesh{name="Paving group "+i};
                        combined.CombineMeshes(groups[i].ToArray(),true,true);
                        AssetDatabase.CreateAsset(combined,path);
                    }
                    var item=new GameObject("Paving group "+i);item.transform.SetParent(root,false);
                    item.AddComponent<MeshFilter>().sharedMesh=combined;
                    float t=.76f+i*.055f;
                    item.AddComponent<MeshRenderer>().sharedMaterial=surfaces.Surface("Paving "+i,SurfaceKind.Limestone,
                        new Color(t,t*.88f,t*.72f),.5f);
                    item.isStatic=true;
                }
            }
            finally{Object.DestroyImmediate(source);}
        }
    }
}

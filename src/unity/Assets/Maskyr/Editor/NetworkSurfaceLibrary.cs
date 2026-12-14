using System;
using System.IO;
using Maskyr.Rules;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Maskyr.Editor
{
    // Persistent, explicitly generated assets referenced by the client scene.
    internal sealed class NetworkSurfaceLibrary
    {
        public readonly string Folder;
        public readonly bool Hdrp;
        public readonly Shader Lit;
        public NetworkSurfaceLibrary()
        {
            var pipeline=GraphicsSettings.currentRenderPipeline;
            Hdrp=pipeline&&pipeline.GetType().Name.Contains("HDRenderPipeline");
            if(pipeline&&!Hdrp)throw new InvalidOperationException("Use Built-in or the configured HDRP pipeline.");
            Lit=Shader.Find(Hdrp?"HDRP/Lit":"Standard");
            if(!Lit)throw new InvalidOperationException("Required lit shader unavailable.");
            Ensure("Assets/Maskyr","GeneratedNetworkArt");
            Ensure("Assets/Maskyr/GeneratedNetworkArt",Hdrp?"HDRP-v1":"BuiltIn-v1");
            Folder="Assets/Maskyr/GeneratedNetworkArt/"+(Hdrp?"HDRP-v1":"BuiltIn-v1");
        }
        private static void Ensure(string parent,string name)
        {if(!AssetDatabase.IsValidFolder(parent+"/"+name))AssetDatabase.CreateFolder(parent,name);}
        private static byte Byte(double value)=>(byte)Math.Round(Math.Max(0,Math.Min(1,value))*255);
        private Texture2D Texture(SurfaceKind kind,string channel,int seed)
        {
            string path=Folder+"/"+kind+"-"+channel+".png";
            var existing=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if(existing)return existing;
            const int size=256;
            bool normal=channel=="normal";
            var texture=new Texture2D(size,size,TextureFormat.RGBA32,false,channel!="albedo");
            var pixels=new Color32[size*size];
            try
            {
                for(int y=0;y<size;y++)
                for(int x=0;x<size;x++)
                {
                    double u=(x+.5)/size,v=(y+.5)/size;
                    var s=SurfaceRelief.Sample(kind,u,v,seed);
                    if(normal)
                    {
                        var n=SurfaceRelief.Normal(kind,u,v,seed,1d/size);
                        pixels[y*size+x]=new Color32(Byte(n.X*.5+.5),Byte(n.Y*.5+.5),Byte(n.Z*.5+.5),255);
                    }
                    else if(channel=="mask")
                        pixels[y*size+x]=new Color32(0,Byte(s.Occlusion),255,Byte(s.Smoothness));
                    else
                    {
                        byte gray=Byte(s.Albedo);
                        pixels[y*size+x]=new Color32(gray,gray,gray,255);
                    }
                }
                texture.SetPixels32(pixels);texture.Apply(false,false);
                File.WriteAllBytes(path,texture.EncodeToPNG());
            }
            finally{UnityEngine.Object.DestroyImmediate(texture);}
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=AssetImporter.GetAtPath(path) as TextureImporter;
            if(importer==null)throw new InvalidOperationException("Texture import failed.");
            importer.textureType=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
            importer.convertToNormalmap=false;importer.sRGBTexture=channel=="albedo";
            importer.alphaSource=TextureImporterAlphaSource.FromInput;importer.alphaIsTransparency=false;
            importer.wrapMode=TextureWrapMode.Repeat;importer.filterMode=FilterMode.Trilinear;
            importer.mipmapEnabled=true;importer.anisoLevel=4;
            importer.textureCompression=TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
        public Material Surface(string name,SurfaceKind kind,Color color,float tiling=1)
        {
            string path=Folder+"/"+name+".mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(material)return material;
            int seed=31+(int)kind*17;
            var albedo=Texture(kind,"albedo",seed);
            var normal=Texture(kind,"normal",seed);
            var mask=Texture(kind,"mask",seed);
            material=new Material(Lit){name=name,enableInstancing=true};
            material.SetColor(Hdrp?"_BaseColor":"_Color",color);
            string baseMap=Hdrp?"_BaseColorMap":"_MainTex";
            material.SetTexture(baseMap,albedo);material.SetTextureScale(baseMap,Vector2.one*tiling);
            material.SetTexture(Hdrp?"_NormalMap":"_BumpMap",normal);
            material.EnableKeyword("_NORMALMAP");
            material.SetFloat("_Metallic",0);
            if(Hdrp)
            {
                material.SetTexture("_MaskMap",mask);material.EnableKeyword("_MASKMAP");
                material.SetFloat("_Smoothness",.25f);
                UnityEngine.Rendering.HighDefinition.HDMaterial.ValidateMaterial(material);
            }
            else
            {
                material.SetTexture("_OcclusionMap",mask);
                material.SetTextureScale("_BumpMap",Vector2.one*tiling);
                material.SetTextureScale("_OcclusionMap",Vector2.one*tiling);
                material.SetFloat("_Glossiness",.25f);
            }
            AssetDatabase.CreateAsset(material,path);return material;
        }
        public Material SmokeMaterial()
        {
            string path=Folder+"/Smoke billboard.mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(material)return material;
            string texturePath=Folder+"/Smoke puff.asset";
            var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if(!texture)
            {
                const int size=128;
                texture=new Texture2D(size,size,TextureFormat.RGBA32,true,false){name="Original smoke puff",
                    wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
                var pixels=new Color32[size*size];
                for(int y=0;y<size;y++)
                for(int x=0;x<size;x++)
                    pixels[y*size+x]=new Color32(153,150,144,Byte(SmokePuffShape.Alpha(x/(size-1d),y/(size-1d),73)*.55));
                texture.SetPixels32(pixels);texture.Apply(true,false);
                AssetDatabase.CreateAsset(texture,texturePath);
            }
            var shader=Shader.Find(Hdrp?"HDRP/Unlit":"Unlit/Transparent");
            if(!shader)throw new InvalidOperationException("Smoke billboard shader unavailable.");
            material=new Material(shader){name="Smoke billboard"};
            if(Hdrp)
            {
                material.SetColor("_UnlitColor",Color.white);
                material.SetTexture("_UnlitColorMap",texture);
                UnityEngine.Rendering.HighDefinition.HDMaterial.SetSurfaceType(material,true);
                if(!UnityEngine.Rendering.HighDefinition.HDMaterial.ValidateMaterial(material))
                    throw new InvalidOperationException("HDRP smoke material could not be validated.");
            }
            else material.SetTexture("_MainTex",texture);
            AssetDatabase.CreateAsset(material,path);return material;
        }
        public Maskyr.Art.AvatarMaterialPalette AvatarPalette()
        {
            string path=Folder+"/AvatarPalette.asset";
            var palette=AssetDatabase.LoadAssetAtPath<Maskyr.Art.AvatarMaterialPalette>(path);
            if(palette)return palette;
            palette=ScriptableObject.CreateInstance<Maskyr.Art.AvatarMaterialPalette>();
            palette.cloth=Surface("Avatar cloth",SurfaceKind.Linen,Color.white,2);
            palette.linen=Surface("Avatar fine linen",SurfaceKind.Linen,Color.white,3);
            palette.leather=Surface("Avatar leather",SurfaceKind.Plaster,Color.white,2);
            palette.skin=Solid("Avatar skin study",Color.white,.31f);
            palette.metal=Solid("Avatar metal study",Color.white,.65f);
            palette.metal.SetFloat("_Metallic",.65f);
            if(Hdrp)UnityEngine.Rendering.HighDefinition.HDMaterial.ValidateMaterial(palette.metal);
            EditorUtility.SetDirty(palette.metal);
            AssetDatabase.CreateAsset(palette,path);AssetDatabase.SaveAssets();return palette;
        }
        public Material Solid(string name,Color color,float smoothness)
        {
            string path=Folder+"/"+name+".mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(material)return material;
            material=new Material(Lit){name=name,enableInstancing=true};
            material.SetColor(Hdrp?"_BaseColor":"_Color",color);
            material.SetFloat("_Metallic",0);material.SetFloat(Hdrp?"_Smoothness":"_Glossiness",smoothness);
            if(Hdrp)UnityEngine.Rendering.HighDefinition.HDMaterial.ValidateMaterial(material);
            AssetDatabase.CreateAsset(material,path);return material;
        }
    }
}

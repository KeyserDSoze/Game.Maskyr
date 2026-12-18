using System;
using UnityEngine;

namespace Maskyr.Art
{
    public static class SurfaceTexture
    {
        public static Texture2D Create(int size,int seed,bool masonry)
        {
            if(size<16 || size>1024 || (size&(size-1))!=0)
                throw new ArgumentOutOfRangeException(nameof(size));
            var texture=new Texture2D(size,size,TextureFormat.RGBA32,true);
            texture.name=masonry?"Procedural masonry":"Procedural plaster";
            texture.wrapMode=TextureWrapMode.Repeat;
            texture.filterMode=FilterMode.Trilinear;
            var pixels=new Color32[size*size];
            var random=new System.Random(seed);
            double phase=random.NextDouble()*Math.PI*2;
            for(int y=0;y<size;y++)
            for(int x=0;x<size;x++)
            {
                double u=(double)x/size,v=(double)y/size;
                double broad=Math.Sin(2*Math.PI*u*3+phase)*Math.Cos(2*Math.PI*v*2);
                double fine=Math.Sin(2*Math.PI*(u*13+v*17)+phase);
                double grain=(random.NextDouble()-0.5)*0.07;
                double value=0.79+0.075*broad+0.025*fine+grain;
                if(masonry)
                {
                    double row=v*8, col=u*4+((int)row%2)*0.5;
                    if(row-Math.Floor(row)<0.075 || col-Math.Floor(col)<0.045) value*=0.68;
                }
                byte gray=(byte)Mathf.Clamp((float)(value*255),0,255);
                pixels[y*size+x]=new Color32(gray,gray,gray,255);
            }
            texture.SetPixels32(pixels); texture.Apply(true,false);
            return texture;
        }
    }
}

#nullable enable
using System;
using System.Collections.Generic;

namespace Maskyr.Rules
{
    // A playable floor above the first loft. The stairwell is an opening in
    // the collision slab, with an authored traversal in both directions.
    public readonly struct VerticalStorey
    {
        public readonly int Block,Surface;
        public readonly float MinX,MaxX,MinZ,MaxZ,Floor,Ceiling;
        public readonly SpatialPoint StairFrom,StairTo;
        public readonly float NormalX,NormalZ;
        public VerticalStorey(int block,int surface,float minX,float maxX,float minZ,float maxZ,
            float floor,float ceiling,SpatialPoint stairFrom,SpatialPoint stairTo,float nx,float nz)
        {
            Block=block;Surface=surface;MinX=minX;MaxX=maxX;MinZ=minZ;MaxZ=maxZ;
            Floor=floor;Ceiling=ceiling;StairFrom=stairFrom;StairTo=stairTo;NormalX=nx;NormalZ=nz;
        }
    }

    internal static class VerticalStoreys
    {
        internal static List<VerticalStorey> Build(IReadOnlyList<VerticalBuilding> buildings,
            IReadOnlyList<VerticalLoft> lofts,List<SpatialBox> boxes,List<WalkSurface> surfaces,List<TraversalLink> links)
        {
            var result=new List<VerticalStorey>();
            int surface=500,link=3000;
            foreach(var loft in lofts)
            {
                var b=buildings[loft.Block];
                int count=b.Height>=14f?2:b.Height>=11.5f?1:0;
                if(count==0)continue;
                float x0=b.MinX,x1=b.MaxX,z0=b.MinZ,z1=b.MaxZ;
                // Replace the former solid upper mass with perimeter walls,
                // floor slabs and an intact roof. Fail if the layout changed.
                int mass=boxes.FindIndex(box=>
                    Math.Abs(box.Center.X-(x0+x1)/2)<.01f&&Math.Abs(box.Center.Z-(z0+z1)/2)<.01f&&
                    Math.Abs(box.Size.X-(x1-x0))<.01f&&Math.Abs(box.Size.Z-(z1-z0))<.01f&&
                    Math.Abs(box.Center.Height-box.Size.Height/2-6.8f)<.01f&&
                    Math.Abs(box.Center.Height+box.Size.Height/2-b.Height)<.01f);
                if(mass<0)throw new InvalidOperationException("Missing upper mass for block "+loft.Block);
                boxes.RemoveAt(mass);
                void Box(float a,float c,float d,float e,float bottom,float top)
                {
                    if(c-a<.01f||e-d<.01f||top-bottom<.01f)return;
                    boxes.Add(new SpatialBox(new SpatialPoint((a+c)/2,(d+e)/2,(bottom+top)/2),
                        new SpatialPoint(c-a,e-d,top-bottom)));
                }
                const float wall=.6f,slab=.4f;
                Box(x0,x0+wall,z0,z1,6.8f,b.Height-slab);
                Box(x1-wall,x1,z0,z1,6.8f,b.Height-slab);
                Box(x0+wall,x1-wall,z0,z0+wall,6.8f,b.Height-slab);
                Box(x0+wall,x1-wall,z1-wall,z1,6.8f,b.Height-slab);
                Box(x0,x1,z0,z1,b.Height-slab,b.Height);
                float nx=loft.NormalX,nz=loft.NormalZ,tx=-nz,tz=nx;
                // The new stairs rise toward the facade beside the original
                // flight. The landing starts beyond the lower stairwell.
                float ax=loft.StairX1-nx*.8f,az=loft.StairZ1-nz*.8f;
                float cx=loft.StairX0-nx*.7f,cz=loft.StairZ0-nz*.7f;
                float hx0=Math.Min(ax,cx)-Math.Abs(tx)*.7f,hx1=Math.Max(ax,cx)+Math.Abs(tx)*.7f;
                float hz0=Math.Min(az,cz)-Math.Abs(tz)*.7f,hz1=Math.Max(az,cz)+Math.Abs(tz)*.7f;
                int previous=loft.Surface;
                float lower=loft.Floor;
                for(int i=0;i<count;i++)
                {
                    float floor=7.2f+i*3.6f,ceiling=i+1<count?floor+3.6f-slab:b.Height-slab;
                    Box(x0,hx0,z0,z1,floor-slab,floor);
                    Box(hx1,x1,z0,z1,floor-slab,floor);
                    Box(hx0,hx1,z0,hz0,floor-slab,floor);
                    Box(hx0,hx1,hz1,z1,floor-slab,floor);
                    int id=surface++;
                    surfaces.Add(new WalkSurface(id,x0+wall,x1-wall,z0+wall,z1-wall,floor));
                    var entry=new SpatialPoint(loft.StairX1-nx*1.3f,loft.StairZ1-nz*1.3f,lower);
                    var foot=new SpatialPoint(ax,az,lower);
                    var rim=new SpatialPoint(loft.StairX0-nx*1.2f,loft.StairZ0-nz*1.2f,floor);
                    var exit=new SpatialPoint(loft.StairX0,loft.StairZ0,floor);
                    links.Add(new TraversalLink(link++,previous,id,TraversalKind.Climb,entry,exit,110,foot,rim));
                    links.Add(new TraversalLink(link++,id,previous,TraversalKind.Drop,exit,entry,110,rim,foot));
                    result.Add(new VerticalStorey(loft.Block,id,x0+wall,x1-wall,z0+wall,z1-wall,
                        floor,ceiling,entry,exit,nx,nz));
                    previous=id;lower=floor;
                }
            }
            return result;
        }
    }
}

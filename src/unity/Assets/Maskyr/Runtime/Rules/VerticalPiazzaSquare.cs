#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace Maskyr.Rules
{
    // The square itself and what stands along the streets around it.
    internal sealed partial class PiazzaBuilder
    {
        // One piece in the open street, if the ground there is free. Returns whether it stands.
        private bool Street(string kind,float x,float z,float sizeX,float sizeZ,float sizeY,float faceX=0,float faceZ=0,float margin=.05f)
        {
            if(Kept(1,x-sizeX/2,x+sizeX/2,z-sizeZ/2,z+sizeZ/2)||
               !Empty(x-sizeX/2,x+sizeX/2,z-sizeZ/2,z+sizeZ/2,0,sizeY,margin))return false;
            Put(kind,1,x,z,0,sizeX,sizeZ,sizeY,faceX,faceZ,-1);
            return true;
        }
        private void Square()
        {
            {
                float x=WX(PiazzaAtlas.FountainX),z=WZ(PiazzaAtlas.FountainY);
                Put("fountain",1,x,z,0,6,6,.75f,0,0,-1);
                Box("peacock",x-.6f,x+.6f,z-.6f,z+.6f,.75f,3.2f);
                foreach(var (dx,dz) in new[]{(1f,0f),(-1f,0f),(0f,1f),(0f,-1f)})
                {
                    Street("bench",x+dx*7,z+dz*7,dx!=0?.5f:2.2f,dx!=0?2.2f:.5f,.45f,-dx,-dz);
                    Street("planter",x+(dx!=0?dx*6.5f:6.5f*dz),z+(dz!=0?dz*6.5f:-6.5f*dx),1.2f,1.2f,.7f);
                }
            }
            for(int i=0;i<PiazzaAtlas.Stalls.Length;i++)
            {
                var (ax,ay)=PiazzaAtlas.Stalls[i];
                float x=WX(ax),z=WZ(ay),out_=i<3?1:-1;
                // The counter looks away from the other row; the stallholder stands behind it.
                Put("stall",1,x,z+out_*1.15f,0,6.6f,.7f,1.05f,0,out_,-1);
                foreach(var (dx,dz) in new[]{(-3.4f,-1.4f),(3.4f,-1.4f),(-3.4f,1.4f),(3.4f,1.4f)})
                    Box("stallpost",x+dx-.08f,x+dx+.08f,z+dz-.08f,z+dz+.08f,0,2.6f);
                Box("canopy",x-3.6f,x+3.6f,z-1.7f,z+1.7f,2.6f,2.72f);
            }
            {
                // The loggetta: a tiled roof on columns where the crier reads the news; its roof can be climbed.
                float x=WX(PiazzaAtlas.LoggiaX),z=WZ(PiazzaAtlas.LoggiaY),top=3.6f;
                foreach(float dx in new[]{-3.8f,0f,3.8f})
                    foreach(float dz in new[]{-2.3f,2.3f})
                        Box("column:loggetta",x+dx-.18f,x+dx+.18f,z+dz-.18f,z+dz+.18f,0,top-Slab);
                Box("loggetta",x-4.2f,x+4.2f,z-2.7f,z+2.7f,top-Slab,top);
                int surface=600;
                surfaces.Add(new WalkSurface(surface,x-4.2f,x+4.2f,z-2.7f,z+2.7f,top));
                var foot=new SpatialPoint(x+4.75f,z+1,0);var rim=new SpatialPoint(x+4.75f,z+1,top);
                var up=new SpatialPoint(x+3.2f,z+1,top);
                links.Add(new TraversalLink(wallLink++,1,surface,TraversalKind.Climb,foot,up,36,rim){Outward=(1,0)});
                links.Add(new TraversalLink(wallLink++,surface,1,TraversalKind.Drop,up,foot,24,rim));
                Keep(1,foot.X-.8f,foot.X+.8f,foot.Z-.8f,foot.Z+.8f);
                Street("bench",x-2,z+1.6f,2.2f,.5f,.45f,0,-1);
                Street("bench",x+2,z+1.6f,2.2f,.5f,.45f,0,-1);
            }
            Street("well",WX(PiazzaAtlas.WellX),WZ(PiazzaAtlas.WellY),1.6f,1.6f,1f);
            Street("shrine",WX(PiazzaAtlas.ShrineX),WZ(PiazzaAtlas.ShrineY),.6f,1.2f,2.6f,-1,0);
            foreach(var (ax,ay) in PiazzaAtlas.Carts)Street("cart",WX(ax),WZ(ay),2.4f,1.3f,1.1f,1,0);
            // Along the walls every street gets its own clutter, never the same twice in a row.
            IEnumerable<float> Partitions(AtlasBuilding b,char side)
            {
                var pairs=side=='N'?new[]{(0,1),(1,2)}:side=='S'?new[]{(6,7),(7,8)}:
                    side=='W'?new[]{(0,3),(3,6)}:new[]{(2,5),(5,8)};
                foreach(var (a,c) in pairs)
                {
                    if(b.Floors[0].Open.Any(o=>o.A==a&&o.B==c||o.A==c&&o.B==a))continue;
                    var (x0,x1,z0,_)=Cell(b,a);
                    yield return side=='N'||side=='S'?x1:z0;
                }
            }
            var clutter=new[]{("bench",2f,.5f,.45f),("barrel",.8f,.8f,1f),("planter",1f,.8f,.6f),("crate",1f,1f,.9f),
                ("sacks",1.2f,.8f,.8f),("hay",1.4f,1f,1.1f),("barrel",.8f,.8f,1f),("cart",2.2f,1.2f,1.1f)};
            int n=0;
            foreach(var b in PiazzaAtlas.Buildings)
                foreach(char side in new[]{'N','E','S','W'})
                {
                    var (nx,nz)=Normal(side);
                    float from=nx!=0?WZ(b.Y+b.Depth):WX(b.X),length=nx!=0?b.Depth:b.Width;
                    foreach(float share in new[]{.1f,.34f,.62f,.9f})
                    {
                        var (kind,w,d,h)=clutter[n++*3%clutter.Length];
                        // The street stays clear where a partition meets the face, between one bay and the next.
                        if(Partitions(b,side).Any(line=>Math.Abs(from+length*share-line)<w/2+Inner/2))continue;
                        var face=Face(b,side,from+length*share);
                        float x=face.X+nx*(d/2+.05f),z=face.Z+nz*(d/2+.05f);
                        Street(kind,x,z,nx!=0?d:w,nx!=0?w:d,h,nx,nz);
                    }
                }
        }
    }
}

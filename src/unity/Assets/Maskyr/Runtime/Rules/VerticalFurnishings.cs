using System;
using System.Collections.Generic;

namespace Maskyr.Rules
{
    // Collision follows the same local coordinates as the Renaissance room dressing.
    internal static class VerticalFurnishings
    {
        internal static void Build(IReadOnlyList<VerticalBuilding> buildings,IReadOnlyList<VerticalRoom> rooms,
            List<SpatialBox> boxes,List<WalkSurface> surfaces,List<TraversalLink> links)
        {
            int surface=3000,link=10000;
            void Box(float x0,float x1,float z0,float z1,float bottom,float top)
            {
                boxes.Add(new SpatialBox(new SpatialPoint((x0+x1)/2,(z0+z1)/2,(bottom+top)/2),
                    new SpatialPoint(x1-x0,z1-z0,top-bottom)));
            }
            void Top(float x0,float x1,float z0,float z1,float height,SpatialPoint entry,SpatialPoint exit)
            {
                int id=surface++;
                surfaces.Add(new WalkSurface(id,x0,x1,z0,z1,height));
                var rim=new SpatialPoint(entry.X,entry.Z,height);
                links.Add(new TraversalLink(link++,1,id,TraversalKind.Climb,entry,exit,36,rim));
                links.Add(new TraversalLink(link++,id,1,TraversalKind.Drop,exit,entry,24,rim));
            }
            foreach(var r in rooms)
            {
                float nx=r.NormalX,nz=r.NormalZ,tx=-nz,tz=nx,h=r.Width/2;
                SpatialPoint P(float u,float v,float y)=>new SpatialPoint(r.DoorX+tx*u-nx*v,r.DoorZ+tz*u-nz*v,y);
                (float X0,float X1,float Z0,float Z1) Rect(float u0,float u1,float v0,float v1)
                {
                    var a=P(u0,v0,0);var b=P(u1,v1,0);
                    return (Math.Min(a.X,b.X),Math.Max(a.X,b.X),Math.Min(a.Z,b.Z),Math.Max(a.Z,b.Z));
                }
                void Solid(float u0,float u1,float v0,float v1,float bottom,float top)
                {var q=Rect(u0,u1,v0,v1);Box(q.X0,q.X1,q.Z0,q.Z1,bottom,top);}
                if(r.Kind==0)
                {
                    Solid(-1.8f,1.8f,3.5f,4.4f,0,.86f);
                    Solid(-1.7f,1.7f,2.9f,3.3f,0,.48f);
                    Solid(-1.7f,1.7f,4.6f,5f,0,.48f);
                    foreach(var (u,v) in new[]{(-h+1,8f),(-h+1,7f),(h-1,8f)})
                        Solid(u-.4f,u+.4f,v-.4f,v+.4f,0,.95f);
                    var q=Rect(-1.8f,1.8f,3.5f,4.4f);
                    Top(q.X0,q.X1,q.Z0,q.Z1,.86f,P(0,2.25f,0),P(0,3.95f,.86f));
                }
                else if(r.Kind==1||r.Kind==3)
                {
                    // Keep the stair approach clear along the left wall.
                    Solid(-h+.7f,-h+1.5f,5.5f,6.3f,0,r.Kind==1?1.6f:.8f);
                    Solid(h-1.5f,h-.7f,.7f,1.5f,0,.8f);
                    Solid(h-2.5f,h-1.7f,.7f,1.5f,0,.8f);
                    if(r.Kind==3)
                    {
                        Solid(-h+.7f,-h+1.5f,6.5f,7.3f,0,.8f);
                        foreach(var (u,v) in new[]{(-h+1,8f),(h-1,8f),(h-1,7f)})
                            Solid(u-.4f,u+.4f,v-.4f,v+.4f,0,.95f);
                    }
                    else
                        foreach(var (u,v) in new[]{(-h+1,8f),(-h+1.9f,8.1f),(h-1,8f),(h-1.9f,7.9f)})
                            Solid(u-.35f,u+.35f,v-.3f,v+.3f,0,.7f);
                }
                else
                {
                    Solid(-2.1f,-.9f,3.7f,4.3f,0,.75f);
                    Solid(h-1.7f,h-.1f,7.7f,8.5f,0,2.4f);
                    Solid(-h+.6f,-h+2.4f,7.4f,8.3f,0,.9f);
                }
            }
            foreach(var b in buildings)
            {
                if(b.Kind!="house")continue;
                float x=(b.MinX+b.MaxX)/2,z=(b.MinZ+b.MaxZ)/2;
                Box(x-3.2f,x-1.6f,z+1.95f,z+2.85f,0,.86f);
                Top(x-3.2f,x-1.6f,z+1.95f,z+2.85f,.86f,
                    new SpatialPoint(x-.95f,z+2.4f,0),new SpatialPoint(x-2.2f,z+2.4f,.86f));
                foreach(var (sx,sz) in new[]{(-3f,1.9f),(-1.8f,1.9f),(-3f,2.9f),(-1.8f,2.9f)})
                    Box(x+sx-.2f,x+sx+.2f,z+sz-.2f,z+sz+.2f,0,.45f);
                foreach(var (sx,sz) in new[]{(2.8f,2.9f),(3f,2f),(-3f,-2.8f)})
                    Box(x+sx-.4f,x+sx+.4f,z+sz-.4f,z+sz+.4f,0,.95f);
                Box(x+2.6f,x+3.8f,z-3.25f,z-2.55f,0,1.1f);
                Box(x-3.05f,x-1.95f,z+1.6f,z+3.6f,3,3.58f);
                Box(x+2.1f,x+3.3f,z+2.45f,z+3.15f,3,3.55f);
            }
        }
    }
}

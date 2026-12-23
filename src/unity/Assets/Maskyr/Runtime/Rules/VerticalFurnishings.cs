using System;
using System.Collections.Generic;

namespace Maskyr.Rules
{
    // Collision follows the same local coordinates as the Renaissance room dressing.
    internal static class VerticalFurnishings
    {
        internal static List<VerticalShopFixture> Build(IReadOnlyList<VerticalBuilding> buildings,IReadOnlyList<VerticalRoom> rooms,
            List<SpatialBox> boxes,List<WalkSurface> surfaces,List<TraversalLink> links,out List<int> houseFurnitureBoxes,bool residential=false)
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
            var fixtures=VerticalShopInteriors.Build(rooms,boxes);
            foreach(var f in fixtures)
            {
                if(f.Kind!="communal_table")continue;
                var r=System.Linq.Enumerable.First(rooms,r=>r.Block==f.Block);
                // Stand clear of whatever sits before the table: a bench, or its own length.
                float away=r.Width<7?Math.Max(f.Size.X,f.Size.Z)/2+.7f:2.6f;
                var entry=new SpatialPoint(f.Center.X+r.NormalX*away,f.Center.Z+r.NormalZ*away,0);
                var exit=new SpatialPoint(f.Center.X,f.Center.Z,.86f);
                Top(f.Center.X-f.Size.X/2,f.Center.X+f.Size.X/2,
                    f.Center.Z-f.Size.Z/2,f.Center.Z+f.Size.Z/2,.86f,entry,exit);
            }
            houseFurnitureBoxes=new List<int>();
            int houseIndex=0;
            foreach(var b in buildings)
            {
                if(b.Kind!="house"&&b.Kind!="palazzo")continue;
                int firstBox=boxes.Count;
                float x=(b.MinX+b.MaxX)/2,z=(b.MinZ+b.MaxZ)/2;
                bool workshop=houseIndex++%2==1;
                // The noble house is furnished by its own builder.
                if(b.Kind=="palazzo")continue;
                float X(float dx)=>x+(workshop?-dx:dx);
                void LocalBox(float a,float c,float d,float e,float bottom,float top)=>
                    Box(Math.Min(X(a),X(c)),Math.Max(X(a),X(c)),z+d,z+e,bottom,top);
                LocalBox(-3.2f,-1.6f,1.95f,2.85f,0,.86f);
                Top(Math.Min(X(-3.2f),X(-1.6f)),Math.Max(X(-3.2f),X(-1.6f)),z+1.95f,z+2.85f,.86f,
                    new SpatialPoint(X(-.95f),z+2.4f,0),new SpatialPoint(X(-2.2f),z+2.4f,.86f));
                foreach(var (sx,sz) in new[]{(-3f,1.9f),(-1.8f,1.9f),(-3f,2.9f),(-1.8f,2.9f)})
                    LocalBox(sx-.2f,sx+.2f,sz-.2f,sz+.2f,0,.45f);
                foreach(var (sx,sz) in new[]{(2.8f,2.9f),(3f,2f),(-3f,-2.8f)})
                    LocalBox(sx-.4f,sx+.4f,sz-.4f,sz+.4f,0,.95f);
                LocalBox(2.6f,3.8f,-3.25f,-2.55f,0,1.1f);
                // Leave the rear window approaches clear in the inhabited houses.
                LocalBox(-3.05f,-1.95f,residential?-3.6f:1.6f,residential?-1.6f:3.6f,3,3.58f);
                LocalBox(2.1f,3.3f,residential?-3.15f:2.45f,residential?-2.45f:3.15f,3,workshop?5.15f:3.55f);
                for(int i=firstBox;i<boxes.Count;i++)houseFurnitureBoxes.Add(i);
            }
            return fixtures;
        }
    }
}


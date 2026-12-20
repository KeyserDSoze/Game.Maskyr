using System;
using System.Collections.Generic;

namespace Maskyr.Rules
{
    // Collision follows the same local coordinates as the Renaissance room dressing.
    internal static class VerticalFurnishings
    {
        internal static List<VerticalShopFixture> Build(IReadOnlyList<VerticalBuilding> buildings,IReadOnlyList<VerticalRoom> rooms,
            List<SpatialBox> boxes,List<WalkSurface> surfaces,List<TraversalLink> links,out List<int> houseFurnitureBoxes)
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
                var entry=new SpatialPoint(f.Center.X+r.NormalX*1.35f,f.Center.Z+r.NormalZ*1.35f,0);
                var exit=new SpatialPoint(f.Center.X,f.Center.Z,.86f);
                Top(f.Center.X-f.Size.X/2,f.Center.X+f.Size.X/2,
                    f.Center.Z-f.Size.Z/2,f.Center.Z+f.Size.Z/2,.86f,entry,exit);
            }
            houseFurnitureBoxes=new List<int>();
            foreach(var b in buildings)
            {
                if(b.Kind!="house")continue;
                int firstBox=boxes.Count;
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
                for(int i=firstBox;i<boxes.Count;i++)houseFurnitureBoxes.Add(i);
            }
            return fixtures;
        }
    }
}

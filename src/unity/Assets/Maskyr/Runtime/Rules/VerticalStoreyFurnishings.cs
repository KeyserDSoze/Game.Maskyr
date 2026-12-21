using System;
using System.Collections.Generic;
using System.Linq;

namespace Maskyr.Rules
{
    public readonly struct VerticalFurniture
    {
        public readonly int Surface,Yaw;
        public readonly string Kind;
        public readonly SpatialPoint Center,Size;
        public VerticalFurniture(int surface,string kind,SpatialPoint center,SpatialPoint size,int yaw)
        {Surface=surface;Kind=kind;Center=center;Size=size;Yaw=yaw;}
    }

    // Place furniture against the perimeter, leaving routes and door approaches
    // clear. The exported boxes also provide authoritative physical collision.
    internal static class VerticalStoreyFurnishings
    {
        private static readonly (string kind,float width,float depth,float height)[] Types={
            ("bed",2.14f,1.04f,1.02f),("wardrobe",1.3f,.7f,2.18f),
            ("table_long",3.2f,1.8f,.99f),("table",1.6f,1.92f,1.06f)};

        internal static List<VerticalFurniture> Build(IReadOnlyList<VerticalStorey> floors,
            List<SpatialBox> boxes,IReadOnlyList<TraversalLink> links)
        {
            var result=new List<VerticalFurniture>();
            foreach(var floor in floors)
            {
                var routes=links.Where(l=>l.From==floor.Surface||l.To==floor.Surface).ToArray();
                int count=0;
                foreach(int side in new[]{0,1,2,3})
                {
                    bool alongX=side<2;
                    float lo=alongX?floor.MinX:floor.MinZ,hi=alongX?floor.MaxX:floor.MaxZ;
                    for(float u=lo+2;u<hi-1.6f&&count<7;u+=4.2f)
                    {
                        var type=Types[(count+floor.Block+floor.Surface)%Types.Length];
                        float sx=alongX?type.width:type.depth,sz=alongX?type.depth:type.width;
                        float x=alongX?u:side==2?floor.MinX+sx/2+.18f:floor.MaxX-sx/2-.18f;
                        float z=alongX?(side==0?floor.MinZ+sz/2+.18f:floor.MaxZ-sz/2-.18f):u;
                        if(x-sx/2<floor.MinX+.05f||x+sx/2>floor.MaxX-.05f||
                           z-sz/2<floor.MinZ+.05f||z+sz/2>floor.MaxZ-.05f)continue;
                        var center=new SpatialPoint(x,z,floor.Floor+type.height/2);
                        var size=new SpatialPoint(sx,sz,type.height);
                        var box=new SpatialBox(center,size);
                        // Clearance around walls, existing furniture and openings.
                        var padded=new SpatialBox(center,new SpatialPoint(sx+.7f,sz+.7f,type.height));
                        bool blocked=false;
                        foreach(var route in routes)
                        {
                            var points=route.PathFrom(route.Entry);
                            for(int i=1;i<points.Length;i++)
                                if(SpatialBlockoutWorld.Segment(points[i-1],points[i],padded,1.3f,2f))
                                {blocked=true;break;}
                            if(blocked)break;
                        }
                        if(blocked)continue;
                        // Keep the entire footprint clear of canonical geometry.
                        if(boxes.Any(b=>Math.Abs(b.Center.X-x)<(b.Size.X+sx)/2+.05f&&
                            Math.Abs(b.Center.Z-z)<(b.Size.Z+sz)/2+.05f&&
                            b.Center.Height+b.Size.Height/2>floor.Floor+.03f&&
                            b.Center.Height-b.Size.Height/2<floor.Floor+type.height))continue;
                        boxes.Add(box);
                        int yaw=side==0?0:side==1?180:side==2?270:90;
                        result.Add(new VerticalFurniture(floor.Surface,type.kind,center,size,yaw));
                        count++;
                    }
                }
            }
            return result;
        }
    }
}

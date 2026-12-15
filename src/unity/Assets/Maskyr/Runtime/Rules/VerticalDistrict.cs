using System;
using System.Collections.Generic;
using System.Linq;

namespace Maskyr.Rules
{
    // Canonical metres, centre and full dimensions; no engine or art dependency.
    public readonly struct SpatialBox
    {
        public readonly SpatialPoint Center,Size;
        public SpatialBox(SpatialPoint center,SpatialPoint size)
        {
            if(!center.Finite||!size.Finite||!(size.X>0&&size.Z>0&&size.Height>0))throw new ArgumentException("Invalid spatial box.");
            Center=center;Size=size;
        }
    }
    public sealed class VerticalDistrict
    {
        public const string Id="hollow-district-v2-study";
        public TraversalMap Map {get;}
        public IReadOnlyList<SpatialBox> Boxes {get;}
        public IReadOnlyList<WalkSurface> Surfaces {get;}
        public IReadOnlyList<TraversalLink> Links {get;}
        private VerticalDistrict(SpatialBounds bounds,List<SpatialBox> boxes,List<WalkSurface> surfaces,List<TraversalLink> links)
        {
            Map=new TraversalMap(Id,bounds,surfaces,links);
            Boxes=boxes.AsReadOnly();Surfaces=surfaces.AsReadOnly();Links=links.AsReadOnly();
        }
        public static VerticalDistrict Create()
        {
            var bounds=new SpatialBounds(-40,40,-30,30,-2,18);
            var boxes=new List<SpatialBox>();
            var surfaces=new List<WalkSurface>{new WalkSurface(1,-39.5f,39.5f,-29.5f,29.5f,0)};
            var links=new List<TraversalLink>();
            void Box(float x,float z,float h,float w,float d,float height)=>boxes.Add(new SpatialBox(new SpatialPoint(x,z,h),new SpatialPoint(w,d,height)));
            Box(0,0,-.2f,80,60,.4f);
            Box(-40,0,9,.4f,60.4f,18);Box(40,0,9,.4f,60.4f,18);
            Box(0,-30,9,80.4f,.4f,18);Box(0,30,9,80.4f,.4f,18);
            for(int i=1;i<=2;i++)
            {
                float c=i==1?-10:10;
                int ground=i*10+1,upper=ground+1,roof=ground+2,key=i*100;
                // Thin perimeter walls with a 2.4m-wide, 2.5m-high door at the front.
                Box(c-4,0,3,.2f,8.2f,6);Box(c+4,0,3,.2f,8.2f,6);
                Box(c,4,3,7.8f,.2f,6);
                Box(c-2.55f,-4,3,2.7f,.2f,6);Box(c+2.55f,-4,3,2.7f,.2f,6);
                Box(c,-4,4.25f,2.4f,.2f,3.5f);
                // Both decks have an open 2.4 x 2.4m shaft. Landing is beside it.
                foreach(float h in new[]{3f,6f})
                {
                    Box(c-2.6f,0,h-.1f,2.8f,8,.2f);Box(c+2.6f,0,h-.1f,2.8f,8,.2f);
                    Box(c,-2.6f,h-.1f,2.4f,2.8f,.2f);Box(c,2.6f,h-.1f,2.4f,2.8f,.2f);
                }
                foreach(var pair in new[]{(ground,0f),(upper,3f),(roof,6f)})
                    surfaces.Add(new WalkSurface(pair.Item1,c-3.5f,c+3.5f,-3.5f,3.5f,pair.Item2));
                SpatialPoint P(float x,float z,float h)=>new SpatialPoint(c+x,z,h);
                var outside=P(0,-5,0);var inside=P(0,-3,0);
                var climb=P(4.8f,0,0);var roofLanding=P(2,0,6);var upperLanding=P(2,0,3);var bottom=P(0,0,0);
                links.Add(new TraversalLink(key+1,1,ground,TraversalKind.Door,outside,inside,30));
                links.Add(new TraversalLink(key+2,ground,1,TraversalKind.Door,inside,outside,30));
                links.Add(new TraversalLink(key+3,1,roof,TraversalKind.Climb,climb,roofLanding,120,P(4.8f,0,6)));
                links.Add(new TraversalLink(key+4,roof,1,TraversalKind.Drop,roofLanding,climb,120,P(4.8f,0,6)));
                links.Add(new TraversalLink(key+5,roof,upper,TraversalKind.Hatch,roofLanding,upperLanding,90,P(0,0,6),P(0,0,3)));
                links.Add(new TraversalLink(key+6,upper,roof,TraversalKind.Climb,upperLanding,roofLanding,90,P(0,0,3),P(0,0,6)));
                links.Add(new TraversalLink(key+7,upper,ground,TraversalKind.Hatch,upperLanding,bottom,75,P(0,0,3)));
                links.Add(new TraversalLink(key+8,ground,upper,TraversalKind.Climb,bottom,upperLanding,75,P(0,0,3)));
            }
            return new VerticalDistrict(bounds,boxes,surfaces,links);
        }
    }

    public interface ISpatialArenaWorld:ISpatialTraversalWorld,ISpatialSight
    {
        bool Register(int entity,SpatialPoint position);
        bool TryPlace(int entity,SpatialPoint position);
        void SetVisible(int entity,bool visible);
    }

    // Conservative swept rectangular body reference for deterministic tests and offline probe.
    // Not Chaos, never selected as fallback for an Unreal match.
    public sealed class SpatialBlockoutWorld:ISpatialArenaWorld
    {
        public const float Radius=.4f,Height=2f;
        private readonly VerticalDistrict district;
        private readonly Dictionary<int,SpatialPoint> bodies=new();
        private readonly HashSet<int> hidden=new();
        public SpatialBlockoutWorld(VerticalDistrict district){this.district=district??throw new ArgumentNullException(nameof(district));}
        private static bool Segment(SpatialPoint a,SpatialPoint b,SpatialBox box,float radius,float height)
        {
            // Minkowski expansion in foot coordinates; shrink a tiny epsilon to permit touching support.
            const double epsilon=.0001;
            double lo=0,hi=1;
            bool Axis(double start,double end,double min,double max)
            {
                min+=epsilon;max-=epsilon;
                double d=end-start;
                if(Math.Abs(d)<1e-10)return start>min&&start<max;
                double t=(min-start)/d,u=(max-start)/d;
                if(t>u){double swap=t;t=u;u=swap;}
                lo=Math.Max(lo,t);hi=Math.Min(hi,u);return lo<=hi;
            }
            var c=box.Center;var s=box.Size;
            return Axis(a.X,b.X,c.X-s.X/2-radius,c.X+s.X/2+radius)&&
                Axis(a.Z,b.Z,c.Z-s.Z/2-radius,c.Z+s.Z/2+radius)&&
                Axis(a.Height,b.Height,c.Height-s.Height/2-height,c.Height+s.Height/2);
        }
        private bool Bounded(SpatialPoint p)=>district.Map.Bounds.Contains(p)&&
            district.Map.Bounds.Contains(new SpatialPoint(p.X-Radius,p.Z-Radius,p.Height))&&
            district.Map.Bounds.Contains(new SpatialPoint(p.X+Radius,p.Z+Radius,p.Height+Height));
        private static SpatialBox Body(SpatialPoint p)=>new SpatialBox(new SpatialPoint(p.X,p.Z,p.Height+Height/2),new SpatialPoint(Radius*2,Radius*2,Height));
        private bool Clear(int id,SpatialPoint from,SpatialPoint to)
        {
            if(!Bounded(from)||!Bounded(to))return false;
            foreach(var box in district.Boxes)if(Segment(from,to,box,Radius,Height))return false;
            foreach(var other in bodies)if(other.Key!=id&&!hidden.Contains(other.Key)&&Segment(from,to,Body(other.Value),Radius,Height))return false;
            return true;
        }
        public bool Register(int entity,SpatialPoint position)
        {
            if(entity<=0||bodies.Count>=308||bodies.ContainsKey(entity)||!HasSupport(entity,position)||!Clear(entity,position,position))return false;
            bodies.Add(entity,position);return true;
        }
        public bool TryPlace(int entity,SpatialPoint position)
        {
            if(!bodies.ContainsKey(entity)||!HasSupport(entity,position)||!Clear(entity,position,position))return false;
            bodies[entity]=position;return true;
        }
        public bool TrySweep(int entity,SpatialPoint from,SpatialPoint to)
        {
            if(!bodies.TryGetValue(entity,out var actual)||!actual.Equals(from)||hidden.Contains(entity)||!Clear(entity,from,to))return false;
            bodies[entity]=to;return true;
        }
        public bool HasSupport(int entity,SpatialPoint point)
        {
            if(!Bounded(point))return false;
            foreach(var box in district.Boxes)
            {
                var c=box.Center;var s=box.Size;
                if(Math.Abs(point.Height-(c.Height+s.Height/2))<.001f&&
                   Math.Abs(point.X-c.X)+Radius<=s.X/2+.001f&&Math.Abs(point.Z-c.Z)+Radius<=s.Z/2+.001f)return true;
            }
            return false;
        }
        public void SetVisible(int entity,bool visible)
        {
            if(!bodies.ContainsKey(entity))throw new ArgumentException("Unknown body.");
            if(visible)hidden.Remove(entity);else hidden.Add(entity);
        }
        public bool ClearLine(int actor,int candidate,SpatialPoint from,SpatialPoint to)
        {
            if(!bodies.ContainsKey(actor)||!bodies.ContainsKey(candidate)||hidden.Contains(actor)||hidden.Contains(candidate)||
               !district.Map.Bounds.Contains(from)||!district.Map.Bounds.Contains(to))return false;
            foreach(var box in district.Boxes)if(Segment(from,to,box,0,0))return false;
            foreach(var other in bodies)if(other.Key!=actor&&other.Key!=candidate&&!hidden.Contains(other.Key)&&
                Segment(from,to,Body(other.Value),0,0))return false;
            return true;
        }
    }
}

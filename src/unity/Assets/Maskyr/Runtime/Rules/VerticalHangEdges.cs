using System;
using System.Collections.Generic;
using System.Linq;

namespace Maskyr.Rules
{
    // A straight top edge a body can hang from and move along. A and B lie on the
    // edge itself; Outward is the horizontal axis that points into open air.
    public readonly struct HangEdge
    {
        // How far the feet hang below the edge and stand out from its face.
        public const float Drop=1.95f,Out=.5f;
        // Depths tried, inward from the edge, for the floor the body pulls itself onto.
        internal static readonly float[] Depths={.45f,.6f,.75f,.9f,1.05f};
        // The floor to pull up onto, or zero for a hold that only takes the hands.
        public readonly int Id,Surface;
        public readonly SpatialPoint A,B;
        public readonly float OutwardX,OutwardZ;
        // False under a thin balcony slab, where the feet have nothing to brace on.
        public readonly bool Wall;
        public HangEdge(int id,int surface,SpatialPoint a,SpatialPoint b,float outwardX,float outwardZ,bool wall)
        {
            if(id<=0||surface<0||!a.Finite||!b.Finite||a.Height!=b.Height||!(a.Distance(b)>.05f)||
               Math.Abs(Math.Abs(outwardX)+Math.Abs(outwardZ)-1)>.001f||
               Math.Abs((b.X-a.X)*outwardX+(b.Z-a.Z)*outwardZ)>.001f)throw new ArgumentException("Invalid hang edge.");
            Id=id;Surface=surface;A=a;B=b;OutwardX=outwardX;OutwardZ=outwardZ;Wall=wall;
        }
        public float Length=>A.Distance(B);
        public float DirectionX=>(B.X-A.X)/Length;
        public float DirectionZ=>(B.Z-A.Z)/Length;
        // Distance along the edge of the point nearest to p, without clamping.
        public float Project(SpatialPoint p)=>(p.X-A.X)*DirectionX+(p.Z-A.Z)*DirectionZ;
        // How far p stands out from the face, toward open air.
        public float OutFrom(SpatialPoint p)=>(p.X-A.X)*OutwardX+(p.Z-A.Z)*OutwardZ;
        public SpatialPoint EdgeAt(float at)=>A.Toward(B,Math.Max(0,Math.Min(1,at/Length)));
        public SpatialPoint HangAt(float at)
        {var p=EdgeAt(at);return new SpatialPoint(p.X+OutwardX*Out,p.Z+OutwardZ*Out,p.Height-Drop);}
        public SpatialPoint TopAt(float at,float depth)
        {var p=EdgeAt(at);return new SpatialPoint(p.X-OutwardX*depth,p.Z-OutwardZ*depth,p.Height);}
    }

    // Edges come from the collision boxes themselves: a top edge with open air
    // outside it, room to hang below and a walkable floor to pull up onto.
    internal static class VerticalHangEdges
    {
        private const float Step=.2f,Inset=.1f,MinimumLength=.4f,MinimumFootHeight=.25f;
        public static HangEdge[] Build(IReadOnlyList<SpatialBox> boxes,BoxIndex index,IReadOnlyList<WalkSurface> surfaces,TraversalMap map)
        {
            // Grouped by rounded position, but every edge keeps the exact box coordinates.
            var found=new Dictionary<(int Surface,int X,int Z,int Line,int Height),
                (float Line,float Height,SortedDictionary<int,(float At,bool Wall)> Samples)>();
            var near=new List<SpatialBox>();
            var sides=new[]{(X:1,Z:0),(X:-1,Z:0),(X:0,Z:1),(X:0,Z:-1)};
            foreach(var box in boxes)
            {
                var c=box.Center;var s=box.Size;float top=c.Height+s.Height/2;
                if(top-HangEdge.Drop<MinimumFootHeight||top+SpatialBlockoutWorld.Height>map.Bounds.MaxHeight)continue;
                // Most boxes carry no floor at their top: nothing to pull up onto.
                var floors=surfaces.Where(f=>Math.Abs(f.Height-top)<=.001f&&
                    f.MaxX>=c.X-s.X/2-1.2f&&f.MinX<=c.X+s.X/2+1.2f&&f.MaxZ>=c.Z-s.Z/2-1.2f&&f.MinZ<=c.Z+s.Z/2+1.2f).ToArray();
                if(floors.Length==0)continue;
                // Only the boxes around this one can block an edge of it.
                near.Clear();
                foreach(var other in index.Around(c.X-s.X/2-2,c.X+s.X/2+2,c.Z-s.Z/2-2,c.Z+s.Z/2+2))
                {
                    var o=other.Center;var size=other.Size;
                    if(o.Height+size.Height/2>top-HangEdge.Drop-.1f&&o.Height-size.Height/2<top+SpatialBlockoutWorld.Height+.1f)
                        near.Add(other);
                }
                foreach(var side in sides)
                {
                    bool alongZ=side.X!=0;
                    float line=alongZ?c.X+side.X*s.X/2:c.Z+side.Z*s.Z/2;
                    float from=(alongZ?c.Z-s.Z/2:c.X-s.X/2)+Inset,to=(alongZ?c.Z+s.Z/2:c.X+s.X/2)-Inset;
                    if(to<from)continue;
                    for(int i=0;;i++)
                    {
                        float at=Math.Min(to,from+i*Step);
                        var edge=alongZ?new SpatialPoint(line,at,top):new SpatialPoint(at,line,top);
                        int surface=FloorBehind(near,floors,map,edge,side.X,side.Z);
                        if(surface>0)
                        {
                            var key=(surface,side.X,side.Z,(int)Math.Round(line*100),(int)Math.Round(top*100));
                            if(!found.TryGetValue(key,out var run))found.Add(key,run=(line,top,new SortedDictionary<int,(float,bool)>()));
                            run.Samples[(int)Math.Round(at*1000)]=(at,Inside(near,edge.X-side.X*.1f,edge.Z-side.Z*.1f,top-1.2f));
                        }
                        if(at>=to)break;
                    }
                }
            }
            var result=new List<HangEdge>();
            foreach(var group in found.OrderBy(g=>g.Key.Height).ThenBy(g=>g.Key.Line).ThenBy(g=>g.Key.X).ThenBy(g=>g.Key.Z).ThenBy(g=>g.Key.Surface))
            {
                var key=group.Key;var (line,height,samples)=group.Value;
                var run=new List<(float At,bool Wall)>();
                void Close()
                {
                    if(run.Count>1&&run[run.Count-1].At-run[0].At>=MinimumLength-.001f)
                    {
                        SpatialPoint Point(float along)=>key.X!=0?new SpatialPoint(line,along,height):new SpatialPoint(along,line,height);
                        result.Add(new HangEdge(result.Count+1,key.Surface,Point(run[0].At),Point(run[run.Count-1].At),
                            key.X,key.Z,run.Count(p=>p.Wall)*2>run.Count));
                    }
                    run.Clear();
                }
                foreach(var sample in samples.Values)
                {
                    if(run.Count>0&&sample.At-run[run.Count-1].At>Step+.051f)Close();
                    run.Add(sample);
                }
                Close();
            }
            return result.ToArray();
        }
        private static bool Inside(List<SpatialBox> boxes,float x,float z,float height)
        {
            foreach(var box in boxes)
            {
                var c=box.Center;var s=box.Size;
                if(Math.Abs(x-c.X)<s.X/2-.001f&&Math.Abs(z-c.Z)<s.Z/2-.001f&&Math.Abs(height-c.Height)<s.Height/2-.001f)return true;
            }
            return false;
        }
        private static bool Clear(List<SpatialBox> boxes,TraversalMap map,SpatialPoint from,SpatialPoint to)
        {
            foreach(var box in boxes)
                if(SpatialBlockoutWorld.Segment(from,to,box,SpatialBlockoutWorld.Radius,SpatialBlockoutWorld.Height))return false;
            return !map.StairBlocks(from,to);
        }
        // The walk surface a body pulls itself onto from this point of an edge, or zero.
        private static int FloorBehind(List<SpatialBox> near,WalkSurface[] floors,TraversalMap map,SpatialPoint edge,int nx,int nz)
        {
            // A wall standing on the edge, or a neighbouring slab, means this is no edge.
            if(Inside(near,edge.X-nx*.05f,edge.Z-nz*.05f,edge.Height+.05f)||
               Inside(near,edge.X+nx*.05f,edge.Z+nz*.05f,edge.Height-.05f))return 0;
            var hang=new SpatialPoint(edge.X+nx*HangEdge.Out,edge.Z+nz*HangEdge.Out,edge.Height-HangEdge.Drop);
            var up=new SpatialPoint(hang.X,hang.Z,edge.Height);
            // Feet level with a stair tread or just under it would hang inside the flight.
            var sunk=new SpatialPoint(hang.X,hang.Z,hang.Height-.2f);
            if(!map.Bounds.Contains(hang)||!Clear(near,map,hang,up)||map.StairBlocks(hang,sunk))return 0;
            foreach(float depth in HangEdge.Depths)
            {
                var top=new SpatialPoint(edge.X-nx*depth,edge.Z-nz*depth,edge.Height);
                int surface=0;
                foreach(var s in floors)if(s.Contains(top)){surface=s.Id;break;}
                if(surface>0&&SpatialBlockoutWorld.SupportsFootprint(near,top)&&Clear(near,map,up,top))return surface;
            }
            return 0;
        }
    }
}

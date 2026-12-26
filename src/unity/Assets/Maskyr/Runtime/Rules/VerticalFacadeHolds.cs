using System;
using System.Collections.Generic;
using System.Linq;

namespace Maskyr.Rules
{
    // Holds on the outside of the piazza's houses (#342): the moulding over the portals and
    // the courses under and over the windows of every upper floor, up to the rim of the roof. Hands
    // only: there is no floor to pull up onto, so a body goes from one to the next.
    internal static class VerticalFacadeHolds
    {
        private const float Step=.2f,Inset=.15f,MinimumLength=.6f,GroundCourse=3f,RoofMargin=.45f;
        public const float SillCourse=.65f,HoodCourse=3f;

        public static IEnumerable<float> Levels(AtlasBuilding b)
        {
            float roof=PiazzaBuilder.Height(b,b.Floors.Length);
            var levels=new List<float>{GroundCourse};
            for(int f=1;f<b.Floors.Length;f++)
            {
                float floor=PiazzaBuilder.Height(b,f);
                levels.Add(floor+SillCourse);levels.Add(floor+HoodCourse);
            }
            return levels.Where(h=>h<=roof-RoofMargin);
        }

        // Marks the fixed routes that start under a hold, which free hands leave alone.
        public static void Claim(IEnumerable<TraversalLink> links,IReadOnlyList<HangEdge> holds)
        {
            foreach(var link in links)
            {
                if(link.Kind!=TraversalKind.Climb||link.IsStair||link.Outward==(0f,0f))continue;
                foreach(var hold in holds)
                {
                    float rise=hold.A.Height-link.Entry.Height,along=hold.Project(link.Entry);
                    if(hold.OutwardX!=link.Outward.X||hold.OutwardZ!=link.Outward.Z||rise<2||rise>3.6f||
                       Math.Abs(hold.OutFrom(link.Entry)-.55f)>.2f||along<-1||along>hold.Length+1)continue;
                    link.HasHolds=true;break;
                }
            }
        }

        public static HangEdge[] Build(VerticalDistrict district,int firstId)
        {
            var result=new List<HangEdge>();
            for(int i=0;i<PiazzaAtlas.Buildings.Length;i++)
            {
                var mass=district.Buildings[i];
                foreach(var (nx,nz,line,from,to) in new[]{(0f,1f,mass.MaxZ,mass.MinX,mass.MaxX),(0f,-1f,mass.MinZ,mass.MinX,mass.MaxX),
                    (-1f,0f,mass.MinX,mass.MinZ,mass.MaxZ),(1f,0f,mass.MaxX,mass.MinZ,mass.MaxZ)})
                    foreach(float height in Levels(PiazzaAtlas.Buildings[i]))
                    {
                        SpatialPoint Point(float along)=>nx!=0?new SpatialPoint(line,along,height):new SpatialPoint(along,line,height);
                        float start=float.NaN,end=0;
                        void Close()
                        {
                            if(end-start>=MinimumLength)result.Add(new HangEdge(firstId+result.Count,0,Point(start),Point(end),nx,nz,true));
                            start=float.NaN;
                        }
                        for(float at=from+Inset;at<=to-Inset+.001f;at+=Step)
                        {
                            if(Holds(district,Point(at),nx,nz)){if(float.IsNaN(start))start=at;end=at;}
                            else if(!float.IsNaN(start))Close();
                        }
                        if(!float.IsNaN(start))Close();
                    }
            }
            return result.ToArray();
        }

        // Masonry under the fingers, and room for the body hanging below them.
        private static bool Holds(VerticalDistrict district,SpatialPoint edge,float nx,float nz)
        {
            // Just under the fingers: the course over the windows sits on their lintels.
            float x=edge.X-nx*.05f,z=edge.Z-nz*.05f,under=edge.Height-.05f;
            bool masonry=false;
            foreach(var box in district.Index.Around(x-.1f,x+.1f,z-.1f,z+.1f))
            {
                var c=box.Center;var s=box.Size;
                if(Math.Abs(x-c.X)<s.X/2&&Math.Abs(z-c.Z)<s.Z/2&&Math.Abs(under-c.Height)<s.Height/2){masonry=true;break;}
            }
            var hang=new SpatialPoint(edge.X+nx*HangEdge.Out,edge.Z+nz*HangEdge.Out,edge.Height-HangEdge.Drop);
            return masonry&&district.ClearForBody(hang,hang);
        }
    }
}

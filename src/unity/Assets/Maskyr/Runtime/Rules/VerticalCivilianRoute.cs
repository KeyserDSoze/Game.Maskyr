using System;
using System.Linq;
#nullable enable
namespace Maskyr.Rules
{
    // Bounded authored civilian circuits. Uses the identical traversal body and
    // physical queries as player movement; no direct position or surface assignment.
    public sealed class VerticalCivilianRoute
    {
        private readonly VerticalDistrict district;
        private readonly SpatialPoint origin,patrol;
        private readonly int[] links;
        private readonly bool stationary;
        private readonly VerticalResidentRoutine? resident;
        private int index,wait,blocked;
        private bool returning;
        public SpatialPoint? Attention=>resident?.Attention;
        public VerticalCivilianRoute(VerticalDistrict district,SpatialPoint origin,int ordinal,bool stationary=false,
            VerticalTrade trade=VerticalTrade.None)
        {
            this.district=district;this.origin=origin;this.stationary=stationary;
            if(district.Rooms.Count>0&&!stationary)resident=new VerticalResidentRoutine(district,origin,ordinal,trade);
            // Keep most civilians on the street; two perform the complete house circuit.
            int house=origin.X<0?100:200;
            links=ordinal%12==0?new[]{house+1,house+8,house+6,house+5,house+7,house+2}:Array.Empty<int>();
            patrol=new SpatialPoint(origin.X,Math.Max(district.Map.Bounds.MinZ+4,origin.Z-1.3f),origin.Height);
        }
        public void Reset(){index=wait=blocked=0;returning=false;resident?.Reset();}
        public void Interrupt(TraversalBody body)=>resident?.Interrupt(body);
        public void Step(TraversalBody body,System.Collections.Generic.IReadOnlyList<SocialNeighbor>? neighbors=null)
        {
            if(resident!=null){resident.Step(body,neighbors);return;}
            if(body.State==TraversalState.Interrupted){body.TryRecoverFall();return;}
            if(body.State!=TraversalState.Grounded){body.Step();return;}
            if(stationary)return;
            if(wait>0){wait--;return;}
            SpatialPoint goal;
            TraversalLink? link=null;
            if(links.Length==0)goal=returning?origin:patrol;
            else if(index>=links.Length)goal=origin;
            else
            {
                link=district.Links.First(l=>l.Id==links[index]);
                if(body.SurfaceId!=link.From)
                {
                    // After a fall, find the next authored exit on the actual support;
                    // never pretend the missed transition succeeded.
                    int next=Array.FindIndex(links,id=>district.Links.Any(l=>l.Id==id&&l.From==body.SurfaceId));
                    if(next<0){wait=30;return;}index=next;link=district.Links.First(l=>l.Id==links[index]);
                }
                goal=link.Entry;
            }
            float distance=body.Position.Distance(goal);
            if(distance<=.1f)
            {
                if(link!=null)
                {
                    if(body.TryStart(link.Id)){index++;blocked=0;return;}
                }
                else{if(links.Length==0)returning=!returning;else index=0;wait=45;blocked=0;return;}
            }
            float dx=goal.X-body.Position.X,dz=goal.Z-body.Position.Z;
            float length=(float)Math.Sqrt(dx*dx+dz*dz);
            if(length>.00001f)
            {
                float scale=Math.Min(1,length/(TraversalBody.WalkSpeed/AuthoritativeArena.TickRate))/length;
                if(body.TryWalk(dx*scale,dz*scale,false)){blocked=0;return;}
            }
            // Congestion never causes a teleport, forced overlap or unbounded retry loop.
            if(++blocked>=15){blocked=0;wait=20;}
        }
    }
}

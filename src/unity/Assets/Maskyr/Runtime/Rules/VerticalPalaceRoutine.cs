using System;
using System.Linq;

namespace Maskyr.Rules
{
    // A household member walks their rounds on one floor with the same navigation as
    // visitors. A guard has no rounds: he keeps the street door and receives requests.
    internal sealed class VerticalPalaceRoutine
    {
        private readonly VerticalDistrict district;
        private readonly VerticalRounds rounds;
        private int stop,wait,waypoint,retry;
        private SpatialPoint[] path=Array.Empty<SpatialPoint>();
        private SpatialPoint goal;
        private int surface;
        public VerticalPalaceRoutine(VerticalDistrict district,VerticalPalace home,bool noble)
            :this(district,noble?district.Roster.Rounds.Single(r=>r.Ordinal==home.NobleOrdinal):
                new VerticalRounds(home.StewardOrdinal,0,new SpatialPoint(home.Post.X,16,0))){}
        public VerticalPalaceRoutine(VerticalDistrict district,VerticalRounds rounds)
        {this.district=district;this.rounds=rounds;Reset();}
        public void Reset(){stop=wait=waypoint=retry=surface=0;path=Array.Empty<SpatialPoint>();}
        private bool Move(TraversalBody body,SpatialPoint target)
        {
            if(body.Position.Distance(target)<=.10f)return true;
            if(surface!=body.SurfaceId||!goal.Equals(target))
            {
                surface=body.SurfaceId;goal=target;waypoint=retry=0;
                path=surface==1?VerticalGroundGrid.For(district).Path(body.Position,target):
                    VerticalFloorGrid.For(district,surface).Path(body.Position,target);
            }
            if(path.Length==0){surface=0;return false;}
            // Reach each corner before turning so furniture is never clipped.
            while(waypoint<path.Length-1&&body.Position.Distance(path[waypoint])<=.01f)waypoint++;
            var next=path[waypoint];
            float dx=next.X-body.Position.X,dz=next.Z-body.Position.Z;
            float length=(float)Math.Sqrt(dx*dx+dz*dz);
            if(length<.00001f){surface=0;return false;}
            float scale=Math.Min(1,length/(TraversalBody.WalkSpeed/AuthoritativeArena.TickRate))/length;
            if(body.TryWalk(dx*scale,dz*scale,false))retry=0;
            else if(++retry>=30){surface=retry=0;wait=30;}
            return false;
        }
        public void Step(TraversalBody body)
        {
            if(body.State==TraversalState.Interrupted){body.TryRecoverFall();return;}
            if(body.State!=TraversalState.Grounded){body.Step();return;}
            if(wait>0){wait--;return;}
            if(rounds.Stops.Length==0)return;
            if(Move(body,rounds.Stops[stop])){stop=(stop+1)%rounds.Stops.Length;surface=0;wait=rounds.Rest;}
        }
        public SpatialPoint Attention(TraversalBody body)=>rounds.Look;
    }
}

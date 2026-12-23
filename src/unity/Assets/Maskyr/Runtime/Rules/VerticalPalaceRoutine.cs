using System;
using System.Linq;

namespace Maskyr.Rules
{
    // The resident walks the piano nobile with the same floor navigation as
    // visitors while the steward guards the street door and receives requests.
    internal sealed class VerticalPalaceRoutine
    {
        private readonly VerticalDistrict district;
        private readonly VerticalPalace home;
        private readonly bool noble;
        private int phase,wait,waypoint,retry;
        private SpatialPoint[] path=Array.Empty<SpatialPoint>();
        private SpatialPoint goal;
        private int surface;
        public VerticalPalaceRoutine(VerticalDistrict district,VerticalPalace home,bool noble)
        {this.district=district;this.home=home;this.noble=noble;Reset();}
        public void Reset(){phase=wait=waypoint=retry=surface=0;path=Array.Empty<SpatialPoint>();}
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
            while(waypoint<path.Length-1&&body.Position.Distance(path[waypoint])<=.10f)waypoint++;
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
            // The guard never leaves the door of his lord's house.
            if(!noble)return;
            var target=new SpatialPoint(home.X+(home.Id==1?(phase==0?-.65f:1.6f):(phase==0?.65f:-1.6f)),26.4f,3);
            if(Move(body,target)){phase=1-phase;surface=0;wait=150+home.Id*30;}
        }
        public SpatialPoint Attention(TraversalBody body)=>noble
            ?new SpatialPoint(home.X,25,3):new SpatialPoint(home.Post.X,16,0);
    }
}

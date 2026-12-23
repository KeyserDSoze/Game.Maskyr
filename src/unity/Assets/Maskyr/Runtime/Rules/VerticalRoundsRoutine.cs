using System;
using System.Linq;

#nullable enable
namespace Maskyr.Rules
{
    // Someone with a place to look after walks their rounds on one floor with the same
    // navigation as visitors, and uses the furniture they stop at. A guard has no rounds:
    // he keeps the street door and receives requests.
    internal sealed class VerticalRoundsRoutine
    {
        private readonly VerticalDistrict district;
        private readonly VerticalRounds rounds;
        private readonly VerticalRoom? room;
        private readonly SpatialPoint[] looks;
        private readonly int delay;
        private int stop,wait,waypoint,retry,failed;
        private SpatialPoint[] path=Array.Empty<SpatialPoint>();
        private SpatialPoint goal,look;
        private int surface;
        public VerticalRoundsRoutine(VerticalDistrict district,VerticalPalace home,bool noble)
            :this(district,noble?district.Roster.Rounds.Single(r=>r.Ordinal==home.NobleOrdinal):
                new VerticalRounds(home.StewardOrdinal,0,new SpatialPoint(home.Post.X,16,0))){}
        public VerticalRoundsRoutine(VerticalDistrict district,VerticalRounds rounds,VerticalRoom? room=null,int delay=0)
        {
            this.district=district;this.rounds=rounds;this.room=room;this.delay=delay;
            looks=rounds.Stops.Select(point=>district.Activities.Where(a=>At(a.Stand,point))
                .Select(a=>new SpatialPoint(a.Stand.X+a.FaceX,a.Stand.Z+a.FaceZ,a.Stand.Height))
                .DefaultIfEmpty(rounds.Look).First()).ToArray();
            Reset();
        }
        private static bool At(SpatialPoint a,SpatialPoint b)=>a.Distance(b)<.05f&&Math.Abs(a.Height-b.Height)<.05f;

        // A servant also tends the furniture near where they start.
        public static VerticalRoundsRoutine Servant(VerticalDistrict district,VerticalRounds rounds,int surface,SpatialPoint start)
        {
            var stops=district.Activities.Where(a=>a.Surface==surface&&a.Stand.Distance(start)<=7)
                .Select(a=>a.Stand).Concat(rounds.Stops).ToArray();
            return new VerticalRoundsRoutine(district,new VerticalRounds(rounds.Ordinal,rounds.Rest,rounds.Look,stops));
        }
        // A shopkeeper goes from the counter to each bench or shelf of the shop and back.
        // Stallholders are in no room and stay behind their counter.
        public static VerticalRoundsRoutine? Shop(VerticalDistrict district,int ordinal,SpatialPoint post,float faceX,float faceZ)
        {
            foreach(var room in district.Rooms)
            {
                if(post.Height>.05f||post.X<room.MinX||post.X>room.MaxX||post.Z<room.MinZ||post.Z>room.MaxZ)continue;
                var grid=VerticalFloorGrid.ForRoom(district,room);
                var stops=district.Activities.Where(a=>a.Surface==1&&a.Stand.Height<.05f&&
                        a.Stand.X>room.MinX&&a.Stand.X<room.MaxX&&a.Stand.Z>room.MinZ&&a.Stand.Z<room.MaxZ&&
                        grid.Path(post,a.Stand).Length>0)
                    .SelectMany(a=>new[]{a.Stand,post}).ToArray();
                if(stops.Length==0)return null;
                return new VerticalRoundsRoutine(district,
                    new VerticalRounds(ordinal,240,new SpatialPoint(post.X+faceX,post.Z+faceZ,0),stops),room,90+ordinal%7*30);
            }
            return null;
        }
        public void Reset(){stop=waypoint=retry=failed=surface=0;wait=delay;look=rounds.Look;path=Array.Empty<SpatialPoint>();}
        private bool Move(TraversalBody body,SpatialPoint target)
        {
            if(body.Position.Distance(target)<=.10f)return true;
            if(surface!=body.SurfaceId||!goal.Equals(target))
            {
                surface=body.SurfaceId;goal=target;waypoint=retry=0;
                path=room is {} shop?VerticalFloorGrid.ForRoom(district,shop).Path(body.Position,target):
                    surface==1?VerticalGroundGrid.For(district).Path(body.Position,target):
                    VerticalFloorGrid.For(district,surface).Path(body.Position,target);
            }
            if(path.Length==0){surface=0;GiveUp();return false;}
            // Reach each corner before turning so furniture is never clipped.
            while(waypoint<path.Length-1&&body.Position.Distance(path[waypoint])<=.01f)waypoint++;
            var next=path[waypoint];
            float dx=next.X-body.Position.X,dz=next.Z-body.Position.Z;
            float length=(float)Math.Sqrt(dx*dx+dz*dz);
            if(length<.00001f){surface=0;return false;}
            float scale=Math.Min(1,length/(TraversalBody.WalkSpeed/AuthoritativeArena.TickRate))/length;
            if(body.TryWalk(dx*scale,dz*scale,false))retry=0;
            else if(++retry>=30){surface=retry=0;wait=30;GiveUp();}
            return false;
        }
        // Somebody is standing there: do something else and come back later.
        private void GiveUp()
        {
            if(++failed<3)return;
            failed=0;stop=(stop+1)%rounds.Stops.Length;
        }
        public void Step(TraversalBody body)
        {
            if(body.State==TraversalState.Interrupted){body.TryRecoverFall();return;}
            if(body.State!=TraversalState.Grounded){body.Step();return;}
            if(wait>0){wait--;return;}
            if(rounds.Stops.Length==0)return;
            if(Move(body,rounds.Stops[stop])){look=looks[stop];stop=(stop+1)%rounds.Stops.Length;surface=failed=0;wait=rounds.Rest;}
        }
        public SpatialPoint Attention(TraversalBody body)=>look;
    }
}

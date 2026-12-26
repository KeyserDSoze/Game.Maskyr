using System;
using System.Collections.Generic;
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
        // In a gathering, how close counts as there once somebody is in the way.
        private readonly float settle;
        private int stop,wait,waypoint,retry,failed;
        private SpatialPoint[] path=Array.Empty<SpatialPoint>();
        private SpatialPoint goal,look;
        private int surface;
        // Held by people twice running, as two meeting in a doorway are.
        public bool Jammed;
        private bool running;
        // Called from far off, as the guards are to their patrol, they run most of the way.
        public bool Hurries;
        // After the doors are locked they come home by one that is not.
        public bool Evening;
        public VerticalRoundsRoutine(VerticalDistrict district,VerticalPalace home,bool noble)
            :this(district,noble?district.Roster.Rounds.Single(r=>r.Ordinal==home.NobleOrdinal):
                new VerticalRounds(home.StewardOrdinal,0,new SpatialPoint(home.Post.X,16,0))){}
        public VerticalRoundsRoutine(VerticalDistrict district,VerticalRounds rounds,VerticalRoom? room=null,int delay=0,float settle=0)
        {
            this.district=district;this.rounds=rounds;this.room=room;this.delay=delay;this.settle=settle;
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
        // Led elsewhere: the way to the next stop is found again from wherever they are.
        public void Interrupt(){surface=waypoint=retry=failed=0;path=Array.Empty<SpatialPoint>();}
        private bool Move(TraversalBody body,SpatialPoint target,IReadOnlyList<SocialNeighbor>? around)
        {
            // A stop on another floor of a piazza house is reached by its stairs.
            if(district.Piazza!=null)
            {
                int wanted=district.SurfaceOf(target);
                if(wanted!=body.SurfaceId){Stairs(body,wanted,around);return false;}
            }
            if(body.Position.Distance(target)<=.10f)return true;
            if(failed>0&&body.Position.Distance(target)<=settle&&Math.Abs(body.Position.Height-target.Height)<.2f)return true;
            Walk(body,target,around);return false;
        }
        // One step, or one running stride, toward a place on the surface underfoot; true once there.
        public bool Reach(TraversalBody body,SpatialPoint target,IReadOnlyList<SocialNeighbor>? around,bool run)
        {
            running=run;
            if(body.Position.Distance(target)<=.10f)return true;
            Walk(body,target,around);return false;
        }
        private void Stairs(TraversalBody body,int wanted,IReadOnlyList<SocialNeighbor>? around)
        {
            var route=VerticalResidentPaths.Find(district,body.SurfaceId,wanted);
            if(route.Length==0||!district.Map.TryLink(route[0],out var link)||link==null){wait=30;failed=2;GiveUp();return;}
            if(body.Position.Distance(link.Entry)>.15f){Walk(body,link.Entry,around);return;}
            // Somebody may be on the flight or at its foot.
            if(!body.TryStart(link.Id)){wait=30;GiveUp();}
        }
        private SpatialPoint[] Route(TraversalBody body,SpatialPoint target,IReadOnlyList<SpatialPoint>? crowd)
        {
            if(room is {} shop)return VerticalFloorGrid.ForRoom(district,shop).Path(body.Position,target,crowd);
            if(body.SurfaceId!=1)return VerticalFloorGrid.For(district,body.SurfaceId).Path(body.Position,target,crowd);
            if(district.Piazza==null)return VerticalGroundGrid.For(district).Path(body.Position,target,crowd);
            int here=House(body.Position),there=House(target);
            if(here==there)
                return here<0?VerticalGroundGrid.For(district).Unstuck(body.Position,target,crowd):
                    VerticalFloorGrid.ForHouse(district,here).Path(body.Position,target,crowd);
            // Out by a door, across the street and in by another.
            if(here>=0)return VerticalFloorGrid.ForHouse(district,here).Path(body.Position,Door(here,target),crowd);
            var door=Door(there,body.Position);
            return body.Position.Distance(door)<VerticalFloorGrid.Doorstep?
                VerticalFloorGrid.ForHouse(district,there).Path(body.Position,target,crowd):
                VerticalGroundGrid.For(district).Unstuck(body.Position,door,crowd);
        }
        private int House(SpatialPoint p)
        {
            for(int i=0;i<district.Buildings.Count;i++)
            {
                var b=district.Buildings[i];
                if(p.X>b.MinX&&p.X<b.MaxX&&p.Z>b.MinZ&&p.Z<b.MaxZ)return i;
            }
            return -1;
        }
        // The pavement before the entrance of a house nearest to a place.
        private SpatialPoint Door(int house,SpatialPoint near)
        {
            var b=district.Buildings[house];
            float cx=(b.MinX+b.MaxX)/2,cz=(b.MinZ+b.MaxZ)/2;
            var ways=district.Piazza!.Openings.Where(o=>o.Building==house&&o.Floor==0&&o.Kind=="entrance").ToArray();
            if(Evening)
            {
                var free=ways.Where(o=>!district.Doors.Any(d=>d.LocksAtNight&&d.Floor<.05f&&Math.Abs(d.X-o.X)<.3f&&Math.Abs(d.Z-o.Z)<.3f)).ToArray();
                if(free.Length>0)ways=free;
            }
            return ways.Select(o=>o.AlongX?new SpatialPoint(o.X,o.Z+Math.Sign(o.Z-cz)*1.2f,0):new SpatialPoint(o.X+Math.Sign(o.X-cx)*1.2f,o.Z,0))
                .OrderBy(p=>p.Distance(near)).First();
        }
        private void Walk(TraversalBody body,SpatialPoint target,IReadOnlyList<SocialNeighbor>? around)
        {
            // A way through a doorway ends before the goal does: plan the next leg from there.
            bool arrived=district.Piazza!=null&&path.Length>0&&waypoint>=path.Length-1&&
                body.Position.Distance(path[path.Length-1])<=.05f;
            if(surface!=body.SurfaceId||!goal.Equals(target)||arrived)
            {
                // Once stuck in the piazza, walk round whoever is standing about.
                var crowd=district.Piazza!=null&&failed>0&&around!=null?around.Where(n=>n.Surface==body.SurfaceId&&n.Position.Distance(body.Position) is >.05f and <8f&&
                    n.Position.Distance(target)>.9f).Select(n=>n.Position).ToList():null;
                surface=body.SurfaceId;goal=target;waypoint=retry=0;
                path=Route(body,target,crowd);
                if(path.Length==0&&crowd!=null)path=Route(body,target,null);
            }
            if(path.Length==0){surface=0;wait=district.Piazza!=null?30:0;GiveUp();return;}
            // Reach each corner before turning so furniture is never clipped.
            while(waypoint<path.Length-1&&body.Position.Distance(path[waypoint])<=.01f)waypoint++;
            var next=path[waypoint];
            float dx=next.X-body.Position.X,dz=next.Z-body.Position.Z;
            float length=(float)Math.Sqrt(dx*dx+dz*dz);
            if(length<.00001f){surface=0;return;}
            bool run=running||Hurries&&body.Position.Distance(target)>12f;
            float pace=run?TraversalBody.RunSpeed:TraversalBody.WalkSpeed;
            float scale=Math.Min(1,length/(pace/AuthoritativeArena.TickRate))/length;
            if(body.TryWalk(dx*scale,dz*scale,run))retry=0;
            else if(++retry>=30){surface=retry=0;wait=30;Jammed=failed>0;GiveUp();}
        }
        // Somebody is standing there: do something else and come back later.
        private void GiveUp()
        {
            if(++failed<3)return;
            failed=0;stop=(stop+1)%rounds.Stops.Length;
        }
        public void Step(TraversalBody body,IReadOnlyList<SocialNeighbor>? around=null)
        {
            if(body.State==TraversalState.Interrupted){body.TryRecoverFall();return;}
            if(body.State!=TraversalState.Grounded){body.Step();return;}
            if(wait>0){wait--;return;}
            if(rounds.Stops.Length==0)return;
            if(Move(body,rounds.Stops[stop],around)){look=looks[stop];stop=(stop+1)%rounds.Stops.Length;surface=failed=0;wait=rounds.Rest;}
        }
        public SpatialPoint Attention(TraversalBody body)=>look;
    }
}

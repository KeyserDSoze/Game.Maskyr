using System;
using System.Collections.Generic;
using System.Linq;

namespace Maskyr.Rules
{
    public enum EdgeMoveKind { Reach, Leap, Shimmy, Pull, Lower, Catch, Return, Out, In }
    // A movement on a wall as anyone watching sees it, so it can be drawn from push to catch.
    public readonly struct EdgeMove
    {
        public readonly EdgeMoveKind Kind;
        public readonly SpatialPoint From,To;
        public readonly int Tick,Ticks;
        public EdgeMove(EdgeMoveKind kind,SpatialPoint from,SpatialPoint to,int tick,int ticks)
        {Kind=kind;From=from;To=to;Tick=tick;Ticks=ticks;}
    }
    // Hanging from edges: climbing down onto one, catching one in the air, moving
    // along it and round its corners, leaping from hold to hold, pulling up and letting go.
    // Every participant follows the same rules through the same world sweeps.
    public sealed partial class TraversalBody
    {
        private const float ShimmySpeed=1.1f,ShimmyRunSpeed=1.8f,CatchMinimumRise=1.2f,CatchMaximumRise=2.45f,
            CatchDistance=.9f,CornerReach=1.7f,LeapLaunch=3.5f;
        private const int CatchHangTicks=6,ClimbDownTicks=18,PullUpTicks=21,WindowTicks=24;
        // Leaping between holds: how far the arms and legs carry, and how fast.
        private const float HopSide=1.6f,HopUp=2.6f,HopDown=2.6f,HopAcross=2.5f,HopAlignment=.75f,HopSpeed=5f,
            HopCornerReach=2.2f,LeapBackReach=3.6f,CatchCarry=.12f;
        private const int HopMinimumTicks=8,HopMaximumTicks=14,ReachUpTicks=10;
        // How long the stick is held before the body goes on by itself.
        private const int ClimbHoldTicks=3,DescendHoldTicks=9,MantleHoldTicks=12;
        private const float ReachUpMinimum=2f,ReachUpMaximum=3.6f,ReachUpDistance=1.1f;
        private int upHeld,downHeld;
        private HangEdge edge;
        private float edgeAt,arrivalAt;
        private SpatialPoint[] edgeMove=Array.Empty<SpatialPoint>();
        private int edgeTick,edgeTicks;
        private bool arrivesOnTop;
        private EdgeMoveKind moveKind;
        // Where the current movement started, to back out if someone steps into the way.
        private HangEdge returnEdge;
        private float returnAt;
        private bool canReturn,returnsToTop;
        private int passed,topSurface;
        // The edge just left cannot be caught again, and a fall only catches lower ones.
        private int skippedEdge;
        private float catchCeiling=float.PositiveInfinity;

        // A body with free hands takes a facade's own holds rather than the fixed route up it.
        public bool Freehand {get;set;}
        // Settled on an edge, rather than moving onto, off or around it.
        public bool Hanging=>State==TraversalState.Hanging&&edgeMove.Length==0;
        public EdgeMove? Moving=>State==TraversalState.Hanging&&edgeMove.Length>1?
            new EdgeMove(moveKind,edgeMove[0],edgeMove[edgeMove.Length-1],edgeTick,edgeTicks):(EdgeMove?)null;
        public HangEdge? Edge=>State==TraversalState.Hanging?edge:(HangEdge?)null;
        public (float X,float Z) EdgeFacing=>State==TraversalState.Hanging?(-edge.OutwardX,-edge.OutwardZ):(0f,0f);

        private static bool ValidInput(float x,float z)=>x>=-1&&x<=1&&z>=-1&&z<=1;
        private static float Magnitude(float x,float z)=>(float)Math.Sqrt(x*x+z*z);
        // The stick as the hanging body feels it: along the hold, and toward the wall, which is up.
        private (float Side,float Up) OnWall(float x,float z)=>
            (x*edge.DirectionX+z*edge.DirectionZ,-(x*edge.OutwardX+z*edge.OutwardZ));
        private void ForgetEdge(){skippedEdge=0;catchCeiling=float.PositiveInfinity;}

        // At the rim of a roof or balcony, heading outward, the body climbs down to hang.
        public bool TryHangDown(float x,float z,float facingX,float facingZ)
        {
            if(State!=TraversalState.Grounded||!ValidInput(x,z)||!world.HasSupport(entity,Position))return false;
            float input=Magnitude(x,z),headingX=facingX,headingZ=facingZ;
            if(input>.2f){headingX=x/input;headingZ=z/input;}
            HangEdge best=default;float bestAt=0,nearest=1.3f;
            foreach(var candidate in map.Edges)
            {
                if(candidate.Surface==0||Math.Abs(candidate.A.Height-Position.Height)>.01f)continue;
                float at=candidate.Project(Position),inward=-candidate.OutFrom(Position);
                if(at<-.2f||at>candidate.Length+.2f||inward<-.1f||inward>nearest||
                   headingX*candidate.OutwardX+headingZ*candidate.OutwardZ<.5f)continue;
                best=candidate;bestAt=Math.Max(0,Math.Min(candidate.Length,at));nearest=inward;
            }
            if(best.Id==0)return false;
            var hang=best.HangAt(bestAt);
            var over=new SpatialPoint(hang.X,hang.Z,Position.Height);
            if(clear!=null&&(!clear(Position,over)||!clear(over,hang)))return false;
            lastSurface=SurfaceId;ForgetEdge();
            MoveOnEdge(EdgeMoveKind.Lower,best,bestAt,ClimbDownTicks,false,over,hang);
            return true;
        }
        // Out of a window: up onto the sill, over it and down to hang from the course below (#343).
        internal bool TryClimbOut(SpatialPoint inside,HangEdge sill,float at,float height)
        {
            if(State!=TraversalState.Grounded||!world.HasSupport(entity,Position))return false;
            var hang=sill.HangAt(at);
            var up=new SpatialPoint(inside.X,inside.Z,height);
            var over=new SpatialPoint(hang.X,hang.Z,height);
            if(clear!=null&&(!clear(Position,inside)||!clear(inside,up)||!clear(up,over)||!clear(over,hang)))return false;
            lastSurface=SurfaceId;ForgetEdge();
            MoveOnEdge(EdgeMoveKind.Out,sill,at,WindowTicks,false,inside,up,over,hang);
            return true;
        }
        // And back in: from the course below up onto the sill and down to the floor of the room.
        internal bool TryClimbIn(SpatialPoint outside,SpatialPoint floor,int surface,float height)
        {
            if(!Hanging||allowSurface!=null&&!allowSurface(lastSurface,surface))return false;
            var up=new SpatialPoint(Position.X,Position.Z,height);
            var before=new SpatialPoint(outside.X,outside.Z,height);
            var over=new SpatialPoint(floor.X,floor.Z,height);
            if(!map.Contains(surface,floor)||!world.HasSupport(entity,floor)||
               clear!=null&&(!clear(Position,up)||!clear(up,before)||!clear(before,over)||!clear(over,floor)))return false;
            MoveOnEdge(EdgeMoveKind.In,edge,edgeAt,WindowTicks,true,up,before,over,floor);
            topSurface=surface;
            return true;
        }
        // Reaching for an edge while jumping or falling toward its wall.
        public bool TryCatchEdge(float x,float z)
        {
            bool falling=State==TraversalState.Interrupted;
            if(!falling&&(State!=TraversalState.Airborne||Plunging||jumpTick<3)||!ValidInput(x,z))return false;
            float input=Magnitude(x,z);
            if(input<.5f)return false;
            HangEdge best=default;float bestAt=0,nearest=CatchDistance;
            foreach(var candidate in map.Edges)
            {
                float rise=candidate.A.Height-Position.Height;
                if(rise<CatchMinimumRise||rise>CatchMaximumRise||candidate.Id==skippedEdge||
                   falling&&candidate.A.Height>catchCeiling||
                   -(x*candidate.OutwardX+z*candidate.OutwardZ)/input<.6f||candidate.OutFrom(Position)<.1f)continue;
                float at=Math.Max(0,Math.Min(candidate.Length,candidate.Project(Position)));
                var hang=candidate.HangAt(at);
                float distance=Magnitude(hang.X-Position.X,hang.Z-Position.Z);
                if(distance>nearest||clear!=null&&!clear(Position,hang))continue;
                best=candidate;bestAt=at;nearest=distance;
            }
            if(best.Id==0)return false;
            // A running catch carries on along the hold before the hands check it.
            float carried=falling?0:jumpVelocityX*best.DirectionX+jumpVelocityZ*best.DirectionZ;
            float onward=Math.Max(0,Math.Min(best.Length,bestAt+carried*CatchCarry));
            var first=best.HangAt(bestAt);var then=best.HangAt(onward);
            if(Math.Abs(onward-bestAt)>.05f&&(clear==null||clear(first,then)))
                MoveOnEdge(EdgeMoveKind.Catch,best,onward,CatchHangTicks+3,false,first,then);
            else MoveOnEdge(EdgeMoveKind.Catch,best,bestAt,CatchHangTicks,false,first);
            return true;
        }
        // One tick on the edge: finish the current movement, or slide with the input.
        public void StepHanging(float x,float z,bool running)
        {
            if(State!=TraversalState.Hanging)return;
            if(edgeMove.Length>0){StepEdgeMove();return;}
            if(!ValidInput(x,z)){upHeld=downHeld=0;return;}
            var (along,up)=OnWall(x,z);
            // Holding toward the wall climbs hold by hold and then over the top; away, down.
            upHeld=up>.7f?upHeld+1:0;downHeld=up<-.7f?downHeld+1:0;
            if(upHeld>=ClimbHoldTicks)
            {
                float input=Magnitude(along,up);
                if(Math.Abs(along)>.35f&&TryReachHold(along/input,up/input)||TryReachHold(0,1)||
                   upHeld>=MantleHoldTicks&&TryClimbUp())return;
            }
            if(downHeld>=DescendHoldTicks&&TryReachHold(0,-1))return;
            // Pushing into the wall or away from it keeps the hands still.
            if(Math.Abs(along)<.25f)return;
            float speed=(running?ShimmyRunSpeed:ShimmySpeed)*speedScale;
            float target=Math.Max(0,Math.Min(edge.Length,edgeAt+along*speed/AuthoritativeArena.TickRate));
            if(Math.Abs(target-edgeAt)<.0001f)
            {
                if(Math.Abs(along)>.7f)TryTurnCorner(Math.Sign(along));
                return;
            }
            var next=edge.HangAt(target);
            if(Sweep(Position,next)){Position=next;edgeAt=target;}
        }
        // From the end of an edge onto the one that carries on from it, at the same height
        // when shuffling along and a leap higher or lower when thrown round.
        private bool TryTurnCorner(int sign,float reach=CornerReach,float rise=0,float speed=ShimmySpeed)
        {
            float travelX=edge.DirectionX*sign,travelZ=edge.DirectionZ*sign;
            var end=edge.HangAt(sign>0?edge.Length:0);
            var corner=new SpatialPoint(end.X+travelX*HangEdge.Out,end.Z+travelZ*HangEdge.Out,end.Height);
            HangEdge best=default;float bestAt=0,nearest=reach;
            SpatialPoint[] route=Array.Empty<SpatialPoint>();
            foreach(var other in map.Edges)
            {
                if(other.Id==edge.Id||Math.Abs(other.A.Height-edge.A.Height)>rise+.01f)continue;
                float turn=other.OutwardX*travelX+other.OutwardZ*travelZ;
                // A leap along the same face is chosen by where the stick points, not as a corner.
                bool outer=turn>.9f,onward=rise<=0&&other.OutwardX*edge.OutwardX+other.OutwardZ*edge.OutwardZ>.9f;
                if(!outer&&turn>-.9f&&!onward)continue;
                foreach(float at in new[]{0f,other.Length})
                {
                    var hang=other.HangAt(at);
                    float dx=hang.X-end.X,dz=hang.Z-end.Z,distance=Magnitude(dx,dz)+Math.Abs(hang.Height-end.Height);
                    if(distance>nearest||onward&&(dx*travelX+dz*travelZ<-.05f||
                       Math.Abs(dx*edge.OutwardX+dz*edge.OutwardZ)>.1f))continue;
                    var points=outer?new[]{corner,hang}:new[]{hang};
                    var from=Position;bool open=true;
                    foreach(var point in points)
                    {
                        if(clear!=null&&!clear(from,point)){open=false;break;}
                        from=point;
                    }
                    if(!open)continue;
                    best=other;bestAt=at;nearest=distance;route=points;
                }
            }
            if(best.Id==0)return false;
            bool thrown=speed>ShimmySpeed;
            MoveOnEdge(thrown?EdgeMoveKind.Leap:EdgeMoveKind.Shimmy,best,bestAt,MoveTicks(route,speed,8,thrown?HopMaximumTicks:int.MaxValue),false,route);
            return true;
        }
        private int MoveTicks(SpatialPoint[] route,float speed,int least,int most)
        {
            float length=Position.Distance(route[0]);
            for(int i=1;i<route.Length;i++)length+=route[i-1].Distance(route[i]);
            return Math.Max(least,Math.Min(most,(int)Math.Ceiling(length/speed*AuthoritativeArena.TickRate)));
        }
        // From the ground, up to the lowest hold overhead on the wall being run or jumped at.
        public bool TryReachUp(float x,float z)
        {
            if(State!=TraversalState.Grounded||!ValidInput(x,z)||!world.HasSupport(entity,Position))return false;
            float input=Magnitude(x,z);
            if(input<.5f)return false;
            HangEdge best=default;float bestAt=0,lowest=float.MaxValue,nearest=float.MaxValue;
            SpatialPoint[] route=Array.Empty<SpatialPoint>();
            foreach(var candidate in map.Edges)
            {
                float rise=candidate.A.Height-Position.Height,away=candidate.OutFrom(Position);
                if(candidate.Surface!=0||rise<ReachUpMinimum||rise>ReachUpMaximum||rise>lowest+.01f||away<.2f||
                   away>HangEdge.Out+ReachUpDistance||-(x*candidate.OutwardX+z*candidate.OutwardZ)/input<.7f)continue;
                float at=Math.Max(0,Math.Min(candidate.Length,candidate.Project(Position)));
                var hang=candidate.HangAt(at);
                float distance=Magnitude(hang.X-Position.X,hang.Z-Position.Z);
                if(distance>ReachUpDistance||rise>lowest-.01f&&distance>=nearest)continue;
                // A spring straight up, then in under the hands.
                var spring=new SpatialPoint(Position.X,Position.Z,hang.Height+.3f);
                var way=clear==null||clear(Position,spring)&&clear(spring,hang)?new[]{spring,hang}:
                    clear(Position,hang)?new[]{hang}:Array.Empty<SpatialPoint>();
                if(way.Length==0)continue;
                best=candidate;bestAt=at;lowest=rise;nearest=distance;route=way;
            }
            if(best.Id==0)return false;
            lastSurface=SurfaceId;ForgetEdge();
            MoveOnEdge(EdgeMoveKind.Reach,best,bestAt,ReachUpTicks,false,route);
            return true;
        }
        // A leap from a hold: to the next one the stick points at, up onto the floor above, or
        // off the wall. With no stick it goes up.
        public bool TryHop(float x,float z)
        {
            if(!Hanging||!ValidInput(x,z))return false;
            var (side,up)=OnWall(x,z);
            float input=Magnitude(side,up);
            if(input<.35f)return TryClimbUp()||TryReachHold(0,1);
            side/=input;up/=input;
            if(up<=-.5f)return TryLeapAcross()||TryLeapFromEdge(x,z);
            if(TryReachHold(side,up))return true;
            if(Math.Abs(side)>.7f&&TryTurnCorner(Math.Sign(side),HopCornerReach,HopUp,HopSpeed))return true;
            // Nothing that way: only a press toward the top pulls the body onto the floor there.
            return up>.7f&&TryClimbUp();
        }
        private static bool Jutting(HangEdge e)=>e.Surface>0&&!e.Wall;
        // The hold on this face of the wall nearest to where the stick points.
        private bool TryReachHold(float side,float up)
        {
            bool sideways=Math.Abs(up)<.35f;
            float tx=edge.DirectionX,tz=edge.DirectionZ,stride=Math.Abs(side)>.3f?Math.Sign(side)*HopSide:0;
            var aim=new SpatialPoint(Position.X+tx*stride,Position.Z+tz*stride,Position.Height);
            HangEdge best=default;float bestAt=0,bestScore=float.MaxValue;
            SpatialPoint[] route=Array.Empty<SpatialPoint>();
            foreach(var other in map.Edges)
            {
                float rise=other.A.Height-edge.A.Height;
                // A balcony reaches well past the wall: onto its edge from below, and back from it.
                float further=HangEdge.Out-other.OutFrom(Position);
                if(rise>HopUp||rise<-HopDown||other.OutwardX*edge.OutwardX+other.OutwardZ*edge.OutwardZ<.9f||
                   further>(Jutting(other)?1.6f:.4f)||further<(Jutting(edge)?-1.6f:-.4f))continue;
                float at=Math.Max(0,Math.Min(other.Length,other.Project(aim)));
                var hang=other.HangAt(at);
                float aside=(hang.X-Position.X)*tx+(hang.Z-Position.Z)*tz,height=hang.Height-Position.Height;
                float length=Magnitude(aside,height);
                if(length<.4f||Math.Abs(aside)>HopAcross)continue;
                float aligned=(aside*side+height*up)/length;
                if(sideways?aside*side<.4f||Math.Abs(height)>.8f:aligned<HopAlignment)continue;
                // Sideways a full stride is wanted; up and down, the closest hold that way.
                float score=sideways?Math.Abs(aside-stride)+Math.Abs(height)*1.5f:length*(2-aligned);
                if(score>=bestScore)continue;
                var way=Arc(hang);
                if(way.Length==0)continue;
                best=other;bestAt=at;bestScore=score;route=way;
            }
            if(best.Id==0)return false;
            MoveOnEdge(EdgeMoveKind.Leap,best,bestAt,MoveTicks(route,HopSpeed,HopMinimumTicks,HopMaximumTicks),false,route);
            return true;
        }
        // Backwards onto a hold on the wall behind, where the way between two houses is narrow.
        private bool TryLeapAcross()
        {
            HangEdge best=default;float bestAt=0,nearest=LeapBackReach;
            SpatialPoint[] route=Array.Empty<SpatialPoint>();
            foreach(var other in map.Edges)
            {
                float rise=other.A.Height-edge.A.Height;
                if(rise>.6f||rise<-1.6f||other.OutwardX*edge.OutwardX+other.OutwardZ*edge.OutwardZ>-.9f)continue;
                float at=Math.Max(0,Math.Min(other.Length,other.Project(Position)));
                var hang=other.HangAt(at);
                float behind=(hang.X-Position.X)*edge.OutwardX+(hang.Z-Position.Z)*edge.OutwardZ;
                float aside=Math.Abs((hang.X-Position.X)*edge.DirectionX+(hang.Z-Position.Z)*edge.DirectionZ);
                if(behind<.3f||behind>=nearest||aside>1.2f)continue;
                var way=Arc(hang);
                if(way.Length==0)continue;
                best=other;bestAt=at;nearest=behind;route=way;
            }
            if(best.Id==0)return false;
            MoveOnEdge(EdgeMoveKind.Leap,best,bestAt,MoveTicks(route,HopSpeed,HopMinimumTicks,HopMaximumTicks+6),false,route);
            return true;
        }
        // Out from the wall and up a little on the way, or straight if only that is open; round a
        // balcony's slab, out before up and down before in.
        private SpatialPoint[] Arc(SpatialPoint to)
        {
            var middle=new SpatialPoint((Position.X+to.X)/2+edge.OutwardX*.2f,(Position.Z+to.Z)/2+edge.OutwardZ*.2f,
                (Position.Height+to.Height)/2+.15f);
            if(clear==null||clear(Position,middle)&&clear(middle,to))return new[]{middle,to};
            if(clear(Position,to))return new[]{to};
            var corner=to.Height>Position.Height?new SpatialPoint(to.X,to.Z,Position.Height):
                new SpatialPoint(Position.X,Position.Z,to.Height);
            return clear(Position,corner)&&clear(corner,to)?new[]{corner,to}:Array.Empty<SpatialPoint>();
        }
        public bool TryClimbUp()
        {
            if(!Hanging||edge.Surface==0||allowSurface!=null&&!allowSurface(lastSurface,edge.Surface))return false;
            var up=new SpatialPoint(Position.X,Position.Z,edge.A.Height);
            foreach(float depth in HangEdge.Depths)
            {
                var top=edge.TopAt(edgeAt,depth);
                if(!map.Contains(edge.Surface,top)||!world.HasSupport(entity,top)||
                   clear!=null&&(!clear(Position,up)||!clear(up,top)))continue;
                MoveOnEdge(EdgeMoveKind.Pull,edge,edgeAt,PullUpTicks,true,up,top);
                return true;
            }
            return false;
        }
        // Jumping while pushing away from the wall throws the body off the edge.
        public bool TryLeapFromEdge(float x,float z)
        {
            if(!Hanging||!ValidInput(x,z))return false;
            float input=Magnitude(x,z);
            if(input<.5f||(x*edge.OutwardX+z*edge.OutwardZ)/input<.5f)return false;
            jump=new JumpArc(Position,x,z,RunSpeed*speedScale,LeapLaunch);jumpTick=0;
            jumpVelocityX=jump.VelocityX;jumpVelocityZ=jump.VelocityZ;
            skippedEdge=edge.Id;catchCeiling=float.PositiveInfinity;
            Halt();State=TraversalState.Airborne;SurfaceId=0;return true;
        }
        private bool TryLetGoOfEdge()
        {
            // Half way through a movement the body can be over the floor it is leaving.
            if(!Hanging)return false;
            skippedEdge=edge.Id;catchCeiling=edge.A.Height-.8f;
            DropFromEdge();return true;
        }
        private void DropFromEdge()
        {
            edgeMove=Array.Empty<SpatialPoint>();State=TraversalState.Interrupted;SurfaceId=0;fallVelocity=0;Halt();
        }
        // Ticks before the hands arrive wherever they are going.
        public int HoldTicksLeft=>State==TraversalState.Hanging&&edgeMove.Length>0?edgeTicks-edgeTick:0;
        private void MoveOnEdge(EdgeMoveKind kind,HangEdge target,float at,int ticks,bool onTop,params SpatialPoint[] points)
        {
            moveKind=kind;upHeld=downHeld=0;
            // A catch starts in mid-air and has nowhere to go back to.
            canReturn=State==TraversalState.Grounded||State==TraversalState.Hanging;
            returnsToTop=State==TraversalState.Grounded;returnEdge=returnsToTop?target:edge;returnAt=edgeAt;
            edgeMove=new[]{Position}.Concat(points).ToArray();edgeTick=passed=0;edgeTicks=ticks;topSurface=target.Surface;
            edge=target;arrivalAt=at;arrivesOnTop=onTop;
            State=TraversalState.Hanging;SurfaceId=0;Halt();
        }
        private void BackOut()
        {
            if(!canReturn){DropFromEdge();return;}
            var way=new List<SpatialPoint>{Position};
            for(int i=passed;i>=0;i--)way.Add(edgeMove[i]);
            edgeMove=way.ToArray();edgeTicks=Math.Max(8,edgeTick);edgeTick=passed=0;canReturn=false;moveKind=EdgeMoveKind.Return;
            edge=returnEdge;arrivalAt=returnAt;arrivesOnTop=returnsToTop;topSurface=lastSurface;
        }
        private void StepEdgeMove()
        {
            var lengths=new float[edgeMove.Length];
            for(int i=1;i<edgeMove.Length;i++)lengths[i]=lengths[i-1]+edgeMove[i-1].Distance(edgeMove[i]);
            float total=lengths[lengths.Length-1];
            static float Ease(float t)=>t*t*(3-2*t);
            float from=total*Ease((float)edgeTick/edgeTicks);
            bool finishing=++edgeTick>=edgeTicks;
            float to=finishing?total:total*Ease((float)edgeTick/edgeTicks);
            // Sweep through every corner of the route that this tick passes.
            for(int i=1;i<edgeMove.Length;i++)
            {
                if(lengths[i]<=from&&!(finishing&&i==edgeMove.Length-1)||lengths[i]==lengths[i-1])continue;
                float reached=Math.Min(to,lengths[i]);
                var next=reached>=lengths[i]?edgeMove[i]:
                    edgeMove[i-1].Toward(edgeMove[i],(reached-lengths[i-1])/(lengths[i]-lengths[i-1]));
                if(!next.Equals(Position))
                {
                    if(!map.Bounds.Contains(next)||!Sweep(Position,next)){BackOut();return;}
                    Position=next;
                }
                if(reached>=lengths[i])passed=i;
                if(reached>=to)break;
            }
            if(!finishing)return;
            edgeMove=Array.Empty<SpatialPoint>();
            if(!arrivesOnTop){edgeAt=arrivalAt;return;}
            if(!map.Contains(topSurface,Position)||!world.HasSupport(entity,Position)){DropFromEdge();return;}
            SurfaceId=lastSurface=topSurface;State=TraversalState.Grounded;Arrive(-edge.OutwardX,-edge.OutwardZ);ForgetEdge();
        }
    }
}

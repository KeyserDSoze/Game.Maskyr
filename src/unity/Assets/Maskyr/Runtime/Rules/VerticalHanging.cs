using System;
using System.Collections.Generic;
using System.Linq;

namespace Maskyr.Rules
{
    // Hanging from edges: climbing down onto one, catching one in the air, moving
    // along it and round its corners, pulling up, letting go and leaping away.
    // Every participant follows the same rules through the same world sweeps.
    public sealed partial class TraversalBody
    {
        private const float ShimmySpeed=1.1f,ShimmyRunSpeed=1.8f,CatchMinimumRise=1.2f,CatchMaximumRise=2.45f,
            CatchDistance=.9f,CornerReach=1.7f,LeapLaunch=3.5f;
        private const int CatchHangTicks=6,ClimbDownTicks=18,PullUpTicks=21;
        private HangEdge edge;
        private float edgeAt,arrivalAt;
        private SpatialPoint[] edgeMove=Array.Empty<SpatialPoint>();
        private int edgeTick,edgeTicks;
        private bool arrivesOnTop;
        // Where the current movement started, to back out if someone steps into the way.
        private HangEdge returnEdge;
        private float returnAt;
        private bool canReturn,returnsToTop;
        private int passed,topSurface;
        // The edge just left cannot be caught again, and a fall only catches lower ones.
        private int skippedEdge;
        private float catchCeiling=float.PositiveInfinity;

        // Settled on an edge, rather than moving onto, off or around it.
        public bool Hanging=>State==TraversalState.Hanging&&edgeMove.Length==0;
        public HangEdge? Edge=>State==TraversalState.Hanging?edge:(HangEdge?)null;
        public (float X,float Z) EdgeFacing=>State==TraversalState.Hanging?(-edge.OutwardX,-edge.OutwardZ):(0f,0f);

        private static bool ValidInput(float x,float z)=>x>=-1&&x<=1&&z>=-1&&z<=1;
        private static float Magnitude(float x,float z)=>(float)Math.Sqrt(x*x+z*z);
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
                if(Math.Abs(candidate.A.Height-Position.Height)>.01f)continue;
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
            MoveOnEdge(best,bestAt,ClimbDownTicks,false,over,hang);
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
            MoveOnEdge(best,bestAt,CatchHangTicks,false,best.HangAt(bestAt));
            return true;
        }
        // One tick on the edge: finish the current movement, or slide with the input.
        public void StepHanging(float x,float z,bool running)
        {
            if(State!=TraversalState.Hanging)return;
            if(edgeMove.Length>0){StepEdgeMove();return;}
            if(!ValidInput(x,z))return;
            float along=x*edge.DirectionX+z*edge.DirectionZ;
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
        // From the end of an edge onto the one that carries on from it at the same height.
        private void TryTurnCorner(int sign)
        {
            float travelX=edge.DirectionX*sign,travelZ=edge.DirectionZ*sign;
            var end=edge.HangAt(sign>0?edge.Length:0);
            var corner=new SpatialPoint(end.X+travelX*HangEdge.Out,end.Z+travelZ*HangEdge.Out,end.Height);
            HangEdge best=default;float bestAt=0,nearest=CornerReach;
            SpatialPoint[] route=Array.Empty<SpatialPoint>();
            foreach(var other in map.Edges)
            {
                if(other.Id==edge.Id||Math.Abs(other.A.Height-edge.A.Height)>.01f)continue;
                float turn=other.OutwardX*travelX+other.OutwardZ*travelZ;
                bool outer=turn>.9f,onward=other.OutwardX*edge.OutwardX+other.OutwardZ*edge.OutwardZ>.9f;
                if(!outer&&turn>-.9f&&!onward)continue;
                foreach(float at in new[]{0f,other.Length})
                {
                    var hang=other.HangAt(at);
                    float dx=hang.X-end.X,dz=hang.Z-end.Z,distance=Magnitude(dx,dz);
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
            if(best.Id==0)return;
            float length=Position.Distance(route[0]);
            for(int i=1;i<route.Length;i++)length+=route[i-1].Distance(route[i]);
            MoveOnEdge(best,bestAt,Math.Max(8,(int)Math.Ceiling(length/ShimmySpeed*AuthoritativeArena.TickRate)),false,route);
        }
        public bool TryClimbUp()
        {
            if(!Hanging||allowSurface!=null&&!allowSurface(lastSurface,edge.Surface))return false;
            var up=new SpatialPoint(Position.X,Position.Z,edge.A.Height);
            foreach(float depth in HangEdge.Depths)
            {
                var top=edge.TopAt(edgeAt,depth);
                if(!map.Contains(edge.Surface,top)||!world.HasSupport(entity,top)||
                   clear!=null&&(!clear(Position,up)||!clear(up,top)))continue;
                MoveOnEdge(edge,edgeAt,PullUpTicks,true,up,top);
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
        private void MoveOnEdge(HangEdge target,float at,int ticks,bool onTop,params SpatialPoint[] points)
        {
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
            edgeMove=way.ToArray();edgeTicks=Math.Max(8,edgeTick);edgeTick=passed=0;canReturn=false;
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

using System;

namespace Maskyr.Rules
{
    // A committed drop onto a spot below: a short hop off the edge, then a fall
    // along an arc that every tick sweeps through the world like any other movement.
    public sealed partial class TraversalBody
    {
        public const float PlungeMinimumDrop=1.8f;
        private SpatialPoint plungeFrom,plungeTo;
        private float plungeHop;
        private int plungeTick,plungeTicks,plungeSurface;
        public bool Plunging=>State==TraversalState.Airborne&&plungeTicks>0;
        public static int PlungeTicks(SpatialPoint from,SpatialPoint to)=>
            (int)Math.Ceiling(Math.Max(.5f,Math.Min(1.2f,.35f+.07f*(from.Height-to.Height)))*AuthoritativeArena.TickRate);
        private static SpatialPoint PlungeAt(SpatialPoint from,SpatialPoint to,float hop,float t)
        {
            // Carry out past the edge early, then fall faster and faster.
            float across=1-(1-t)*(1-t);
            return new SpatialPoint(from.X+(to.X-from.X)*across,from.Z+(to.Z-from.Z)*across,
                from.Height+hop*4*t*(1-t)+(to.Height-from.Height)*t*t);
        }
        public bool TryPlunge(SpatialPoint landing,int surface)
        {
            if(State!=TraversalState.Grounded&&State!=TraversalState.Airborne&&!Hanging||Plunging||
               !(Position.Height-landing.Height>=PlungeMinimumDrop)||!map.Contains(surface,landing)||
               !world.HasSupport(entity,landing))return false;
            int origin=State==TraversalState.Grounded?SurfaceId:lastSurface;
            if(allowSurface!=null&&!allowSurface(origin,surface))return false;
            int ticks=PlungeTicks(Position,landing);
            foreach(float hop in new[]{.8f,1.4f})
            {
                bool open=true;var previous=Position;
                for(int i=1;i<=ticks&&open;i++)
                {
                    var next=i==ticks?landing:PlungeAt(Position,landing,hop,(float)i/ticks);
                    open=map.Bounds.Contains(next)&&!map.StairBlocks(previous,next)&&
                        (clear==null||clear(previous,next))&&(allowMove==null||allowMove(previous,next));
                    previous=next;
                }
                if(!open)continue;
                edgeMove=Array.Empty<SpatialPoint>();walkingStair=false;stairLink=null;lastSurface=origin;Halt();
                plungeFrom=Position;plungeTo=landing;plungeHop=hop;plungeTick=0;plungeTicks=ticks;plungeSurface=surface;
                State=TraversalState.Airborne;SurfaceId=0;return true;
            }
            return false;
        }
        private void StepPlunge()
        {
            bool landing=++plungeTick>=plungeTicks;
            var next=landing?plungeTo:PlungeAt(plungeFrom,plungeTo,plungeHop,(float)plungeTick/plungeTicks);
            if(!Sweep(Position,next)){EndPlunge(TraversalState.Interrupted);return;}
            Position=next;
            if(!landing)return;
            if(!map.Contains(plungeSurface,Position)||!world.HasSupport(entity,Position))
            {EndPlunge(TraversalState.Interrupted);return;}
            SurfaceId=lastSurface=plungeSurface;EndPlunge(TraversalState.Grounded);ForgetEdge();
        }
        private void EndPlunge(TraversalState state)
        {
            plungeTicks=0;State=state;fallVelocity=0;
            if(state!=TraversalState.Grounded)SurfaceId=0;
        }
    }
}

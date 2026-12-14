using System;

namespace Maskyr.Rules
{
    // Private deterministic civilian routine. Only resulting position, facing and speed are published.
    public sealed class CrowdRoutine
    {
        private readonly Random random;
        private readonly Random routeRandom;
        public float Pace {get;}
        public int DestinationIndex {get;private set;}=-1;
        public CrowdRoutine(int matchSeed,int ordinal)
        {
            random=new Random(unchecked(matchSeed*397^ordinal*7919));
            routeRandom=new Random(unchecked(matchSeed*104729^ordinal*48611^0x35ac1));
            Pace=.36f+(float)random.NextDouble()*.22f;
        }
        public ArenaPoint NextWaypoint(CrowdNavigationGrid grid,ArenaPoint point,ArenaPoint previous)
        {
            if(DestinationIndex<0||grid.DistanceToLandmark(point,DestinationIndex)<=0)
            {
                // Pick only reachable destinations different from the current cell.
                var candidates=new int[grid.LandmarkCount];int count=0;
                for(int i=0;i<grid.LandmarkCount;i++)
                    if(grid.DistanceToLandmark(point,i)>0)candidates[count++]=i;
                DestinationIndex=count==0?-1:candidates[routeRandom.Next(count)];
            }
            return DestinationIndex<0?grid.Next(point,previous,routeRandom):
                grid.NextToward(point,DestinationIndex,routeRandom);
        }
        public ArenaPoint RecoverWaypoint(CrowdNavigationGrid grid,ArenaPoint point,ArenaPoint blocked)
        {
            DestinationIndex=-1;
            return grid.Next(point,blocked,routeRandom);
        }
        public int ArrivalPauseTicks(ArenaPoint point)
        {
            // Public world landmarks, not a reaction to hidden role classification.
            bool landmark=Near(point,0,0,4)||Near(point,-4.5f,-7,3)||Near(point,4.5f,7,3);
            // Consume both draws every arrival so comparisons and replays are stable.
            double choice=random.NextDouble();
            int duration=random.Next(15,91);
            return choice<(landmark?.32:.08)?duration:0;
        }
        private static bool Near(ArenaPoint p,float x,float z,float radius)
        {
            float dx=p.X-x,dz=p.Z-z;
            return dx*dx+dz*dz<=radius*radius;
        }
    }
}

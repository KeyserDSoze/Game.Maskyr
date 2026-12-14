using System;

namespace Maskyr.Rules
{
    // Private deterministic civilian routine. Only resulting position, facing and speed are published.
    public sealed class CrowdRoutine
    {
        private readonly Random random;
        public float Pace {get;}
        public CrowdRoutine(int matchSeed,int ordinal)
        {
            random=new Random(unchecked(matchSeed*397^ordinal*7919));
            Pace=.36f+(float)random.NextDouble()*.22f;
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

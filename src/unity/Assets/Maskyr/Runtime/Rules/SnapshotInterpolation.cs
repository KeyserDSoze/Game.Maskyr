using System;

namespace Maskyr.Rules
{
    // Presentation only; the server's tick and positions remain authoritative.
    public struct SnapshotPoseInterval
    {
        private double elapsed,duration;
        public float Progress=>duration<=0?1f:(float)Math.Min(1,elapsed/duration);

        public static bool ShouldSnap(int tickGap,float squaredDistance,bool discontinuity)=>
            discontinuity||tickGap<0||tickGap>6||!(squaredDistance>=0&&squaredDistance<=2.25f);

        public void Begin(int tickGap)
        {
            if(tickGap<1||tickGap>6)throw new ArgumentOutOfRangeException(nameof(tickGap));
            elapsed=0;duration=tickGap/(double)AuthoritativeArena.TickRate;
        }

        public float Advance(float dt)
        {
            if(!(dt>=0)||float.IsInfinity(dt))throw new ArgumentOutOfRangeException(nameof(dt));
            elapsed=Math.Min(duration,elapsed+dt);
            return Progress;
        }

        public void Snap(){elapsed=duration=0;}
    }

    public static class SnapshotInterpolation
    {
        public static float Factor(float dt,float rate)
        {
            if(!(dt>=0)||float.IsInfinity(dt)||!(rate>0)||float.IsInfinity(rate))
                throw new ArgumentOutOfRangeException(nameof(dt));
            return (float)(1-Math.Exp(-(double)dt*rate));
        }
    }
}

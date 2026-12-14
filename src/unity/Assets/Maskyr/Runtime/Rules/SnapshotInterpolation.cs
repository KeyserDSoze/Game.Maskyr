using System;

namespace Maskyr.Rules
{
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

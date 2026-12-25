using System;
using System.Collections.Generic;
using System.Linq;

namespace Maskyr.Rules
{
    // A rope over a roof beam with a counterweight: one kick carries a person up.
    public sealed class VerticalPulley
    {
        public readonly int Id;
        public readonly TraversalLink Ride;
        // Unit vector from the wall toward the street.
        public readonly float OutwardX,OutwardZ;
        internal VerticalPulley(int id,TraversalLink ride,float outwardX,float outwardZ)
        {Id=id;Ride=ride;OutwardX=outwardX;OutwardZ=outwardZ;}
    }
    public static class VerticalPulleys
    {
        public const float Reach=1.2f;
        // The counterweight has to be hauled back before the next ride.
        public const int RecoveryTicks=150;
        private const float Speed=7;
        // Balconies and ledges stick out about a metre, so the jib reaches past them.
        private const float Stand=1.5f;
        // Two in the whole district, on the streets west and east of the piazza.
        internal static List<VerticalPulley> Build(IReadOnlyList<WalkSurface> surfaces)
        {
            var result=new List<VerticalPulley>();
            foreach(var (x,wall,outward) in new[]{(-25f,-19f,1f),(25f,19f,-1f)})
            {
                float inside=wall-outward*.9f;
                var roof=surfaces.Where(s=>s.Contains(new SpatialPoint(x,inside,s.Height))).OrderByDescending(s=>s.Height).First();
                var foot=new SpatialPoint(x,wall+outward*Stand,0);
                var rim=new SpatialPoint(x,foot.Z,roof.Height);
                var top=new SpatialPoint(x,inside,roof.Height);
                int ticks=(int)Math.Ceiling((foot.Distance(rim)+rim.Distance(top))*AuthoritativeArena.TickRate/Speed);
                result.Add(new VerticalPulley(result.Count+1,
                    new TraversalLink(result.Count+1,1,roof.Id,TraversalKind.Climb,foot,top,ticks,rim),0,outward));
            }
            return result;
        }
    }
}

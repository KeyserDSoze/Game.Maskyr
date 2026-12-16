using System;

namespace Maskyr.Rules
{
    public readonly struct GaitPose
    {
        public readonly float LegDegrees,ArmDegrees,Bob;
        public GaitPose(float legDegrees,float armDegrees,float bob)
        { LegDegrees=legDegrees; ArmDegrees=armDegrees; Bob=bob; }
    }

    // Distance-driven animation shared by all actor roles.
    public static class GaitRules
    {
        private static void Validate(double value,string name)
        {
            if(double.IsNaN(value)||double.IsInfinity(value)||value<0)
                throw new ArgumentOutOfRangeException(name);
        }
        public static double Advance(double phase,float speed,double dt)
        {
            Validate(phase,nameof(phase)); Validate(speed,nameof(speed)); Validate(dt,nameof(dt));
            double cycles=phase%1+(double)speed*dt/1.6;
            if(double.IsInfinity(cycles)) throw new ArgumentOutOfRangeException(nameof(dt));
            return cycles%1;
        }
        public static GaitPose Sample(float speed,double phase)
        {
            Validate(speed,nameof(speed)); Validate(phase,nameof(phase));
            double strength=Math.Min(1,speed/5.0);
            double angle=2*Math.PI*(phase%1);
            float leg=(float)(Math.Sin(angle)*45*strength);
            float bob=(float)(Math.Abs(Math.Sin(angle))*0.035*strength);
            return new GaitPose(leg,-leg*0.65f,bob);
        }
    }
}

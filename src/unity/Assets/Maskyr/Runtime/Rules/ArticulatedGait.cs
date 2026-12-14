using System;

namespace Maskyr.Rules
{
    public readonly struct ArticulatedPose
    {
        public readonly float LeftKnee,RightKnee,LeftElbow,RightElbow,BodyYaw,Breath;
        public ArticulatedPose(float leftKnee,float rightKnee,float leftElbow,float rightElbow,float yaw,float breath)
        {LeftKnee=leftKnee;RightKnee=rightKnee;LeftElbow=leftElbow;RightElbow=rightElbow;BodyYaw=yaw;Breath=breath;}
    }
    // Same speed/phase curves for all visible actors. No role-aware animation branch.
    public static class ArticulatedGait
    {
        public static ArticulatedPose Sample(float speed,double phase,double time)
        {
            if(!(speed>=0&&speed<=100)||double.IsNaN(phase)||double.IsInfinity(phase)||phase<0||
                double.IsNaN(time)||double.IsInfinity(time)||time<0)throw new ArgumentOutOfRangeException(nameof(speed));
            double strength=Math.Min(1,speed/3.2);
            double wave=Math.Sin(2*Math.PI*(phase%1));
            float left=(float)(Math.Max(0,wave)*42*strength);
            float right=(float)(Math.Max(0,-wave)*42*strength);
            float leftElbow=(float)((.45+.55*Math.Max(0,-wave))*25*strength);
            float rightElbow=(float)((.45+.55*Math.Max(0,wave))*25*strength);
            return new ArticulatedPose(left,right,leftElbow,rightElbow,(float)(wave*6*strength),
                (float)(Math.Sin(time*2.15)*.008*(1-strength)));
        }
    }
}

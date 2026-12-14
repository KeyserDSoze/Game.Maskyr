using System;

namespace Maskyr.Rules
{
    public readonly struct ArticulatedPose
    {
        public readonly float LeftKnee,RightKnee,LeftElbow,RightElbow,BodyYaw,Breath;
        public ArticulatedPose(float leftKnee,float rightKnee,float leftElbow,float rightElbow,float yaw,float breath)
        {LeftKnee=leftKnee;RightKnee=rightKnee;LeftElbow=leftElbow;RightElbow=rightElbow;BodyYaw=yaw;Breath=breath;}
    }
    public readonly struct IdleGesturePose
    {
        public readonly float HeadYaw,BodyRoll,ShoulderPitch;
        public IdleGesturePose(float headYaw,float bodyRoll,float shoulderPitch)
        {HeadYaw=headYaw;BodyRoll=bodyRoll;ShoulderPitch=shoulderPitch;}
    }

    // Public entity identity only decorrelates visual motion. No target, role,
    // input, proximity or hidden state participates in the gesture.
    public static class IdleGestureRules
    {
        public static IdleGesturePose Sample(int identity,double time,float speed)
        {
            if(double.IsNaN(time)||double.IsInfinity(time)||time<0||!(speed>=0&&speed<=100))
                throw new ArgumentOutOfRangeException(nameof(time));
            double weight=Math.Max(0,1-speed/1.5);
            weight=weight*weight*(3-2*weight);
            if(weight==0)return default;
            uint seed=unchecked((uint)identity*2654435761u+2246822519u);
            double phase=(seed&65535u)*(2*Math.PI/65536);
            double rate=.42+((seed>>16)&255u)/255d*.27;
            // Reduce elapsed time before multiplying to keep finite input safe.
            double t=time%3600;
            double glance=Math.Sin(t*rate+phase);
            double gaze=.72*glance+.28*Math.Sin(t*rate*.47+phase*1.7);
            return new IdleGesturePose((float)(18*weight*gaze),
                (float)(2.5*weight*Math.Sin(t*.61+phase)),
                (float)(5*weight*Math.Sin(t*.83+phase*1.3)));
        }
    }

    // Presentation only; never feed this value back into movement or scoring.
    public static class VisualSpeedRules
    {
        public static float Approach(float current,float target,double dt)
        {
            if(!(current>=0&&current<=100)||!(target>=0&&target<=100)||
                double.IsNaN(dt)||double.IsInfinity(dt)||dt<0)
                throw new ArgumentOutOfRangeException(nameof(dt));
            if(dt==0)return current;
            double next=target+((double)current-target)*Math.Exp(-12*dt);
            return target==0&&next<.015?0:(float)next;
        }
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

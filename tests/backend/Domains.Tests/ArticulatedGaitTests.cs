using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class ArticulatedGaitTests
{
    [Fact]
    public void StationaryPoseKeepsLimbsNeutralAndBreathingBounded()
    {
        var pose=ArticulatedGait.Sample(0,.37,4);
        Assert.Equal(0f,pose.LeftKnee);
        Assert.Equal(0f,pose.RightKnee);
        Assert.Equal(0f,pose.LeftElbow);
        Assert.Equal(0f,pose.RightElbow);
        Assert.InRange(pose.Breath,-.009f,.009f);
        Assert.Equal(0f,pose.BodyYaw);
    }

    [Fact]
    public void OpposingLegsAndKneesSwapAfterHalfCycle()
    {
        var a=ArticulatedGait.Sample(3.2f,.25,0);
        var b=ArticulatedGait.Sample(3.2f,.75,0);
        Assert.Equal(a.LeftKnee,b.RightKnee,3);
        Assert.Equal(a.RightKnee,b.LeftKnee,3);
        Assert.True(a.LeftKnee+a.RightKnee>0);
        Assert.Equal(a.LeftElbow,b.RightElbow,3);
        Assert.Equal(a.BodyYaw,-b.BodyYaw,3);
    }

    [Fact]
    public void PoseAndFootstepCadenceAreFiniteAndBounded()
    {
        for(int i=0;i<100;i++)
        {
            var a=ArticulatedGait.Sample(3.2f,i/100d,i*.05);
            Assert.InRange(a.LeftKnee,0,42);
            Assert.InRange(a.RightKnee,0,42);
            Assert.InRange(a.LeftElbow,0,25);
            Assert.InRange(a.RightElbow,0,25);
            Assert.InRange(a.BodyYaw,-7,7);
        }
        Assert.Throws<ArgumentOutOfRangeException>(()=>ArticulatedGait.Sample(float.NaN,0,0));
    }

    [Fact]
    public void SeededIdleMotionIsBoundedVariedAndFadesWithWalkingSpeed()
    {
        bool varied=false;
        for(int i=0;i<200;i++)
        {
            double t=i*.13;
            var a=IdleGestureRules.Sample(19,t,0);
            var b=IdleGestureRules.Sample(20,t,0);
            Assert.Equal(a,IdleGestureRules.Sample(19,t,0));
            Assert.InRange(a.HeadYaw,-18f,18f);
            Assert.InRange(a.BodyRoll,-2.5f,2.5f);
            Assert.InRange(a.ShoulderPitch,-5f,5f);
            varied|=Math.Abs(a.HeadYaw-b.HeadYaw)>.1f;
            var walking=IdleGestureRules.Sample(19,t,1.5f);
            Assert.Equal(0f,walking.HeadYaw);
            Assert.Equal(0f,walking.BodyRoll);
            Assert.Equal(0f,walking.ShoulderPitch);
        }
        Assert.True(varied);
        Assert.Throws<ArgumentOutOfRangeException>(()=>IdleGestureRules.Sample(0,double.NaN,0));
        Assert.Throws<ArgumentOutOfRangeException>(()=>IdleGestureRules.Sample(0,0,-1));
    }

    [Fact]
    public void VisualSpeedFilterIsFrameRateIndependentAndDoesNotOvershoot()
    {
        float a=0,b=0;
        for(int i=0;i<30;i++)a=VisualSpeedRules.Approach(a,3.2f,1d/30);
        for(int i=0;i<120;i++)b=VisualSpeedRules.Approach(b,3.2f,1d/120);
        Assert.Equal(a,b,4);
        Assert.InRange(a,3.19f,3.2f);
        Assert.Equal(2f,VisualSpeedRules.Approach(2,0,0));
        Assert.Equal(0f,VisualSpeedRules.Approach(3.2f,0,2));
        Assert.InRange(VisualSpeedRules.Approach(2,1,.05),1,2);
        Assert.Throws<ArgumentOutOfRangeException>(()=>VisualSpeedRules.Approach(0,float.NaN,.1));
        Assert.Throws<ArgumentOutOfRangeException>(()=>VisualSpeedRules.Approach(0,1,-1));
    }

}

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
}

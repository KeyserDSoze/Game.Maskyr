using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class NetworkPresentationTests
{
    [Fact]
    public void PoseIntervalUsesAuthoritativeTickGapAndClampsProgress()
    {
        var interval=new SnapshotPoseInterval();
        interval.Begin(3);
        Assert.Equal(0f,interval.Progress);
        Assert.InRange(interval.Advance(.05f),.499f,.501f);
        Assert.Equal(1f,interval.Advance(.2f));
        Assert.Equal(1f,interval.Advance(0));
        interval.Begin(6);
        Assert.InRange(interval.Advance(.1f),.499f,.501f);
        interval.Snap();
        Assert.Equal(1f,interval.Progress);
    }

    [Fact]
    public void PoseIntervalIsIndependentOfRenderFrameRate()
    {
        var slow=new SnapshotPoseInterval();var fast=new SnapshotPoseInterval();
        slow.Begin(6);fast.Begin(6);
        for(int i=0;i<3;i++)slow.Advance(1f/30);
        for(int i=0;i<12;i++)fast.Advance(1f/120);
        Assert.InRange(slow.Progress,.499f,.501f);
        Assert.InRange(fast.Progress,.499f,.501f);
        Assert.InRange(System.Math.Abs(slow.Progress-fast.Progress),0,.0001f);
    }

    [Theory]
    [InlineData(0,0f,false)]
    [InlineData(3,2.25f,false)]
    [InlineData(6,0f,false)]
    [InlineData(7,0f,true)]
    [InlineData(3,2.251f,true)]
    [InlineData(-1,0f,true)]
    public void PoseDiscontinuitiesUseBoundedTickAndDistance(int gap,float squaredDistance,bool snap)
    {
        Assert.Equal(snap,SnapshotPoseInterval.ShouldSnap(gap,squaredDistance,false));
        Assert.True(SnapshotPoseInterval.ShouldSnap(gap,squaredDistance,true));
    }

    [Fact]
    public void PoseIntervalRejectsInvalidTimeAndUnsupportedGap()
    {
        var interval=new SnapshotPoseInterval();
        Assert.Throws<System.ArgumentOutOfRangeException>(()=>interval.Begin(0));
        Assert.Throws<System.ArgumentOutOfRangeException>(()=>interval.Begin(7));
        Assert.Throws<System.ArgumentOutOfRangeException>(()=>interval.Advance(float.NaN));
        Assert.Throws<System.ArgumentOutOfRangeException>(()=>interval.Advance(-1));
    }

    [Fact]
    public void InterpolationMovesTowardSnapshotAndDoesNotOvershoot()
    {
        Assert.Equal(0f,SnapshotInterpolation.Factor(0,12));
        Assert.InRange(SnapshotInterpolation.Factor(0.1f,12),0.69f,0.70f);
        Assert.InRange(SnapshotInterpolation.Factor(10,12),0.99f,1);
        Assert.Equal(1f,SnapshotInterpolation.Factor(100,12));
    }
    [Theory]
    [InlineData(-1,12)]
    [InlineData(0.1f,0)]
    [InlineData(float.NaN,12)]
    [InlineData(0.1f,float.PositiveInfinity)]
    public void InvalidInterpolationInputsAreRejected(float dt,float rate)
    {
        Assert.Throws<ArgumentOutOfRangeException>(()=>SnapshotInterpolation.Factor(dt,rate));
    }
}

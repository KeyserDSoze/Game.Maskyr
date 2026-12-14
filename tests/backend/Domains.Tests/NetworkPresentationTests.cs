using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class NetworkPresentationTests
{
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

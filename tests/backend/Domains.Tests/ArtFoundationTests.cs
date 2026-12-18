using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class ArtFoundationTests
{
    [Fact]
    public void ArchProducesPairedRadiiAndExactEndpoints()
    {
        var arch = ArchProfile.Build(1.5f, 0.3f, 12);
        Assert.Equal(26, arch.Length);
        Assert.Equal(1.5f, arch[0].X, 4);
        Assert.Equal(1.8f, arch[1].X, 4);
        Assert.Equal(0f, arch[0].Y, 4);
        Assert.Equal(1.5f, arch[12].Y, 4);
        Assert.Equal(-1.5f, arch[24].X, 4);
        Assert.Equal(0f, arch[24].Y, 4);
    }

    [Theory]
    [InlineData(0, 0.2f, 12)]
    [InlineData(1, -0.2f, 12)]
    [InlineData(1, 0.2f, 1)]
    [InlineData(1, 0.2f, 257)]
    [InlineData(float.NaN, 0.2f, 12)]
    public void InvalidArchParametersAreRejected(float radius,float thickness,int segments)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ArchProfile.Build(radius,thickness,segments));
    }

    [Fact]
    public void AmbientLoopIsDeterministicFiniteAndBounded()
    {
        var a = AmbientLoop.Generate(8000,2,17);
        var b = AmbientLoop.Generate(8000,2,17);
        Assert.Equal(16000,a.Length);
        Assert.Equal(a,b);
        Assert.All(a,v=>Assert.InRange(v,-0.5f,0.5f));
        Assert.Contains(a,v=>Math.Abs(v)>0.01f);
        Assert.NotEqual(a[100],AmbientLoop.Generate(8000,2,18)[100]);
        Assert.Equal(0f,a[0]);
        Assert.Equal(0f,a[^1]);
    }

    [Theory]
    [InlineData(0,2)]
    [InlineData(8000,0)]
    [InlineData(192001,2)]
    [InlineData(8000,61)]
    public void AmbientGenerationHasBoundedAllocation(int rate,int seconds)
    {
        Assert.Throws<ArgumentOutOfRangeException>(()=>AmbientLoop.Generate(rate,seconds,1));
    }
}

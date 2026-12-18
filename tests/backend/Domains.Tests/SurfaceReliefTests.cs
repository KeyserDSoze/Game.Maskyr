using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class SurfaceReliefTests
{
    [Theory]
    [InlineData(SurfaceKind.Limestone)]
    [InlineData(SurfaceKind.Plaster)]
    [InlineData(SurfaceKind.Timber)]
    [InlineData(SurfaceKind.Terracotta)]
    [InlineData(SurfaceKind.Linen)]
    public void ProceduralMaterialIsPeriodicDeterministicAndBounded(SurfaceKind kind)
    {
        var a=SurfaceRelief.Sample(kind,.25,.375,17);
        var b=SurfaceRelief.Sample(kind,1.25,-.625,17);
        Assert.Equal(a,b);
        Assert.Equal(a,SurfaceRelief.Sample(kind,.25,.375,17));
        for(int y=0;y<16;y++)
        for(int x=0;x<16;x++)
        {
            var s=SurfaceRelief.Sample(kind,x/16d,y/16d,17);
            Assert.InRange(s.Albedo,0,1);
            Assert.InRange(s.Height,0,1);
            Assert.InRange(s.Occlusion,0,1);
            Assert.InRange(s.Smoothness,0,1);
        }
    }

    [Fact]
    public void MortarIsLowerAndDarkerThanStoneFace()
    {
        var mortar=SurfaceRelief.Sample(SurfaceKind.Limestone,.125,0,17);
        var face=SurfaceRelief.Sample(SurfaceKind.Limestone,.125,.0625,17);
        Assert.True(face.Height>mortar.Height);
        Assert.True(face.Albedo>mortar.Albedo);
        Assert.True(face.Occlusion>mortar.Occlusion);
    }

    [Fact]
    public void TangentNormalsAreUnitLengthAndFinite()
    {
        var n=SurfaceRelief.Normal(SurfaceKind.Timber,.31,.72,17,1d/256);
        Assert.InRange(Math.Sqrt(n.X*n.X+n.Y*n.Y+n.Z*n.Z),.999,1.001);
        Assert.True(n.Z>0);
        Assert.Equal(n,SurfaceRelief.Normal(SurfaceKind.Timber,.31,.72,17,1d/256));
        Assert.Throws<ArgumentOutOfRangeException>(()=>SurfaceRelief.Normal(SurfaceKind.Timber,0,0,17,0));
    }
}

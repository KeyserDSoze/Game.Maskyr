using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

// Townsfolk walk straight where the way is open, not in right angles (#272).
public sealed class VerticalWalkingTests
{
    private static readonly VerticalDistrict District=VerticalDistrict.CreateV3();

    private static float Length(SpatialPoint from,SpatialPoint[] path)
    {
        float total=0;
        foreach(var next in path){total+=from.Distance(next);from=next;}
        return total;
    }

    [Theory]
    [InlineData(1,-16f,-7f,-9f,-12f,0f)]
    [InlineData(1,3f,5f,10f,9f,0f)]
    [InlineData(VerticalPalazzo.UpperSurface,-8.5f,24f,-6f,22f,VerticalPalazzo.Upper)]
    public void AClearWayIsWalkedInOneStraightLine(int surface,float ax,float az,float bx,float bz,float height)
    {
        var from=new SpatialPoint(ax,az,height);var to=new SpatialPoint(bx,bz,height);
        Assert.True(District.ClearForBody(from,to),"the premise of this case");
        var path=surface==1?VerticalGroundGrid.For(District).Path(from,to):VerticalFloorGrid.For(District,surface).Path(from,to);
        Assert.NotEmpty(path);
        Assert.True(Length(from,path)<=from.Distance(to)*1.03f,$"walked {Length(from,path)} for {from.Distance(to)}");
    }

    [Fact]
    public void AnObstacleIsStillWalkedAround()
    {
        var from=new SpatialPoint(-8,0,0);var to=new SpatialPoint(8,0,0);
        Assert.False(District.ClearForBody(from,to),"the premise of this case");
        var path=VerticalGroundGrid.For(District).Path(from,to);
        var at=from;
        foreach(var next in path){Assert.True(District.ClearForBody(at,next),$"through {next.X},{next.Z}");at=next;}
        Assert.True(path.Length<=6,$"{path.Length} corners");
    }
}

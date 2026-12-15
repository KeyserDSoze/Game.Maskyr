using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;
public sealed class SpatialContactTests
{
    private sealed class Sight:ISpatialSight
    {
        public int Blocked;
        public bool ClearLine(int actor,int candidate,SpatialPoint from,SpatialPoint to)=>candidate!=Blocked;
    }
    [Fact]
    public void SameHorizontalPositionAcrossFloorsIsNeverAValidHit()
    {
        var actor=new SpatialFigure(1,new(0,0,0),1,0,true);
        var bodies=new[]{new SpatialFigure(2,new(1,0,3),-1,0,true),new SpatialFigure(3,new(1.5f,0,0),1,0,true)};
        Assert.Equal(3,SpatialContact.Choose(actor,bodies,new Sight()));
        Assert.True(SpatialContact.FromBehind(actor,bodies[1])==false);
        Assert.True(SpatialContact.FromBehind(actor,bodies[1].At(new(1,0,0),1,0)));
    }
    [Fact]
    public void LockDoesNotBypassRangeVisibilityOrOcclusion()
    {
        var actor=new SpatialFigure(1,new(0,0,0),1,0,true);
        var bodies=new[]{new SpatialFigure(2,new(1,0,0),1,0,true),new SpatialFigure(3,new(1.5f,0,0),1,0,true)};
        Assert.Equal(3,SpatialContact.Choose(actor,bodies,new Sight(),3));
        Assert.Null(SpatialContact.Choose(actor,bodies,new Sight{Blocked=3},3));
        Assert.Null(SpatialContact.Choose(actor,bodies,new Sight(),99));
        Assert.Equal(2,SpatialContact.Choose(actor,bodies,new Sight{Blocked=3}));
    }
    [Fact]
    public void JumpArcHasBoundedDeterministicHeightAndLandingTime()
    {
        var jump=new JumpArc(new SpatialPoint(0,0,2),1,0,3.2f);
        Assert.Equal(new SpatialPoint(0,0,2),jump.AtTick(0));
        Assert.True(jump.AtTick(10).Height>2);
        Assert.InRange(jump.AtTick(20).X,2.13f,2.14f);
        Assert.True(jump.AtTick(30).Height<2);
        Assert.Throws<ArgumentOutOfRangeException>(()=>jump.AtTick(-1));
        Assert.Throws<ArgumentOutOfRangeException>(()=>new JumpArc(new(0,0,0),float.NaN,0,1.5f));
    }
}

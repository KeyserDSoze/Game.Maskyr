using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class VerticalCrowdPassageTests
{
    [Fact]
    public void EnclosedFlightsAreSelectedByDestination()
    {
        // The first palace shares its stair shaft with the roof hatch, so it stays open.
        Assert.False(StairEnclosure.Closed(12));
        Assert.True(StairEnclosure.Closed(15));
        Assert.False(StairEnclosure.Closed(22));
        Assert.False(StairEnclosure.Closed(0));
    }

    [Fact]
    public void WalkersLeanBrieflyAndRunnersShoveAtOnce()
    {
        var passage=new CrowdPassage();
        for(int tick=1;tick<=2;tick++)
            Assert.Equal(0,passage.Observe(1,2,tick,0,1,.1f,.85f));
        Assert.Equal(0,passage.Observe(1,2,4,0,1,.1f,.85f));
        Assert.Equal(0,passage.Observe(1,2,5,0,1,.1f,.85f));
        Assert.NotEqual(0,passage.Observe(1,2,6,0,1,.1f,.85f));
        Assert.NotEqual(0,passage.Observe(3,4,1,0,1,.1f,1.3f,true));
    }

    [Fact]
    public void SidewaysOrDistantMovementDoesNotPush()
    {
        var passage=new CrowdPassage();
        for(int tick=1;tick<=20;tick++)
        {
            Assert.Equal(0,passage.Observe(1,2,tick,1,0,0,.9f));
            Assert.Equal(0,passage.Observe(3,4,tick,0,1,0,2));
        }
    }

    [Fact]
    public void YieldUsesTheOpenSideAndKeepsBodiesOnSupportedGround()
    {
        var d=VerticalDistrict.CreateV3();
        var world=new SpatialBlockoutWorld(d);
        var p=d.Roster.Spawns[0].Position;
        Assert.True(world.Register(1,p));
        var body=new TraversalBody(1,d.Map,world,1,p);
        Assert.True(body.TryWalk(.8f,0,false)||body.TryWalk(-.8f,0,false)||
            body.TryWalk(0,.8f,false)||body.TryWalk(0,-.8f,false));
        Assert.True(p.Distance(body.Position)>0);
        Assert.False(body.TryWalk(2,0,false));
    }
}

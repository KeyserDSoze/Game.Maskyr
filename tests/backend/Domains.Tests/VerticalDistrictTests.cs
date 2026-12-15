using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class VerticalDistrictTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void CompleteStreetRoofRoomStreetRoute(int house)
    {
        var district=VerticalDistrict.Create();
        var world=new SpatialBlockoutWorld(district);
        var links=district.Links.Where(l=>l.Id/100==house+1).ToArray();
        var climb=links.Single(l=>l.Id%100==3);
        Assert.True(world.Register(1,climb.Entry));
        var body=new TraversalBody(1,district.Map,world,climb.From,climb.Entry);
        Traverse(body,climb);
        Assert.Equal(6f,body.Position.Height);
        Traverse(body,links.Single(l=>l.Id%100==5));
        Assert.Equal(3f,body.Position.Height);
        Traverse(body,links.Single(l=>l.Id%100==7));
        Assert.Equal(0f,body.Position.Height);
        // Walk from interior landing towards the open door.
        for(int i=0;i<60;i++)body.TryWalk(0,-1,false);
        Assert.True(body.Position.Z<0);
        Traverse(body,links.Single(l=>l.Id%100==2));
        Assert.Equal(1,body.SurfaceId);
    }
    private static void Traverse(TraversalBody body,TraversalLink link)
    {
        // Roof/interior endpoints are deliberately aligned between links.
        Assert.True(body.TryStart(link.Id));
        for(int i=0;i<link.DurationTicks;i++)body.Step();
        Assert.Equal(TraversalState.Grounded,body.State);
        Assert.Equal(link.Exit,body.Position);
    }
    [Fact]
    public void WallsFloorsAndBoundariesArePhysicalNotOnlyLogical()
    {
        var d=VerticalDistrict.Create();var w=new SpatialBlockoutWorld(d);
        Assert.True(w.Register(1,new SpatialPoint(-10,-5,0)));
        Assert.True(w.TrySweep(1,new(-10,-5,0),new(-10,-3,0)));
        Assert.False(w.TrySweep(1,new(-10,-3,0),new(-14.8f,-3,0)));
        Assert.False(w.TrySweep(1,new(-10,-3,0),new(-10,-3,4)));
        Assert.True(w.Register(2,new(39,0,0)));
        Assert.False(w.TrySweep(2,new(39,0,0),new(40.1f,0,0)));
        Assert.False(w.HasSupport(1,new(-10,0,6))); // hatch opening
    }
    [Fact]
    public void PhysicalBodyAndSightAreIndependentOfRoles()
    {
        var w=new SpatialBlockoutWorld(VerticalDistrict.Create());
        Assert.True(w.Register(7,new(-1,-10,0)));
        Assert.True(w.Register(8,new(1,-10,0)));
        Assert.True(w.Register(9,new(0,-10,0)));
        Assert.False(w.ClearLine(7,8,new(-1,-10,1.2f),new(1,-10,1.2f)));
        Assert.False(w.TrySweep(7,new(-1,-10,0),new(1,-10,0)));
        w.SetVisible(9,false);
        Assert.True(w.ClearLine(7,8,new(-1,-10,1.2f),new(1,-10,1.2f)));
    }
}

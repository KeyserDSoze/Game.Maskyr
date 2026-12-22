using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class VerticalExplicitReleaseTests
{
    private sealed class World:ISpatialTraversalWorld
    {
        public bool TrySweep(int entity,SpatialPoint from,SpatialPoint to)=>true;
        public bool HasSupport(int entity,SpatialPoint point)=>true;
    }

    [Fact]
    public void ClimbContinuesUntilReleaseIsExplicit()
    {
        var entry=new SpatialPoint(0,0,0);
        var exit=new SpatialPoint(1,0,5);
        var map=new TraversalMap("release",new SpatialBounds(-10,10,-10,10,-2,12),
            new[]{new WalkSurface(1,-10,10,-10,10,0),new WalkSurface(2,0,3,-2,2,5)},
            new[]{new TraversalLink(1,1,2,TraversalKind.Climb,entry,exit,60)});
        var body=new TraversalBody(1,map,new World(),1,entry);
        Assert.True(body.TryStart(1));
        Assert.False(body.TryReleaseGrip());
        for(int i=0;i<10;i++)Assert.Equal(TraversalState.Traversing,body.Step());
        Assert.True(body.TryReleaseGrip());
        Assert.Equal(TraversalState.Interrupted,body.State);
        Assert.False(body.TryReleaseGrip());
    }

    [Fact]
    public void AdditionalBalconiesHavePhysicalLandingsAndClimbLinks()
    {
        var district=VerticalDistrict.CreateV3();
        var balconies=district.Ledges.Where(l=>l.Surface>=10000).ToArray();
        Assert.NotEmpty(balconies);
        var world=new SpatialBlockoutWorld(district);
        foreach(var balcony in balconies)
        {
            var foot=new SpatialPoint(balcony.X+balcony.NormalX*.3f,balcony.Z+balcony.NormalZ*.3f,balcony.Height);
            Assert.True(world.HasSupport(1,foot),$"Balcony {balcony.Id} has no support");
            Assert.Contains(district.Links,l=>l.To==balcony.Surface&&l.Kind==TraversalKind.Climb);
        }
    }

    [Fact]
    public void EveryInteriorStairHasSolidSupport()
    {
        var district=VerticalDistrict.CreateV3();
        var flights=district.Links.Where(l=>l.IsStair&&l.Exit.Height>l.Entry.Height).ToArray();
        Assert.NotEmpty(flights);
        Assert.All(flights,l=>Assert.True(l.SolidHalfWidth>SpatialBlockoutWorld.Radius));
        var world=new SpatialBlockoutWorld(district);
        foreach(var up in flights)
        {
            var path=up.PathFrom(up.Entry);
            int i=Enumerable.Range(1,path.Length-1).First(n=>path[n].Height>path[n-1].Height+.001f);
            var mid=path[i-1].Toward(path[i],.5f);
            Assert.True(world.HasSupport(1,mid),$"Missing support on stair {up.Id}");
            Assert.False(world.HasSupport(1,new SpatialPoint(mid.X,mid.Z,mid.Height-.5f)));
        }
    }
}

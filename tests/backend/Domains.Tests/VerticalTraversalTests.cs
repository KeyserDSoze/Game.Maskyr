using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;
public sealed class VerticalTraversalTests
{
    private static readonly SpatialPoint Street=new(4,0,0),Roof=new(4,0,5),Room=new(4,0,2);
    private static TraversalMap Map()=>new("vertical-study-v1",new SpatialBounds(-40,40,-30,30,-2,18),
        new[]{new WalkSurface(1,-40,40,-30,30,0),new WalkSurface(2,2,6,-2,2,5),
              new WalkSurface(3,2,6,-2,2,2)},
        new[]{new TraversalLink(1,1,2,TraversalKind.Climb,Street,Roof,60),
              new TraversalLink(2,2,3,TraversalKind.Hatch,Roof,Room,30),
              new TraversalLink(3,3,2,TraversalKind.Climb,Room,Roof,45)});
    private sealed class World:ISpatialTraversalWorld
    {
        public bool Clear=true,Supported=true;
        public int Sweeps;
        public bool TrySweep(int entity,SpatialPoint from,SpatialPoint to){Sweeps++;return Clear;}
        public bool HasSupport(int entity,SpatialPoint point)=>Supported;
    }
    [Fact]
    public void RoofAndInteriorAreDistinctEvenAtSameHorizontalCoordinates()
    {
        var map=Map();var world=new World();
        var body=new TraversalBody(7,map,world,1,Street);
        Assert.True(body.TryStart(1));
        for(int i=0;i<59;i++)Assert.Equal(TraversalState.Traversing,body.Step());
        Assert.Equal(TraversalState.Grounded,body.Step());
        Assert.Equal(Roof,body.Position);
        Assert.Equal(2,body.SurfaceId);
        Assert.True(body.TryStart(2));
        for(int i=0;i<30;i++)body.Step();
        Assert.Equal(Room,body.Position);
        Assert.Equal(3,body.SurfaceId);
        Assert.Equal(90,world.Sweeps);
    }
    [Fact]
    public void BlockedTraversalDoesNotTeleportOrGrantGroundedMovement()
    {
        var world=new World();var body=new TraversalBody(7,Map(),world,1,Street);
        Assert.True(body.TryStart(1));
        body.Step();
        var before=body.Position;world.Clear=false;
        Assert.Equal(TraversalState.Interrupted,body.Step());
        Assert.Equal(before,body.Position);
        Assert.False(body.TryWalk(1,0,false));
        Assert.False(body.TryRecover(2));
        Assert.False(body.TryStart(2));
    }
    [Fact]
    public void WalkRunAndBoundsAreOwnedByWorld()
    {
        var world=new World();var body=new TraversalBody(7,Map(),world,1,new SpatialPoint(0,0,0));
        Assert.True(body.TryWalk(1,1,false));
        Assert.InRange(body.Position.HorizontalLength,0.073f,0.074f);
        var before=body.Position;
        Assert.True(body.TryWalk(1,0,true));
        Assert.InRange(body.Position.X-before.X,.166f,.167f);
        Assert.False(body.TryStart(1));
        Assert.False(body.TryWalk(float.NaN,0,false));
        world.Supported=false;before=body.Position;
        Assert.False(body.TryWalk(1,0,false));
        Assert.Equal(before,body.Position);
    }
    [Fact]
    public void ClimbCanBeStartedFromAReadableGrabRadius()
    {
        var world=new World();var map=Map();var entry=Street;
        var body=new TraversalBody(7,map,world,1,new SpatialPoint(entry.X-.65f,entry.Z,entry.Height));
        Assert.True(body.TryStart(1));
        Assert.Equal(TraversalState.Traversing,body.State);
        var far=new TraversalBody(8,map,world,1,new SpatialPoint(entry.X-1,entry.Z,entry.Height));
        Assert.False(far.TryStart(1));
    }
    [Fact]
    public void MapRejectsInvalidAnchorsAndImpossibleLinks()
    {
        var b=new SpatialBounds(-10,10,-10,10,-1,12);
        var surfaces=new[]{new WalkSurface(1,-10,10,-10,10,0),new WalkSurface(2,-2,2,-2,2,5)};
        Assert.Throws<ArgumentException>(()=>new TraversalMap("x",b,surfaces,
            new[]{new TraversalLink(1,1,2,TraversalKind.Door,new(0,0,0),new(0,0,5),30)}));
        Assert.Throws<ArgumentException>(()=>new TraversalMap("x",b,surfaces,
            new[]{new TraversalLink(1,1,2,TraversalKind.Climb,new(0,0,0),new(3,0,5),30)}));
    }
}

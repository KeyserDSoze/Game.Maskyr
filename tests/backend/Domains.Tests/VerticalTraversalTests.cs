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
    public void DriveRampsUpInsteadOfSnappingToRunSpeed()
    {
        var world=new World();var body=new TraversalBody(7,Map(),world,1,new SpatialPoint(-20,0,0));
        var before=body.Position;
        Assert.True(body.TryDrive(1,0,true));
        var first=body.Position.X-before.X;
        Assert.InRange(first,.001f,TraversalBody.RunSpeed/30f*.5f);
        int ticks=1;
        while(body.HorizontalSpeed<TraversalBody.RunSpeed-.001f&&ticks<30){Assert.True(body.TryDrive(1,0,true));ticks++;}
        Assert.InRange(ticks,8,14);
        before=body.Position;Assert.True(body.TryDrive(1,0,true));
        Assert.InRange(body.Position.X-before.X,TraversalBody.RunSpeed/30f-.001f,TraversalBody.RunSpeed/30f+.001f);
    }
    [Fact]
    public void DriveCoastsToAStopAfterInputRelease()
    {
        var world=new World();var body=new TraversalBody(7,Map(),world,1,new SpatialPoint(-20,0,0));
        for(int i=0;i<30;i++)body.TryDrive(1,0,true);
        var released=body.Position.X;float previous=TraversalBody.RunSpeed/30f;int ticks=0;
        while(body.TryDrive(0,0,false))
        {
            var next=body.Position.X-released;released=body.Position.X;
            Assert.True(next<=previous+.0001f);previous=next;
            Assert.True(++ticks<=12);
        }
        Assert.InRange(ticks,3,10);
        Assert.Equal(0f,body.HorizontalSpeed);
    }
    [Fact]
    public void DriveTurnsThroughReducedSpeedAndCollisionClearsMomentum()
    {
        var world=new World();var body=new TraversalBody(7,Map(),world,1,new SpatialPoint(-20,0,0));
        for(int i=0;i<30;i++)body.TryDrive(1,0,true);
        float slowest=TraversalBody.RunSpeed;
        for(int i=0;i<30;i++){body.TryDrive(-1,0,true);slowest=Math.Min(slowest,body.HorizontalSpeed);}
        Assert.True(slowest<TraversalBody.RunSpeed*.2f);
        Assert.InRange(body.HorizontalSpeed,TraversalBody.RunSpeed-.001f,TraversalBody.RunSpeed+.001f);
        world.Clear=false;
        Assert.False(body.TryDrive(-1,0,true));
        Assert.Equal(0f,body.HorizontalSpeed);
        world.Clear=true;var before=body.Position;
        Assert.True(body.TryDrive(-1,0,true));
        Assert.True(Math.Abs(body.Position.X-before.X)<TraversalBody.RunSpeed/30f*.5f);
    }
    private sealed class CornerWorld:ISpatialTraversalWorld
    {
        public bool Corner,Support=true;
        public bool HasSupport(int entity,SpatialPoint point)=>Support;
        public bool TrySweep(int entity,SpatialPoint from,SpatialPoint to)=>to.X<=0&&(!Corner||to.Z<=0);
    }
    [Fact]
    public void DiagonalDriveSlidesAlongAWallAndStopsAtACorner()
    {
        var world=new CornerWorld();
        var body=new TraversalBody(7,Map(),world,1,new SpatialPoint(-.1f,0,0));
        for(int i=0;i<30;i++)body.TryDrive(1,1,true);
        Assert.True(body.Position.X<=0);
        Assert.True(body.Position.Z>2,"continue along the wall");
        var before=body.Position;world.Corner=true;
        for(int i=0;i<5;i++)body.TryDrive(1,1,true);
        Assert.Equal(before,body.Position);
        Assert.Equal(0f,body.HorizontalSpeed);
    }
    [Fact]
    public void SlidingNeverEntersUnsupportedSpace()
    {
        var world=new CornerWorld{Support=false};
        // Spawn needs support, then remove it before the attempted step.
        world.Support=true;
        var body=new TraversalBody(7,Map(),world,1,new SpatialPoint(-.1f,0,0));
        world.Support=false;var before=body.Position;
        Assert.False(body.TryDrive(1,1,true));
        Assert.Equal(before,body.Position);
        Assert.Equal(0f,body.HorizontalSpeed);
    }
    [Fact]
    public void DriveRejectsInvalidInputAndSpecialMotionClearsMomentum()
    {
        var world=new World();var body=new TraversalBody(7,Map(),world,1,new SpatialPoint(-20,0,0));
        for(int i=0;i<30;i++)body.TryDrive(1,0,true);
        Assert.False(body.TryDrive(float.NaN,0,true));
        Assert.False(body.TryDrive(2,0,true));
        Assert.True(body.HorizontalSpeed>4);
        Assert.True(body.TryJump(1,0,true));
        Assert.Equal(0f,body.HorizontalSpeed);
        Assert.False(body.TryDrive(1,0,true));
        body.Halt();Assert.Equal(0f,body.HorizontalSpeed);
    }
    private sealed class PillarWorld:ISpatialTraversalWorld
    {
        // A solid column 2 m wide, 1.5 m tall that is not a walk surface (like a prop with collision only).
        public bool TrySweep(int entity,SpatialPoint from,SpatialPoint to)=>!(Math.Abs(to.X-4)<1&&Math.Abs(to.Z)<1&&to.Height<1.5f);
        public bool HasSupport(int entity,SpatialPoint point)=>true;
    }
    [Fact]
    public void JumpingOntoASolidWithoutASurfaceNeverLeavesTheBodyHangingInTheAir()
    {
        var body=new TraversalBody(7,Map(),new PillarWorld(),1,new SpatialPoint(0,0,0));
        Assert.True(body.TryJump(1,0,true));
        for(int i=0;i<90&&body.State==TraversalState.Airborne;i++)body.Step();
        Assert.Equal(TraversalState.Interrupted,body.State);
        int ticks=0;
        while(body.State==TraversalState.Interrupted&&ticks++<150)body.TryRecoverFall();
        Assert.Equal(TraversalState.Grounded,body.State);
        Assert.Equal(0f,body.Position.Height);
        Assert.True(Math.Abs(body.Position.X-4)>=1||Math.Abs(body.Position.Z)>=1,"pushed clear of the solid");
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
    [Fact]
    public void ClimbEasesAtTheWallAndAtTheMantleWithoutChangingItsEndpoint()
    {
        var world=new World();var body=new TraversalBody(7,Map(),world,1,Street);
        Assert.True(body.TryStart(1));
        float first=0,middle=0,last=0;
        for(int i=0;i<60;i++)
        {
            var before=body.Position;body.Step();
            float distance=before.Distance(body.Position);
            Assert.InRange(distance,0f,10f/AuthoritativeArena.TickRate+.0001f);
            if(i==0)first=distance;
            if(i==30)middle=distance;
            if(i==59)last=distance;
        }
        Assert.True(first<middle*.5f);
        Assert.True(last<middle*.5f);
        Assert.Equal(Roof,body.Position);
        Assert.Equal(TraversalState.Grounded,body.State);
    }

    [Fact]
    public void ClimbUsesOnlyForwardRunUpAndStillRespectsTheSpeedLimit()
    {
        var world=new World();
        var moving=new TraversalBody(7,Map(),world,1,new SpatialPoint(2.5f,0,0));
        for(int i=0;i<9;i++)Assert.True(moving.TryDrive(1,0,true));
        var entry=moving.Position;
        var standing=new TraversalBody(8,Map(),world,1,entry);
        Assert.True(moving.TryStart(1));Assert.True(standing.TryStart(1));
        moving.Step();standing.Step();
        Assert.True(entry.Distance(moving.Position)>entry.Distance(standing.Position)+.01f);
        var previous=moving.Position;
        for(int i=1;i<60;i++)
        {
            moving.Step();
            Assert.InRange(previous.Distance(moving.Position),0f,10f/AuthoritativeArena.TickRate+.0001f);
            previous=moving.Position;
        }
        Assert.Equal(Roof,moving.Position);
        Assert.Equal(TraversalState.Grounded,moving.State);
    }

    [Fact]
    public void SidewaysRunUpDoesNotAccelerateTheClimb()
    {
        var world=new World();
        var moving=new TraversalBody(7,Map(),world,1,new SpatialPoint(3.3f,-.8f,0));
        for(int i=0;i<9;i++)Assert.True(moving.TryDrive(0,1,true));
        var entry=moving.Position;
        var standing=new TraversalBody(8,Map(),world,1,entry);
        Assert.True(moving.TryStart(1));Assert.True(standing.TryStart(1));
        moving.Step();standing.Step();
        Assert.InRange(Math.Abs(entry.Distance(moving.Position)-entry.Distance(standing.Position)),0f,.0001f);
    }

    [Theory]
    [InlineData(31,true)]
    [InlineData(18,false)]
    public void JumpPressedNearLandingIsConsumedOnceAndOlderPressesExpire(int airborneTicks,bool expectRepeat)
    {
        var district=VerticalDistrict.Create();
        var arena=new VerticalPracticeArena(district,new SpatialBlockoutWorld(district),"deathmatch",19,
            new[]{new SpatialSpawn(1,new(0,-12,0)),new SpatialSpawn(2,new(8,-12,0)),
                  new SpatialSpawn(3,new(12,-12,0)),new SpatialSpawn(4,new(16,-12,0))},
            Array.Empty<SpatialPoint>(),movingCrowd:false);
        int id=arena.PrivateFor(1).EntityId;
        TraversalState Motion()=>arena.PublicSnapshot().Single(b=>b.EntityId==id).Motion;
        Assert.True(arena.Submit(1,new VerticalIntent(1,0,0,false,VerticalAction.Jump)));
        arena.Step();Assert.Equal(TraversalState.Airborne,Motion());
        for(int i=0;i<airborneTicks;i++)arena.Step();
        Assert.Equal(TraversalState.Airborne,Motion());
        Assert.True(arena.Submit(1,new VerticalIntent(2,0,0,false,VerticalAction.Jump)));
        bool landed=false,repeated=false;
        for(int i=0;i<40;i++)
        {
            arena.Step();
            if(Motion()==TraversalState.Grounded)landed=true;
            else if(landed&&Motion()==TraversalState.Airborne)repeated=true;
        }
        Assert.True(landed);
        Assert.Equal(expectRepeat,repeated);
        Assert.Equal(TraversalState.Grounded,Motion());
        for(int i=0;i<10;i++){arena.Step();Assert.Equal(TraversalState.Grounded,Motion());}
    }

    [Fact]
    public void JumpKeepsForwardMomentumWhenInputReverses()
    {
        var world=new World();var body=new TraversalBody(7,Map(),world,1,new SpatialPoint(-20,0,0));
        for(int i=0;i<30;i++)Assert.True(body.TryDrive(1,0,true));
        var takeoff=body.Position;
        Assert.True(body.TryJump(-1,0,true));
        body.StepAirborne(0,0,false);
        // Reversing the stick cannot instantly reverse the airborne body.
        Assert.InRange((body.Position.X-takeoff.X)*AuthoritativeArena.TickRate,4.7f,5.01f);
    }

    [Fact]
    public void LoadedJumpAndAirSteeringRespectTheSpeedScale()
    {
        var world=new World();var body=new TraversalBody(7,Map(),world,1,new SpatialPoint(-20,0,0));
        body.SpeedScale=.3f;
        var start=body.Position;
        Assert.True(body.TryJump(1,0,true));
        body.StepAirborne(1,0,true);
        Assert.InRange((body.Position.X-start.X)*AuthoritativeArena.TickRate,1.49f,1.51f);
        for(int i=0;i<12;i++)
        {
            var before=body.Position;
            Assert.Equal(TraversalState.Airborne,body.StepAirborne(0,1,true));
            float dx=body.Position.X-before.X,dz=body.Position.Z-before.Z;
            Assert.InRange((float)Math.Sqrt(dx*dx+dz*dz)*AuthoritativeArena.TickRate,0f,1.51f);
        }
    }

    [Fact]
    public void LandingCarriesHorizontalMomentumIntoTheNextGroundStep()
    {
        var world=new World();var body=new TraversalBody(7,Map(),world,1,new SpatialPoint(-20,0,0));
        Assert.True(body.TryJump(1,0,true));
        for(int i=0;i<60&&body.State==TraversalState.Airborne;i++)body.StepAirborne(0,0,false);
        Assert.Equal(TraversalState.Grounded,body.State);
        Assert.InRange(body.HorizontalSpeed,4.99f,5.01f);
        var landing=body.Position;
        Assert.True(body.TryDrive(1,0,true));
        Assert.InRange((body.Position.X-landing.X)*AuthoritativeArena.TickRate,4.99f,5.01f);
    }

    [Fact]
    public void JumpSteeringTurnsGraduallyAndKeepsMomentumWhenInputStops()
    {
        var world=new World();var body=new TraversalBody(7,Map(),world,1,new SpatialPoint(-20,0,0));
        Assert.True(body.TryJump(1,0,true));
        var start=body.Position;
        Assert.Equal(TraversalState.Airborne,body.StepAirborne(0,1,true));
        var first=body.Position;
        Assert.True(first.X>start.X);
        Assert.InRange(first.Z-start.Z,0f,8f/(30f*30f)+.0001f);
        for(int i=0;i<8;i++)body.StepAirborne(0,1,true);
        var turned=body.Position;
        Assert.True(turned.Z>first.Z);
        body.StepAirborne(0,0,false);
        Assert.True(body.Position.Z>turned.Z);
        Assert.InRange(turned.Distance(body.Position),0f,1f);
        world.Clear=false;var before=body.Position;
        Assert.Equal(TraversalState.Interrupted,body.StepAirborne(-1,0,true));
        Assert.Equal(before,body.Position);
    }

}

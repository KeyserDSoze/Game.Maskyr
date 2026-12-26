using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;
public sealed class VerticalHangingTests
{
    private sealed class World:ISpatialTraversalWorld
    {
        public bool TrySweep(int entity,SpatialPoint from,SpatialPoint to)=>true;
        public bool HasSupport(int entity,SpatialPoint point)=>true;
    }
    // A roof five metres up, x 0..6 and z 0..4, with its south and east edges.
    private static readonly HangEdge South=new(1,2,new(0,0,5),new(6,0,5),0,-1,true);
    private static readonly HangEdge East=new(2,2,new(6,0,5),new(6,4,5),1,0,true);
    private static TraversalMap Map(float height=5,params HangEdge[] edges)=>new("hang-study",new SpatialBounds(-40,40,-30,30,-2,18),
        new[]{new WalkSurface(1,-40,40,-30,30,0),new WalkSurface(2,0,6,0,4,height)},Array.Empty<TraversalLink>(),edges);
    private static TraversalBody OnRoof(TraversalMap map,float x=3,Func<int,int,bool>? allow=null)=>
        new(7,map,new World(),2,new SpatialPoint(x,.6f,5),allowSurface:allow);
    private static void Settle(TraversalBody body)
    {
        for(int i=0;i<90&&body.State==TraversalState.Hanging&&!body.Hanging;i++)body.Step();
    }
    private static TraversalBody Hang(TraversalMap map,float x=3,Func<int,int,bool>? allow=null)
    {
        var body=OnRoof(map,x,allow);
        Assert.True(body.TryHangDown(0,0,0,-1));
        Settle(body);
        Assert.True(body.Hanging);
        return body;
    }
    private static void Near(SpatialPoint expected,SpatialPoint actual)=>
        Assert.True(expected.Distance(actual)<.02f,$"expected {expected.X},{expected.Z},{expected.Height} got {actual.X},{actual.Z},{actual.Height}");

    [Fact]
    public void ClimbingDownFromTheEdgeHangsBelowItFacingTheWall()
    {
        var body=OnRoof(Map(edges:South));
        Assert.True(body.TryHangDown(0,0,0,-1));
        Assert.Equal(TraversalState.Hanging,body.State);
        Assert.False(body.Hanging);
        Settle(body);
        Near(new SpatialPoint(3,-HangEdge.Out,5-HangEdge.Drop),body.Position);
        Assert.Equal((0f,1f),body.EdgeFacing);
    }
    [Fact]
    public void ClimbingDownNeedsToHeadForTheEdge()
    {
        var body=OnRoof(Map(edges:South));
        Assert.False(body.TryHangDown(0,0,0,1));
        Assert.False(body.TryHangDown(1,0,0,-1));
        Assert.Equal(TraversalState.Grounded,body.State);
    }
    [Fact]
    public void ShimmyFollowsTheInputAlongTheEdgeAndStopsAtItsEnd()
    {
        var body=Hang(Map(edges:South));
        var start=body.Position;
        for(int i=0;i<30;i++)body.StepHanging(1,0,false);
        Assert.InRange(body.Position.X-start.X,1f,1.2f);
        Assert.Equal(start.Z,body.Position.Z);
        Assert.Equal(start.Height,body.Position.Height);
        // Pushing into the wall or away from it does not slide the hands.
        var held=body.Position;
        for(int i=0;i<10;i++)body.StepHanging(0,1,false);
        Assert.Equal(held,body.Position);
        for(int i=0;i<200;i++)body.StepHanging(1,0,false);
        Assert.Equal(6,body.Position.X,3);
        Assert.True(body.Hanging);
    }
    [Fact]
    public void ShimmyTurnsAnOuterCorner()
    {
        var body=Hang(Map(edges:new[]{South,East}),5);
        for(int i=0;i<200;i++)body.StepHanging(1,0,false);
        Assert.True(body.Hanging);
        Assert.Equal(2,body.Edge!.Value.Id);
        Near(new SpatialPoint(6+HangEdge.Out,0,5-HangEdge.Drop),body.Position);
        Assert.Equal((-1f,0f),body.EdgeFacing);
    }
    [Fact]
    public void PullingUpReturnsToTheFloorAbove()
    {
        var body=Hang(Map(edges:South));
        Assert.True(body.TryClimbUp());
        Settle(body);
        Assert.Equal(TraversalState.Grounded,body.State);
        Assert.Equal(2,body.SurfaceId);
        Assert.Equal(5,body.Position.Height,3);
        Assert.InRange(body.Position.Z,.4f,1.1f);
    }
    [Fact]
    public void PullingUpNeedsAccessToTheFloorAbove()
    {
        bool invited=true;
        var body=Hang(Map(edges:South),allow:(_,to)=>invited||to!=2);
        invited=false;
        Assert.False(body.TryClimbUp());
        Assert.True(body.Hanging);
    }
    private sealed class Crowd:ISpatialTraversalWorld
    {
        public Func<SpatialPoint,bool> Blocked=_=>false;
        public bool TrySweep(int entity,SpatialPoint from,SpatialPoint to)=>!Blocked(to);
        public bool HasSupport(int entity,SpatialPoint point)=>true;
    }
    [Fact]
    public void AMovementOnAWallSaysWhatItIsAndWhereItGoes()
    {
        var body=OnRoof(Map(edges:South));
        var top=body.Position;
        Assert.Null(body.Moving);
        Assert.True(body.TryHangDown(0,0,0,-1));
        var move=body.Moving!.Value;
        Assert.Equal((EdgeMoveKind.Lower,0),(move.Kind,move.Tick));
        Near(top,move.From);
        Near(new SpatialPoint(3,-HangEdge.Out,5-HangEdge.Drop),move.To);
        Assert.InRange(move.Ticks,1,120);
        body.Step();
        Assert.Equal(1,body.Moving!.Value.Tick);
        Settle(body);
        Assert.Null(body.Moving);
        Assert.True(body.TryClimbUp());
        Assert.Equal(EdgeMoveKind.Pull,body.Moving!.Value.Kind);
    }
    [Fact]
    public void ALeapToAHoldIsToldFromTheHoldItLeavesToTheOneItReaches()
    {
        var higher=new HangEdge(3,0,new(0,0,7),new(6,0,7),0,-1,true);
        var body=Hang(Map(edges:new[]{South,higher}));
        var from=body.Position;
        Assert.True(body.TryHop(0,1));
        var move=body.Moving!.Value;
        Assert.Equal(EdgeMoveKind.Leap,move.Kind);
        Near(from,move.From);
        Near(higher.HangAt(3),move.To);
    }
    [Fact]
    public void SpringingUpCatchingAndGoingRoundACornerAreToldApart()
    {
        var low=new HangEdge(1,0,new(0,0,2.8f),new(6,0,2.8f),0,-1,true);
        var spring=new TraversalBody(7,Map(5,low),new World(),1,new SpatialPoint(3,-.9f,0));
        Assert.True(spring.TryReachUp(0,1));
        Assert.Equal(EdgeMoveKind.Reach,spring.Moving!.Value.Kind);

        var edge=new HangEdge(1,2,new(0,0,3),new(6,0,3),0,-1,true);
        var jumper=new TraversalBody(7,Map(3,edge),new World(),1,new SpatialPoint(3,-.9f,0));
        Assert.True(jumper.TryJump(0,1,false));
        for(int i=0;i<30&&jumper.State==TraversalState.Airborne;i++)jumper.StepAirborne(0,1,false);
        Assert.Equal(EdgeMoveKind.Catch,jumper.Moving!.Value.Kind);

        var walker=Hang(Map(edges:new[]{South,East}),5);
        for(int i=0;i<200&&walker.Edge!.Value.Id==1;i++)walker.StepHanging(1,0,false);
        Assert.Equal(EdgeMoveKind.Shimmy,walker.Moving!.Value.Kind);
    }
    [Fact]
    public void BackingOutOfAMovementIsAMovementOfItsOwn()
    {
        var crowd=new Crowd();
        var body=new TraversalBody(7,Map(edges:South),crowd,2,new SpatialPoint(3,.6f,5));
        Assert.True(body.TryHangDown(0,0,0,-1));
        crowd.Blocked=to=>to.Height<4.5f;
        for(int i=0;i<30&&body.Moving is {Kind:EdgeMoveKind.Lower};i++)body.Step();
        Assert.Equal(EdgeMoveKind.Return,body.Moving!.Value.Kind);
        Near(new SpatialPoint(3,.6f,5),body.Moving!.Value.To);
    }
    [Fact]
    public void LettingGoWaitsUntilTheBodyIsSettledOnTheEdge()
    {
        // Half way down the body is still over the roof, where it could neither stand nor fall.
        var body=OnRoof(Map(edges:South));
        Assert.True(body.TryHangDown(0,0,0,-1));
        for(int i=0;i<6;i++)body.Step();
        Assert.False(body.TryReleaseGrip());
        Settle(body);
        Assert.True(body.TryReleaseGrip());
    }
    [Fact]
    public void AMovementSomeoneStepsIntoBacksOutTheWayItCame()
    {
        var crowd=new Crowd();
        var start=new SpatialPoint(3,.6f,5);
        var body=new TraversalBody(7,Map(edges:South),crowd,2,start);
        Assert.True(body.TryHangDown(0,0,0,-1));
        crowd.Blocked=to=>to.Height<4.5f;
        Settle(body);
        Assert.Equal(TraversalState.Grounded,body.State);
        Assert.Equal(2,body.SurfaceId);
        Near(start,body.Position);
        // Pulling up, with someone now standing where the body would arrive.
        crowd.Blocked=_=>false;
        Assert.True(body.TryHangDown(0,0,0,-1));
        Settle(body);
        var held=body.Position;
        Assert.True(body.TryClimbUp());
        crowd.Blocked=to=>to.Z>.2f;
        Settle(body);
        Assert.True(body.Hanging);
        Near(held,body.Position);
    }
    [Fact]
    public void DroppingNeedsAccessToTheFloorItLandsOn()
    {
        var street=new SpatialPoint(3,-2,0);
        Assert.False(OnRoof(Map(edges:South),allow:(_,to)=>to!=1).TryPlunge(street,1));
        Assert.True(OnRoof(Map(edges:South)).TryPlunge(street,1));
    }
    [Fact]
    public void LettingGoFallsToTheStreet()
    {
        var body=Hang(Map(edges:South));
        Assert.True(body.TryReleaseGrip());
        Assert.Equal(TraversalState.Interrupted,body.State);
        for(int i=0;i<90&&body.State!=TraversalState.Grounded;i++)body.TryRecoverFall();
        Assert.Equal(1,body.SurfaceId);
        Assert.Equal(0,body.Position.Height);
    }
    [Fact]
    public void LeapingAwayNeedsInputAwayFromTheWall()
    {
        var body=Hang(Map(edges:South));
        Assert.False(body.TryLeapFromEdge(1,0));
        Assert.True(body.TryLeapFromEdge(0,-1));
        Assert.Equal(TraversalState.Airborne,body.State);
        var start=body.Position;
        for(int i=0;i<6;i++)body.StepAirborne(0,-1,true);
        Assert.True(body.Position.Z<start.Z-.5f);
    }
    [Fact]
    public void AJumpTowardAWallCatchesAnEdgeInReach()
    {
        var edge=new HangEdge(1,2,new(0,0,3),new(6,0,3),0,-1,true);
        var body=new TraversalBody(7,Map(3,edge),new World(),1,new SpatialPoint(3,-.9f,0));
        Assert.True(body.TryJump(0,1,false));
        for(int i=0;i<30&&body.State==TraversalState.Airborne;i++)body.StepAirborne(0,1,false);
        Assert.Equal(TraversalState.Hanging,body.State);
        Settle(body);
        Near(new SpatialPoint(3,-HangEdge.Out,3-HangEdge.Drop),body.Position);
    }
    [Fact]
    public void AJumpWithoutInputTowardTheWallDoesNotCatch()
    {
        var edge=new HangEdge(1,2,new(0,0,3),new(6,0,3),0,-1,true);
        var body=new TraversalBody(7,Map(3,edge),new World(),1,new SpatialPoint(3,-.9f,0));
        Assert.True(body.TryJump(0,0,false));
        for(int i=0;i<60&&body.State==TraversalState.Airborne;i++)body.StepAirborne(0,0,false);
        Assert.Equal(TraversalState.Grounded,body.State);
    }
    [Fact]
    public void LettingGoOfAnyDistrictEdgeEndsBackOnSomethingSolid()
    {
        // The match's own world: masonry and the solid stair flights.
        var district=VerticalDistrict.CreateV3();var world=new VerticalStairWorld(district,new SpatialBlockoutWorld(district));
        var stuck=new List<int>();int tried=0;
        Assert.True(world.Register(7,district.Roster.Spawns[0].Position));
        foreach(var edge in district.HangEdges)
            foreach(float at in new[]{0f,edge.Length/2,edge.Length})
            {
                var top=edge.TopAt(at,.5f);
                if(!district.Map.Contains(edge.Surface,top)||!world.TryPlace(7,top))continue;
                var body=new TraversalBody(7,district.Map,world,edge.Surface,top,clear:district.ClearForBody);
                if(!body.TryHangDown(edge.OutwardX,edge.OutwardZ,edge.OutwardX,edge.OutwardZ))continue;
                Settle(body);
                if(!body.TryReleaseGrip())continue;
                tried++;
                // A fall may end on stair treads, which the body then walks off.
                for(int i=0;i<200&&body.State==TraversalState.Interrupted;i++)body.TryRecoverFall();
                if(body.State==TraversalState.Interrupted)stuck.Add(edge.Id);
            }
        Assert.True(tried>500,$"only {tried} drops");
        Assert.True(stuck.Count==0,"stuck below edges "+string.Join(",",stuck.Distinct()));
    }
    // Jumps that used to leave the body in mid air (#285): off the rim of a roof,
    // and onto the sloped cover of an enclosed stairwell.
    [Theory]
    [InlineData(17.77f,-8.19f,11.5f,0,-1)]
    [InlineData(-38.03f,21.51f,3.6f,1,0)]
    [InlineData(-7.43f,32.31f,3.6f,1,0)]
    [InlineData(-24.53f,7.11f,7.2f,1,0)]
    public void EveryJumpEndsStandingOnSomething(float px,float pz,float height,float x,float z)
    {
        var district=VerticalDistrict.CreateV3();
        var world=new VerticalStairWorld(district,new SpatialBlockoutWorld(district));
        var start=new SpatialPoint(px,pz,height);
        Assert.True(world.Register(7,district.Roster.Spawns[0].Position));
        Assert.True(world.TryPlace(7,start));
        var floor=district.Surfaces.First(s=>district.Map.Contains(s.Id,start));
        var body=new TraversalBody(7,district.Map,world,floor.Id,start);
        Assert.True(body.TryJump(x,z,true));
        for(int i=0;i<150&&body.State!=TraversalState.Grounded;i++)
        {
            if(body.State==TraversalState.Airborne)body.StepAirborne(x,z,true,false);
            else if(body.State==TraversalState.Interrupted)body.TryRecoverFall();
            else body.Step();
        }
        Assert.Equal(TraversalState.Grounded,body.State);
    }
    [Fact]
    public void DistrictEdgesLeaveRoomForTheHangingBodyAndAFloorAbove()
    {
        var district=VerticalDistrict.CreateV3();
        Assert.True(district.HangEdges.Count>=100,$"only {district.HangEdges.Count} edges");
        Assert.Equal(district.HangEdges.Count,district.HangEdges.Select(e=>e.Id).Distinct().Count());
        foreach(var edge in district.HangEdges)
        {
            Assert.True(edge.Length>=.39f);
            foreach(float at in new[]{0f,edge.Length/2,edge.Length})
            {
                var hang=edge.HangAt(at);
                Assert.True(district.ClearForBody(hang,hang),$"edge {edge.Id} is blocked");
                Assert.True(hang.Height>=.25f);
            }
            Assert.Contains(district.Surfaces,s=>s.Id==edge.Surface&&Math.Abs(s.Height-edge.A.Height)<.01f);
        }
        // Roofs, balconies and the noble house all offer somewhere to hang.
        Assert.Contains(district.HangEdges,e=>e.A.Height>=6);
        Assert.Contains(district.HangEdges,e=>e.A.Height<4);
        Assert.Contains(district.HangEdges,e=>Math.Abs(e.A.Height-VerticalPalazzo.Upper)<.01f&&e.Surface>=40000);
    }
}

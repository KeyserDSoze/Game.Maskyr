using System.Linq;
using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class SocialJourneyTests
{
    private static Dictionary<int,SocialPresence> Bodies(int n)=>Enumerable.Range(1,n)
        .ToDictionary(i=>i,i=>new SocialPresence(i,new SpatialPoint((i-1)*.7f,0,0),1,true));

    [Fact]
    public void JoiningAddsASeatWithoutDisplacingAnyone()
    {
        var g=new SocialGroups(7);
        Assert.True(g.Create(new[]{1,2,3},new SpatialPoint(1,0,0),1,false));
        var bodies=Bodies(5);
        Assert.True(g.Toggle(4,2,bodies,(_,_)=>true,0));
        Assert.True(g.Toggle(5,2,bodies,(_,_)=>true,1));
        for(int i=1;i<=5;i++)
        {
            Assert.True(g.TryDescribe(i,out int group,out int size,out _));
            Assert.Equal(5,size);
            Assert.True(g.TryDescribe(1,out int first,out _,out _));
            Assert.Equal(first,group);
        }
        Assert.True(g.Toggle(4,0,bodies,(_,_)=>true,2));
        Assert.False(g.Contains(4));
        Assert.True(g.TryDescribe(1,out _,out int remaining,out _));
        Assert.Equal(4,remaining);
    }

    [Fact]
    public void ExistingPositionsAreUsedToAvoidCrossingTheFormation()
    {
        var layout=new SocialGroups(9);
        var center=new SpatialPoint(0,0,0);
        Assert.True(layout.Create(new[]{1,2,3,4},center,1,false));
        var bodies=new Dictionary<int,SocialPresence>();
        for(int id=1;id<=4;id++)
        {
            Assert.True(layout.TryGoal(5-id,0,out var position));
            bodies[id]=new SocialPresence(id,position,1,true);
        }
        var actual=new SocialGroups(9);
        Assert.True(actual.Create(new[]{1,2,3,4},center,1,false,0,bodies));
        for(int id=1;id<=4;id++)
        {
            Assert.True(actual.TryGoal(id,0,out var goal));
            Assert.InRange(goal.Distance(bodies[id].Position),0f,.001f);
        }
    }

    [Fact]
    public void FiveSplitIntoTwoAndThreeWithoutLosingMembers()
    {
        var g=new SocialGroups(17);
        var bodies=Bodies(5);
        Assert.True(g.Create(new[]{1,2,3,4,5},new SpatialPoint(1.4f,0,0),1,false));
        bool split=false;
        for(int tick=0;tick<15000&&!split;tick++)
        {
            g.Advance(tick,bodies);
            foreach(int id in bodies.Keys.ToArray())
                if(g.TryGoal(id,tick,out var goal))bodies[id]=new SocialPresence(id,goal,1,true);
            var sizes=bodies.Keys.Select(id=>g.TryDescribe(id,out _,out int size,out _)?size:0).ToArray();
            split=sizes.Count(x=>x==2)==2&&sizes.Count(x=>x==3)==3;
        }
        Assert.True(split);
    }

    [Fact]
    public void ResidentsWalkStopAndVisitShopsAlongClearRoutes()
    {
        var d=VerticalDistrict.CreateV3();var g=new SocialGroups(4,d);
        var center=new SpatialPoint(0,-9,0);
        var bodies=new[]{1,2}.ToDictionary(i=>i,i=>new SocialPresence(i,
            new SpatialPoint(center.X+(i==1?-1:1),center.Z,0),1,true));
        Assert.True(g.Create(new[]{1,2},center,1,true));
        bool walk=false,talk=false,browse=false;
        for(int tick=0;tick<20000&&!browse;tick++)
        {
            g.Advance(tick,bodies);
            if(g.TryDescribe(1,out _,out _,out var phase))
            {
                walk|=phase==SocialPhase.Walking;talk|=phase==SocialPhase.Talking;browse|=phase==SocialPhase.Browsing;
            }
            foreach(int id in bodies.Keys.ToArray())
                if(g.TryGoal(id,tick,out var goal))
                {
                    Assert.True(d.Map.Contains(1,goal));
                    if(tick%30==0)
                        Assert.DoesNotContain(d.Boxes,box=>SpatialBlockoutWorld.Segment(goal,goal,box,
                            SpatialBlockoutWorld.Radius,SpatialBlockoutWorld.Height));
                    bodies[id]=new SocialPresence(id,goal,1,true);
                }
        }
        Assert.True(walk);Assert.True(talk);Assert.True(browse);
    }

    [Fact]
    public void AStationaryMemberCannotFreezeTheWalkIndefinitely()
    {
        var g=new SocialGroups(5);var bodies=Bodies(3);
        Assert.True(g.Create(new[]{1,2,3},new SpatialPoint(.7f,0,0),1,true,0,bodies));
        for(int tick=0;tick<6000&&g.Contains(3);tick++)
        {
            g.Advance(tick,bodies);
            foreach(int id in new[]{1,2})
                if(g.TryGoal(id,tick,out var goal))bodies[id]=new SocialPresence(id,goal,1,true);
        }
        Assert.False(g.Contains(3));
        Assert.True(g.Contains(1));Assert.True(g.Contains(2));
    }

    [Fact]
    public void FullGroupSplitsToAdmitWithoutReplacingAnyone()
    {
        var g=new SocialGroups(2);var bodies=Bodies(6);
        Assert.True(g.Create(new[]{1,2,3,4,5},new SpatialPoint(1.4f,0,0),1,false));
        bodies[6]=new SocialPresence(6,new SpatialPoint(-.7f,0,0),1,true);
        Assert.True(g.Toggle(6,1,bodies,(_,_)=>true,0));
        Assert.All(Enumerable.Range(1,6),id=>Assert.True(g.Contains(id)));
        Assert.True(g.TryDescribe(1,out int a,out int size,out _));
        Assert.InRange(size,3,4);
        Assert.True(g.TryDescribe(6,out int b,out _,out _));Assert.Equal(a,b);
    }

    [Fact]
    public void InvalidOrStalledMembersLeaveWithoutMovingOthers()
    {
        var g=new SocialGroups();
        var bodies=Bodies(3);
        Assert.True(g.Create(new[]{1,2,3},new SpatialPoint(.7f,0,0),1,false));
        for(int tick=0;tick<=SocialGroups.StallTicks;tick++)g.ReportSteering(1,tick,true);
        Assert.False(g.Contains(1));Assert.True(g.Contains(2));Assert.True(g.Contains(3));
        Assert.False(g.Toggle(1,2,bodies,(_,_)=>true,91));
        bodies[2]=new SocialPresence(2,new SpatialPoint(0,0,3),2,true);
        g.Advance(92,bodies);
        Assert.False(g.Contains(2));Assert.False(g.Contains(3));
    }

    [Fact]
    public void SteppingAroundAnObstacleUsesBoundedSweeps()
    {
        var attempts=new System.Collections.Generic.List<(float X,float Z)>();
        Assert.True(SocialSteering.TryStep(new SpatialPoint(0,0,0),new SpatialPoint(1,0,0),1,
            (x,z)=>{attempts.Add((x,z));return attempts.Count==2;}));
        Assert.Equal(2,attempts.Count);
        Assert.All(attempts,p=>Assert.InRange(p.X*p.X+p.Z*p.Z,0f,1.00001f));
    }

    [Fact]
    public void PiazzaSeedsAllSizesAndKeepsBalancedAppearancePool()
    {
        var groups=VerticalDistrict.CreateV3().Roster.Groups;
        Assert.Equal(new[]{2,3,4,5},groups.Select(g=>g.Length).OrderBy(n=>n).ToArray());
        var values=CrowdPalette.Create(new[]{0,1,2,3},12,8,24,44);
        var before=values.OrderBy(x=>x).ToArray();
        CrowdPalette.ArrangeFormations(values,groups,44);
        Assert.Equal(before,values.OrderBy(x=>x).ToArray());
        Assert.Contains(groups,g=>g.Select(i=>values[i]).Distinct().Count()>1);
        Assert.Contains(groups,g=>g.Select(i=>values[i]).Distinct().Count()<g.Length);
    }

    [Fact]
    public void OpenStreetsUseTwoLanesAndNarrowPassagesUseSingleFile()
    {
        var left=SocialFormation.Offset(1,5,1);
        var right=SocialFormation.Offset(2,5,1);
        Assert.True(Math.Abs(left.Side-right.Side)>1);
        var previous=SocialFormation.Offset(0,5,0);
        for(int i=1;i<5;i++)
        {
            var next=SocialFormation.Offset(i,5,0);
            Assert.Equal(0f,next.Side);
            Assert.InRange(next.Lag-previous.Lag,.9f,1.1f);
            previous=next;
        }
    }

    [Fact]
    public void StrollingAcceleratesAndBrakesWithinTheRequestedLimits()
    {
        var district=VerticalDistrict.Create();var world=new SpatialBlockoutWorld(district);
        var start=new SpatialPoint(0,-10,0);
        Assert.True(world.Register(1,start));
        var body=new TraversalBody(1,district.Map,world,1,start);
        body.TryStroll(1,0,1.5f,3,6);
        Assert.InRange(body.HorizontalSpeed,.099f,.101f);
        for(int i=0;i<20;i++)body.TryStroll(1,0,1.5f,3,6);
        Assert.InRange(body.HorizontalSpeed,1.49f,1.51f);
        body.TryStroll(0,0,1.5f,3,6);
        Assert.InRange(body.HorizontalSpeed,1.29f,1.31f);
        for(int i=0;i<15;i++)body.TryStroll(0,0,1.5f,3,6);
        Assert.InRange(body.HorizontalSpeed,0f,.001f);
    }

    [Fact]
    public void TurningIsBoundedAndUsesTheShortArc()
    {
        var turned=SocialLocomotion.Turn(0,1,1,0,1f/30);
        Assert.True(turned.X>0);
        Assert.InRange((float)Math.Atan2(turned.X,turned.Z),0f,.094f);
        var wrap=SocialLocomotion.Turn(.01f,-1,-.01f,-1,1f/30);
        Assert.True(wrap.Z<0);
        Assert.InRange(Math.Abs(wrap.X),0f,.011f);
    }

    [Fact]
    public void StrollingCannotPassThroughTheDistrictBoundary()
    {
        var district=VerticalDistrict.Create();var world=new SpatialBlockoutWorld(district);
        var start=new SpatialPoint(0,-28.8f,0);
        Assert.True(world.Register(1,start));
        var body=new TraversalBody(1,district.Map,world,1,start);
        for(int i=0;i<100;i++)body.TryStroll(0,-1,1.6f,3,6);
        Assert.InRange(body.Position.Z,-29.41f,-29f);
        Assert.InRange(body.HorizontalSpeed,0f,.001f);
    }

    [Fact]
    public void SocialProfilesStayWithinWalkingLimits()
    {
        for(int id=1;id<=100;id++)
        {
            var p=SocialLocomotion.Profile(id);
            Assert.InRange(p.Speed,1.45f,1.65f);
            Assert.InRange(p.Acceleration,2.8f,3.6f);
            Assert.InRange(p.Deceleration,5f,6f);
            Assert.Equal(p,SocialLocomotion.Profile(id));
        }
    }

    [Fact]
    public void TrackingAMovingSlotRetainsItsVelocityAtZeroPositionError()
    {
        var input=SocialLocomotion.Desired(0,0,1.3f,0,1.6f);
        Assert.InRange(input.X,.811f,.814f);
        Assert.Equal(0f,input.Z);
        var capped=SocialLocomotion.Desired(20,20,1.3f,0,1.6f);
        Assert.InRange(capped.X*capped.X+capped.Z*capped.Z,.9999f,1.0001f);
    }

    [Fact]
    public void ClearWalkKeepsItsVelocity()
    {
        var result=SocialAvoidance.Choose(1,new SpatialPoint(0,0,0),1,1,0,1.6f,
            new[]{new SocialNeighbor(2,1,new SpatialPoint(0,3,0),0,0)},0);
        Assert.InRange(result.X,.999f,1.001f);
        Assert.InRange(Math.Abs(result.Z),0f,.001f);
        Assert.Equal(0,result.Side);
    }

    [Theory]
    [InlineData(-1.6f,0f)]
    [InlineData(0f,0f)]
    public void WalkerYieldsBeforeContactWithAnOncomingOrStationaryBody(float vx,float vz)
    {
        var neighbors=new[]{new SocialNeighbor(2,1,new SpatialPoint(1.7f,0,0),vx,vz)};
        var result=SocialAvoidance.Choose(1,new SpatialPoint(0,0,0),1,1,0,1.6f,neighbors,0);
        Assert.True(Math.Abs(result.Z)>.05f||result.X<.9f);
        Assert.InRange(result.X*result.X+result.Z*result.Z,0f,1.001f);
        Assert.Equal(result,SocialAvoidance.Choose(1,new SpatialPoint(0,0,0),1,1,0,1.6f,neighbors,0));
    }

    [Fact]
    public void CrossingTrafficIsConsideredOnlyOnTheSameSurface()
    {
        var p=new SpatialPoint(0,0,0);
        var crossing=new SocialNeighbor(2,1,new SpatialPoint(.8f,-.8f,0),0,1.6f);
        var above=new SocialNeighbor(3,2,new SpatialPoint(.8f,-.8f,3),0,1.6f);
        var a=SocialAvoidance.Choose(1,p,1,1,0,1.6f,new[]{crossing},1);
        var b=SocialAvoidance.Choose(1,p,1,1,0,1.6f,new[]{above},1);
        Assert.True(Math.Abs(a.Z)>.05f||a.X<.9f);
        Assert.InRange(b.X,.999f,1.001f);
        Assert.InRange(Math.Abs(b.Z),0f,.001f);
    }

    [Fact]
    public void MovingApartDoesNotForceAnUnnecessaryDetour()
    {
        var result=SocialAvoidance.Choose(1,new SpatialPoint(0,0,0),1,1,0,1.6f,
            new[]{new SocialNeighbor(2,1,new SpatialPoint(-.9f,0,0),-1.6f,0)},0);
        Assert.InRange(result.X,.999f,1.001f);
        Assert.InRange(Math.Abs(result.Z),0f,.001f);
    }
}

public sealed class SocialInteractionTests
{
    [Fact]
    public void CohesionUsesTheGroupCenterAndBoundsTheCorrection()
    {
        var self=new SpatialPoint(0,0,0);
        var force=SocialCohesion.Compute(self,new[]{new SpatialPoint(4,0,0)});
        Assert.InRange(force.X,.30f,.35f);
        Assert.InRange(Math.Abs(force.Z),0f,.0001f);
        var balanced=SocialCohesion.Compute(self,new[]{new SpatialPoint(-2,0,0),new SpatialPoint(2,0,0)});
        Assert.InRange(Math.Abs(balanced.X)+Math.Abs(balanced.Z),0f,.0001f);
        var distant=SocialCohesion.Compute(self,new[]{new SpatialPoint(100,0,0)});
        Assert.InRange(distant.X,0f,.35001f);
        Assert.Equal((0f,0f),SocialCohesion.Compute(self,new[]{new SpatialPoint(float.NaN,0,0)}));
    }

    [Fact]
    public void OneStragglerDoesNotFreezeEveryone()
    {
        Assert.Equal(1f,SocialLocomotion.GroupPace(new[]{.3f,.4f,3.9f}));
        Assert.InRange(SocialLocomotion.GroupPace(new[]{2f,2.5f,3f}),0f,.99f);
        Assert.Equal(0f,SocialLocomotion.GroupPace(new[]{4f,4f}));
    }

    [Fact]
    public void IndividualOffsetsAreBoundedContinuousAndNarrowInDoorways()
    {
        var a=SocialFormation.Individual(7,4f,1f);
        var b=SocialFormation.Individual(8,4f,1f);
        var next=SocialFormation.Individual(7,4.01f,1f);
        Assert.NotEqual(a,b);
        Assert.InRange(Math.Abs(a.Side),0f,.14f);
        Assert.InRange(Math.Abs(a.Lag),0f,.22f);
        Assert.InRange(Math.Abs(a.Side-next.Side)+Math.Abs(a.Lag-next.Lag),0f,.01f);
        Assert.Equal(0f,SocialFormation.Individual(7,4f,0f).Side);
    }

    [Fact]
    public void ConversationHasQuietGapsAndIndividualGlances()
    {
        var speakers=Enumerable.Range(0,1500).Select(t=>SocialConversation.Speaker(17,4,t)).ToArray();
        Assert.Contains(-1,speakers);
        for(int i=0;i<4;i++)Assert.Contains(i,speakers);
        var looks=Enumerable.Range(0,500).Select(t=>SocialConversation.LookAngle(7,t)).ToArray();
        Assert.Contains(looks,x=>Math.Abs(x)>10);
        Assert.Contains(looks,x=>x==0);
        Assert.All(looks,x=>Assert.InRange(x,-22f,22f));
        Assert.True(looks.Where((angle,t)=>angle!=SocialConversation.LookAngle(8,t)).Any());
    }
}

public sealed class SocialInteractionIntegrationTests
{
    [Fact]
    public void BorrowedSeatReturnsToTheNearbyResident()
    {
        var g=new SocialGroups(21);
        var bodies=Enumerable.Range(1,3).ToDictionary(id=>id,id=>new SocialPresence(id,
            new SpatialPoint((id-2)*.7f,0,0),1,true));
        Assert.True(g.Create(new[]{1,2},new SpatialPoint(0,0,0),1,false,0,bodies));
        Assert.True(g.TrySubstitute(3,2,bodies,(a,b)=>true,1));
        Assert.True(g.Contains(3));
        Assert.False(g.Contains(2));
        g.Disengage(3,2,bodies);
        Assert.True(g.Contains(2));
        Assert.False(g.Contains(3));
    }

    [Fact]
    public void BorrowedSeatCanReturnAfterALongVisit()
    {
        var g=new SocialGroups(21);
        var bodies=Enumerable.Range(1,3).ToDictionary(id=>id,id=>new SocialPresence(id,
            new SpatialPoint((id-2)*.7f,0,0),1,true));
        Assert.True(g.Create(new[]{1,2},new SpatialPoint(0,0,0),1,false,0,bodies));
        Assert.True(g.TrySubstitute(3,2,bodies,(a,b)=>true,1));
        g.Advance(602,bodies);
        Assert.True(g.Contains(3));
        Assert.False(g.Toggle(2,1,bodies,(a,b)=>true,602));
        g.Disengage(3,603,bodies);
        Assert.True(g.Contains(2));
        Assert.False(g.Contains(3));
    }

    [Fact]
    public void AnAlreadyBorrowedSeatCannotBeSubstitutedAgain()
    {
        var g=new SocialGroups(21);
        var bodies=Enumerable.Range(1,4).ToDictionary(id=>id,id=>new SocialPresence(id,
            new SpatialPoint((id-2)*.5f,0,0),1,true));
        Assert.True(g.Create(new[]{1,2},new SpatialPoint(0,0,0),1,false,0,bodies));
        Assert.True(g.TrySubstitute(3,2,bodies,(a,b)=>true,1));
        Assert.False(g.TrySubstitute(4,3,bodies,(a,b)=>true,2));
        g.Disengage(3,3,bodies);
        Assert.True(g.Contains(2));
        Assert.False(g.Contains(4));
    }

    [Fact]
    public void RemovingAVisitorReleasesTheDisplacedResident()
    {
        var g=new SocialGroups(21);
        var bodies=Enumerable.Range(1,3).ToDictionary(id=>id,id=>new SocialPresence(id,
            new SpatialPoint((id-2)*.7f,0,0),1,true));
        Assert.True(g.Create(new[]{1,2},new SpatialPoint(0,0,0),1,false,0,bodies));
        Assert.True(g.TrySubstitute(3,2,bodies,(a,b)=>true,1));
        g.Remove(3,2);
        Assert.True(g.Toggle(2,1,bodies,(a,b)=>true,2));
    }

    [Fact]
    public void RemovingAMemberStartsGatheringAtTheCurrentTime()
    {
        var g=new SocialGroups(21);
        var bodies=Enumerable.Range(1,3).ToDictionary(id=>id,id=>new SocialPresence(id,
            new SpatialPoint((id-2)*.7f,0,0),1,true));
        Assert.True(g.Create(new[]{1,2,3},new SpatialPoint(0,0,0),1,false,500,bodies));
        g.Remove(3,500);
        g.Advance(501,bodies);
        Assert.True(g.TryDescribe(1,out _,out _,out var phase));
        Assert.Equal(SocialPhase.Gathering,phase);
    }

    [Fact]
    public void WalkingGroupExposesBoundedCohesionAndContinuousGoals()
    {
        var g=new SocialGroups(21);
        var bodies=Enumerable.Range(1,3).ToDictionary(id=>id,id=>new SocialPresence(id,
            new SpatialPoint((id-2)*.7f,0,0),1,true));
        Assert.True(g.Create(new[]{1,2,3},new SpatialPoint(0,0,0),1,true,0,bodies));
        bool walking=false;
        for(int tick=0;tick<800;tick++)
        {
            g.Advance(tick,bodies);
            foreach(int id in bodies.Keys.ToArray())
            {
                if(g.TryVelocity(id,out _,out _))
                {
                    walking=true;
                    Assert.True(g.TryCohesion(id,bodies,out float x,out float z));
                    Assert.InRange((float)Math.Sqrt(x*x+z*z),0f,.35001f);
                }
                if(g.TryGoal(id,tick,out var goal))bodies[id]=new SocialPresence(id,goal,1,true);
            }
        }
        Assert.True(walking);
    }
}

public sealed class SocialSpacingTests
{
    [Fact]
    public void ConversationSeatsAreNotAnEvenCircle()
    {
        var g=new SocialGroups(14);
        Assert.True(g.Create(new[]{1,2,3,4},new SpatialPoint(0,0,0),1,false));
        var radii=new List<float>();
        for(int id=1;id<=4;id++)
        {
            Assert.True(g.TryGoal(id,0,out var p));
            radii.Add((float)Math.Sqrt(p.X*p.X+p.Z*p.Z));
        }
        Assert.True(radii.Max()-radii.Min()>.01f);
        Assert.All(radii,r=>Assert.InRange(r,.98f,1.14f));
    }
}

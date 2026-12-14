using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class CrowdRoutineTests
{
    [Fact]
    public void SeededPersonalPaceAndPausesAreReproducibleAndBounded()
    {
        var a=new CrowdRoutine(42,1);var b=new CrowdRoutine(42,1);
        Assert.Equal(a.Pace,b.Pace);
        Assert.InRange(a.Pace,.36f,.58f);
        for(int i=0;i<100;i++)
        {
            int pause=a.ArrivalPauseTicks(new ArenaPoint(0,3));
            Assert.Equal(pause,b.ArrivalPauseTicks(new ArenaPoint(0,3)));
            Assert.InRange(pause,0,90);
        }
        Assert.NotEqual(a.Pace,new CrowdRoutine(42,2).Pace);
    }

    [Fact]
    public void LandmarkCellsEncourageMoreStopsThanOrdinaryRouteCells()
    {
        var a=new CrowdRoutine(17,5);var b=new CrowdRoutine(17,5);
        int near=0,far=0;
        for(int i=0;i<100;i++)
        {
            near+=a.ArrivalPauseTicks(new ArenaPoint(0,3))>0?1:0;
            far+=b.ArrivalPauseTicks(new ArenaPoint(0,-8))>0?1:0;
        }
        Assert.True(near>far);
        Assert.True(near>0);
    }

    [Fact]
    public void CrowdShowsBothMotionAndPausesWithoutNewPublicRoleFields()
    {
        var arena=new AuthoritativeArena(new[]{1,2,3,4},24,19,30);
        var players=Enumerable.Range(1,4).Select(s=>arena.PrivateFor(s).EntityId).ToHashSet();
        bool moving=false,stopped=false,resumed=false;
        var paused=new HashSet<int>();
        for(int i=0;i<300;i++)
        {
            arena.Step();
            foreach(var e in arena.PublicSnapshot().Where(e=>!players.Contains(e.EntityId)))
            {
                if(e.Speed>.1f){moving=true;if(paused.Contains(e.EntityId))resumed=true;}
                else if(i>30){stopped=true;paused.Add(e.EntityId);}
            }
        }
        Assert.True(moving&&stopped&&resumed);
        Assert.DoesNotContain(typeof(ArenaEntity).GetFields(),f=>f.Name.Contains("routine",StringComparison.OrdinalIgnoreCase)||f.Name.Contains("pause",StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void IndividualJourneysRemainDeterministicDespiteOtherAgentsAndDwellDraws()
    {
        var grid=new CrowdNavigationGrid();
        var a=new CrowdRoutine(42,8);var b=new CrowdRoutine(42,8);var unrelated=new CrowdRoutine(42,9);
        var point=grid.PlanSpawns(1,11)[0];var previous=point;
        var destinations=new HashSet<int>();
        for(int i=0;i<200;i++)
        {
            unrelated.NextWaypoint(grid,point,previous);
            if(i%2==0)a.ArrivalPauseTicks(point);
            var next=a.NextWaypoint(grid,point,previous);
            Assert.Equal(next,b.NextWaypoint(grid,point,previous));
            Assert.Equal(a.DestinationIndex,b.DestinationIndex);
            Assert.Contains(next,grid.Neighbours(point));
            destinations.Add(a.DestinationIndex);
            previous=point;point=next;
        }
        Assert.True(destinations.Count>1);
    }

    [Fact]
    public void BlockedWaypointRecoveryAvoidsBlockedEdgeAndReplans()
    {
        var grid=new CrowdNavigationGrid();var routine=new CrowdRoutine(19,1);
        var point=new ArenaPoint(0,-5);
        var blocked=routine.NextWaypoint(grid,point,point);
        var alternate=routine.RecoverWaypoint(grid,point,blocked);
        Assert.Contains(alternate,grid.Neighbours(point));
        Assert.NotEqual(blocked,alternate);
        Assert.Equal(-1,routine.DestinationIndex);
        Assert.Contains(routine.NextWaypoint(grid,alternate,point),grid.Neighbours(alternate));
        Assert.InRange(routine.DestinationIndex,0,grid.LandmarkCount-1);
    }


    [Theory]
    [InlineData(0,1.0f)]
    [InlineData(1,.85f)]
    [InlineData(2,.70f)]
    [InlineData(3,.55f)]
    [InlineData(100,.55f)]
    public void CongestionPaceIsBoundedAndChangesGradually(int count,float expected)
    {
        Assert.Equal(expected,CrowdCongestion.TargetScale(count),5);
        var routine=new CrowdRoutine(7,1);
        float previous=1;
        for(int tick=0;tick<30;tick++)
        {
            float pace=routine.PaceForDensity(count);
            float scale=pace/routine.Pace;
            Assert.InRange(scale,.55f-.00001f,1.00001f);
            Assert.InRange(previous-scale,-.00001f,.02501f);
            previous=scale;
        }
        Assert.Equal(expected,previous,5);
        for(int tick=0;tick<30;tick++)routine.PaceForDensity(0);
        Assert.Equal(routine.Pace,routine.PaceForDensity(0),5);
    }

    [Fact]
    public void OccupancyCountsVisibleBodiesWithoutIdentityOrAppearanceBias()
    {
        var occupancy=new CrowdCongestion();
        occupancy.Add(new ArenaEntity(1,0,1.2f,2.1f,0,1,1,true));
        occupancy.Add(new ArenaEntity(99,3,1.4f,2.4f,1,0,0,true));
        occupancy.Add(new ArenaEntity(2,2,1.4f,2.4f,1,0,0,false));
        occupancy.Add(new ArenaEntity(3,1,2.6f,2.4f,1,0,0,true));
        Assert.Equal(2,occupancy.Count(new ArenaPoint(1,2)));
        Assert.Equal(1,occupancy.Count(new ArenaPoint(3,2)));
        Assert.Equal(0,occupancy.Count(new ArenaPoint(2,2)));
        occupancy.Clear();
        Assert.Equal(0,occupancy.Count(new ArenaPoint(1,2)));
    }

    [Fact]
    public void DenseCrowdRemainsDeterministicWithNoNewPublicFields()
    {
        var first=new AuthoritativeArena(new[]{1,2,3,4},300,5,30);
        var second=new AuthoritativeArena(new[]{1,2,3,4},300,5,30);
        for(int i=0;i<180;i++)
        {
            first.Step();second.Step();
        }
        var snapshot=first.PublicSnapshot();
        Assert.Equal(304,snapshot.Length);
        Assert.Equal(snapshot,second.PublicSnapshot());
        Assert.All(snapshot,e=>Assert.InRange(e.Speed,0,3.21f));
        Assert.DoesNotContain(typeof(ArenaEntity).GetFields(),f=>f.Name.Contains("density",StringComparison.OrdinalIgnoreCase)||
            f.Name.Contains("goal",StringComparison.OrdinalIgnoreCase)||f.Name.Contains("congestion",StringComparison.OrdinalIgnoreCase));
    }


    [Fact]
    public void SeededRoutineStylesVaryPaceAndDwellWithoutChangingRouteStream()
    {
        var seen=new HashSet<CrowdRoutineStyle>();
        for(int ordinal=0;ordinal<90;ordinal++)
        {
            var a=new CrowdRoutine(129,ordinal);var b=new CrowdRoutine(129,ordinal);
            Assert.Equal(a.Style,b.Style);Assert.Equal(a.Pace,b.Pace);
            seen.Add(a.Style);
            var expected=a.Style switch
            {
                CrowdRoutineStyle.Commuter=>(.46f,.58f,45),
                CrowdRoutineStyle.Visitor=>(.40f,.54f,75),
                _=>(.36f,.48f,90)
            };
            Assert.InRange(a.Pace,expected.Item1,expected.Item2);
            for(int j=0;j<20;j++)
            {
                int pause=a.ArrivalPauseTicks(new ArenaPoint(0,3));
                Assert.Equal(pause,b.ArrivalPauseTicks(new ArenaPoint(0,3)));
                Assert.InRange(pause,0,expected.Item3);
            }
        }
        Assert.Equal(3,seen.Count);
        Assert.Equal(.18,CrowdRoutine.LandmarkPauseChance(CrowdRoutineStyle.Commuter));
        Assert.Equal(.32,CrowdRoutine.LandmarkPauseChance(CrowdRoutineStyle.Visitor));
        Assert.Equal(.50,CrowdRoutine.LandmarkPauseChance(CrowdRoutineStyle.Browser));
    }


    [Fact]
    public void FixedOccupancyGridHandlesAllBoundaryCellsAndNeverCountsOutsideOrHiddenBodies()
    {
        var grid=new CrowdCongestion();
        for(int x=-12;x<=12;x++)
        for(int z=-10;z<=10;z++)
            grid.Add(new ArenaPoint(x,z),true);
        for(int x=-12;x<=12;x++)
        for(int z=-10;z<=10;z++)
            Assert.Equal(1,grid.Count(new ArenaPoint(x,z)));
        grid.Add(new ArenaPoint(-12.01f,0),true);
        grid.Add(new ArenaPoint(0,10.01f),true);
        grid.Add(new ArenaPoint(float.NaN,0),true);
        grid.Add(new ArenaPoint(0,0),false);
        Assert.Equal(1,grid.Count(new ArenaPoint(-12,0)));
        Assert.Equal(1,grid.Count(new ArenaPoint(0,10)));
        Assert.Equal(1,grid.Count(new ArenaPoint(0,0)));
        Assert.Equal(0,grid.Ahead(new ArenaPoint(.2f,.2f),new ArenaPoint(0,0)));
        Assert.Equal(1,grid.Ahead(new ArenaPoint(.2f,.2f),new ArenaPoint(1,0)));
        grid.Clear();
        for(int x=-12;x<=12;x++)
        for(int z=-10;z<=10;z++)
            Assert.Equal(0,grid.Count(new ArenaPoint(x,z)));
    }


    [Fact]
    public void SocialPairsHaveDistinctReachableAnchorsAndBoundedMembership()
    {
        var grid=new CrowdNavigationGrid();
        var points=grid.PlanSpawns(300,42);
        var plans=CrowdSocialPlanner.Plan(grid,points,42);
        Assert.NotEmpty(plans);
        Assert.InRange(plans.Length,1,6);
        Assert.Equal(plans,CrowdSocialPlanner.Plan(grid,points,42));
        Assert.Equal(plans.Length*2,plans.SelectMany(p=>new[]{p.First,p.Second}).Distinct().Count());
        Assert.Equal(plans.Length,plans.Select(p=>p.Landmark).Distinct().Count());
        foreach(var pair in plans)
        {
            Assert.NotEqual(pair.First,pair.Second);
            Assert.InRange(pair.First,0,points.Length-1);Assert.InRange(pair.Second,0,points.Length-1);
            var first=grid.SocialAnchor(pair.Landmark,0);
            var second=grid.SocialAnchor(pair.Landmark,1);
            Assert.Contains(second,grid.Neighbours(first));
            Assert.InRange(grid.DistanceToSocialAnchor(points[pair.First],pair.Landmark,0),0,12);
            Assert.InRange(grid.DistanceToSocialAnchor(points[pair.Second],pair.Landmark,1),0,12);
            for(int member=0;member<2;member++)
            {
                var point=points[member==0?pair.First:pair.Second];
                int remaining=grid.DistanceToSocialAnchor(point,pair.Landmark,member);
                var rng=new Random(31);
                while(remaining>0)
                {
                    var next=grid.NextTowardSocialAnchor(point,pair.Landmark,member,rng);
                    Assert.Contains(next,grid.Neighbours(point));
                    Assert.Equal(--remaining,grid.DistanceToSocialAnchor(next,pair.Landmark,member));
                    point=next;
                }
                Assert.Equal(grid.SocialAnchor(pair.Landmark,member),point);
            }
        }
        Assert.Empty(CrowdSocialPlanner.Plan(grid,Array.Empty<ArenaPoint>(),42));
        Assert.Empty(CrowdSocialPlanner.Plan(grid,points.Take(3).ToArray(),42));
    }

    [Fact]
    public void RendezvousWaitsForPartnerAndReleasesBothAtBoundedDeadline()
    {
        var visit=new CrowdSocialVisit(2);
        Assert.True(visit.Active(99));
        Assert.True(visit.Arrive(0,100));
        Assert.True(visit.HasArrived(0));Assert.False(visit.HasArrived(1));
        Assert.True(visit.Active(159));
        Assert.True(visit.Arrive(1,159));
        Assert.True(visit.Active(218));Assert.False(visit.Active(219));
        Assert.False(visit.Arrive(1,219));
        var absent=new CrowdSocialVisit(0);
        Assert.True(absent.Arrive(1,10));
        Assert.False(absent.Active(70));
        var late=new CrowdSocialVisit(1);
        Assert.True(late.Arrive(0,899));
        Assert.False(late.Active(900));
        var cancelled=new CrowdSocialVisit(1);
        cancelled.Cancel();Assert.False(cancelled.Active(1));Assert.False(cancelled.Arrive(0,1));
    }

    [Fact]
    public void SocialVisitsLeavePublicSchemaAndDeterminismIntact()
    {
        var a=new AuthoritativeArena(new[]{1,2,3,4},100,42,40);
        var b=new AuthoritativeArena(new[]{1,2,3,4},100,42,40);
        for(int i=0;i<1000;i++){a.Step();b.Step();}
        Assert.Equal(a.PublicSnapshot(),b.PublicSnapshot());
        Assert.Equal(104,a.PublicSnapshot().Length);
        Assert.DoesNotContain(typeof(ArenaEntity).GetFields(),f=>f.Name.Contains("social",StringComparison.OrdinalIgnoreCase)||
            f.Name.Contains("group",StringComparison.OrdinalIgnoreCase)||f.Name.Contains("visit",StringComparison.OrdinalIgnoreCase));
    }


    [Fact]
    public void LiveSmokeGeometryIsInclusiveFiniteAndExpiresExactly()
    {
        ArenaSmoke[] clouds=[new(1,0,0,3,1000),new(2,8,0,float.NaN,2000)];
        Assert.True(ArenaSmokeRules.Contains(new ArenaPoint(3,0),clouds,999));
        Assert.False(ArenaSmokeRules.Contains(new ArenaPoint(3.01f,0),clouds,999));
        Assert.False(ArenaSmokeRules.Contains(new ArenaPoint(0,0),clouds,1000));
        Assert.True(ArenaSmokeRules.Blocks(new ArenaPoint(-4,0),new ArenaPoint(4,0),clouds,999));
        Assert.False(ArenaSmokeRules.Blocks(new ArenaPoint(-4,0),new ArenaPoint(4,0),clouds,1000));
        Assert.False(ArenaSmokeRules.Contains(new ArenaPoint(float.NaN,0),clouds,1));
    }

    [Fact]
    public void SmokeInterruptsDwellAndDoesNotAdvanceFutureRandomChoices()
    {
        Assert.False(CrowdRoutine.KeepDwell(5,90,true));
        Assert.True(CrowdRoutine.KeepDwell(5,90,false));
        Assert.False(CrowdRoutine.KeepDwell(90,90,false));
        var a=new CrowdRoutine(19,5);var b=new CrowdRoutine(19,5);
        var point=new ArenaPoint(0,3);
        for(int i=0;i<100;i++)
        {
            Assert.Equal(0,a.ArrivalPauseTicks(point,true));
            b.ArrivalPauseTicks(point,false);
            Assert.Equal(a.ArrivalPauseTicks(point,false),b.ArrivalPauseTicks(point,false));
        }
    }

}

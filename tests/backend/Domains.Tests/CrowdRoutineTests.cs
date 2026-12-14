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

}

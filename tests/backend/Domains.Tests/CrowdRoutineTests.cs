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
}

using Game.Maskyr.Domains.Progression;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class RankedRosterTests
{
    private static Guid[] Players(int count)=>Enumerable.Range(1,count).Select(i=>new Guid(i,0,0,new byte[8])).ToArray();

    [Fact]
    public void SelectionKeepsOrderAndAvoidsEveryCappedPairEvenWhenReversed()
    {
        var p=Players(6);
        RankedExposure[] exposure=[new(p[1],p[0],RankedRosterRules.PairLimit),new(p[2],null,RankedRosterRules.PlayerLimit)];
        Assert.Equal(new[]{p[0],p[3],p[4],p[5]},RankedRosterRules.Select(p,exposure));
        Assert.Null(RankedRosterRules.Select(p.Take(5).ToArray(),exposure));
        Assert.Equal(p.Take(4),RankedRosterRules.Select(p,[]));
    }

    [Fact]
    public void SelectionBacktracksWhenOldestCandidateCannotFitAndRejectsMalformedPool()
    {
        var p=Players(5);
        var exposure=p.Skip(1).Select(other=>new RankedExposure(p[0],other,RankedRosterRules.PairLimit)).ToArray();
        Assert.Equal(p.Skip(1),RankedRosterRules.Select(p,exposure));
        Assert.False(RankedRosterRules.ValidPool([p[0],p[0],p[1],p[2]]));
        Assert.False(RankedRosterRules.ValidPool([Guid.Empty,p[1],p[2],p[3]]));
        Assert.False(RankedRosterRules.ValidPool(Players(17)));
        Assert.False(RankedRosterRules.ValidPool(Players(3)));
    }

    [Theory]
    [InlineData(0,150,true)]
    [InlineData(29,151,false)]
    [InlineData(30,300,true)]
    [InlineData(59,301,false)]
    [InlineData(60,600,true)]
    [InlineData(1000,601,false)]
    public void BalancedSpreadExpandsAtExactWaitBoundaries(int seconds,int spread,bool feasible)
    {
        var p=Players(4);var now=DateTimeOffset.UnixEpoch.AddDays(1);
        var pool=p.Select((id,i)=>new RankedQueueCandidate(id,i==3?1000+spread:1000,now.AddSeconds(-seconds))).ToArray();
        Assert.Equal(feasible,RankedRosterRules.SelectBalanced(pool,[],now)!=null);
        if(feasible)
            Assert.Null(RankedRosterRules.SelectBalanced(pool,[new(p[0],p[3],RankedRosterRules.PairLimit)],now));
    }

    [Fact]
    public void BalancedSelectionUsesYoungestWaitAndRetainsFifoAmongFeasibleRosters()
    {
        var p=Players(6);var now=DateTimeOffset.UnixEpoch.AddDays(1);
        RankedQueueCandidate[] pool=[new(p[0],1500,now.AddSeconds(-80)),new(p[1],1000,now.AddSeconds(-75)),
            new(p[2],1000,now.AddSeconds(-70)),new(p[3],1000,now.AddSeconds(-60)),new(p[4],1000,now),
            new(p[5],1000,now)];
        Assert.Equal(p.Take(4),RankedRosterRules.SelectBalanced(pool,[],now));
        pool[3]=pool[3] with {JoinedAt=now.AddSeconds(-59)};
        Assert.Equal(p.Skip(1).Take(4),RankedRosterRules.SelectBalanced(pool,[],now));
        Assert.Throws<ArgumentException>(()=>RankedRosterRules.SelectBalanced(
            pool.Select(c=>c with {Rating=99}).ToArray(),[],now));
    }

}

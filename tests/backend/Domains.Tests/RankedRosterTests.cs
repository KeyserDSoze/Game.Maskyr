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
}

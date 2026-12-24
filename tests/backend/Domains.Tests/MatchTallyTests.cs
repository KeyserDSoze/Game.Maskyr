using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

// What a player did in a match, for the statistics kept on their account.
public sealed class MatchTallyTests
{
    private static readonly int[] Roster=[1,2,3,4];
    private static MatchSession Match()=>new(PracticeModeCatalog.Create(PracticeModeCatalog.Contract),Roster,600000,19);
    private static (int,int,int) Tally(MatchSession match,int slot)
    {var t=match.TallyOf(slot);return (t.Targets,t.Mistakes,t.Falls);}

    [Fact]
    public void TargetsMistakesAndFallsAreCountedForWhoeverTheyHappenTo()
    {
        var match=Match();
        int target=match.TargetOf(1);
        Assert.Equal(StrikeResult.Hit,match.Strike(1,target,true,false));
        Assert.Equal((1,0,0),Tally(match,1));
        Assert.Equal((0,0,1),Tally(match,target));

        match.AdvanceTo(20000);
        Assert.Equal(StrikeResult.Civilian,match.Strike(1,0,true,false));
        int other=Roster.First(s=>s!=1&&s!=match.TargetOf(1));
        match.AdvanceTo(40000);
        Assert.Equal(StrikeResult.WrongTarget,match.Strike(1,other,true,false));
        Assert.Equal((1,2,0),Tally(match,1));
    }

    [Fact]
    public void ARefusedStrikeCountsNothing()
    {
        var match=Match();
        Assert.Equal(StrikeResult.Rejected,match.Strike(1,match.TargetOf(1),false,false));
        Assert.All(Roster,slot=>Assert.Equal((0,0,0),Tally(match,slot)));
    }
}

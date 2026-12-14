using Game.Maskyr.Domains.Matchmaking;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class PracticeResultTests
{
    [Fact]
    public void CompleteScoresAreSortedAndDerivedFromHighestScore()
    {
        var results=PracticeResultRules.Resolve([new(4,-100),new(2,150),new(1,100),new(3,0)]);
        Assert.Equal(new[]{1,2,3,4},results.Select(r=>r.Slot));
        Assert.Equal(new[]{"Defeat","Victory","Defeat","Defeat"},results.Select(r=>r.Outcome));
    }

    [Fact]
    public void TiedLeadersDrawAndLowerPlayersLose()
    {
        var results=PracticeResultRules.Resolve([new(1,100),new(2,100),new(3,0),new(4,-50)]);
        Assert.Equal(new[]{"Draw","Draw","Defeat","Defeat"},results.Select(r=>r.Outcome));
    }

    [Fact]
    public void InvalidRosterOrScoresAreRejected()
    {
        Assert.Throws<ArgumentException>(()=>PracticeResultRules.Resolve([new(1,100)]));
        Assert.Throws<ArgumentException>(()=>PracticeResultRules.Resolve([new(1,0),new(2,0),new(2,0),new(4,0)]));
        Assert.Throws<ArgumentException>(()=>PracticeResultRules.Resolve([new(1,72001),new(2,0),new(3,0),new(4,0)]));
    }
}

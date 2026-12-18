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
    public void ManhuntTeamVictoryIsNotIndividualVictoryAndDrawIsShared()
    {
        var result=PracticeResultRules.Resolve([new(1,150),new(2,-100),new(3,100),new(4,100)],"manhunt");
        Assert.Equal(new[]{"Defeat","Defeat","Victory","Victory"},result.Select(r=>r.Outcome));
        Assert.All(PracticeResultRules.Resolve([new(1,150),new(2,-50),new(3,100),new(4,0)],"manhunt"),
            r=>Assert.Equal("Draw",r.Outcome));
        Assert.Throws<ArgumentException>(()=>PracticeResultRules.Resolve([new(1,0),new(2,0),new(3,0),new(4,0)],"unknown"));
    }

    [Fact]
    public void TeamResultAgreesWithPortableSimulation()
    {
        var session=new global::Maskyr.Rules.MatchSession(new global::Maskyr.Rules.ManhuntRules(),new[]{1,2,3,4},60000,7);
        session.AdvanceTo(30000);
        session.Strike(3,1,true,true);
        session.AdvanceTo(60000);
        var results=PracticeResultRules.Resolve(Enumerable.Range(1,4).Select(s=>new PracticeScore(s,session.ScoreOf(s))).ToArray(),"manhunt");
        Assert.Equal(session.Winners(),results.Where(r=>r.Outcome=="Victory").Select(r=>r.Slot));
    }

    [Fact]
    public void InvalidRosterOrScoresAreRejected()
    {
        Assert.Throws<ArgumentException>(()=>PracticeResultRules.Resolve([new(1,100)]));
        Assert.Throws<ArgumentException>(()=>PracticeResultRules.Resolve([new(1,0),new(2,0),new(2,0),new(4,0)]));
        Assert.Throws<ArgumentException>(()=>PracticeResultRules.Resolve([new(1,72001),new(2,0),new(3,0),new(4,0)]));
    }
}

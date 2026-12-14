using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class PracticeModeTests
{
    private static readonly int[] Roster=[1,2,3,4];

    [Fact]
    public void WantedContractsRotateOnLogicalTimeWithoutSelfTargets()
    {
        var match=new MatchSession(new WantedRules(),Roster,120000,19);
        var before=Roster.Select(match.TargetOf).ToArray();
        match.AdvanceTo(29999);
        Assert.Equal(before,Roster.Select(match.TargetOf));
        match.AdvanceTo(30000);
        Assert.Equal(30000,match.ContractRemainingMs);
        foreach(int slot in Roster)
        {
            Assert.NotEqual(slot,match.TargetOf(slot));
            Assert.NotEqual(before[slot-1],match.TargetOf(slot));
        }
        Assert.Equal(4,Roster.Select(match.TargetOf).Distinct().Count());
        match.AdvanceTo(90000);
        Assert.Equal(before,Roster.Select(match.TargetOf));
    }

    [Fact]
    public void WantedHitUsesContractAndRotatesOnlyOnTimer()
    {
        var match=new MatchSession(new WantedRules(),Roster,60000,19);
        int target=match.TargetOf(1);
        Assert.Equal(StrikeResult.Hit,match.Strike(1,target,true,true));
        Assert.Equal(150,match.ScoreOf(1));
        Assert.Equal(target,match.TargetOf(1));
        Assert.False(match.IsAlive(target));
        match.AdvanceTo(30000);
        Assert.NotEqual(target,match.TargetOf(1));
    }

    [Fact]
    public void AssassinateAcceptsAnyRivalButStillPenalizesCiviliansAndRejectsSelf()
    {
        var match=new MatchSession(new AssassinateRules(),Roster,10000,7);
        Assert.Equal(0,match.TargetOf(1));
        Assert.Equal(StrikeResult.Rejected,match.Strike(1,1,true,false));
        Assert.Equal(StrikeResult.Hit,match.Strike(1,3,true,false));
        match.AdvanceTo(1000);
        Assert.Equal(StrikeResult.Civilian,match.Strike(1,0,true,false));
        Assert.Equal(0,match.ScoreOf(1));
        Assert.Equal(0,match.ContractRemainingMs);
    }

    [Fact]
    public void AssassinateArenaHasNoTargetHintAndRevealIsPrivate()
    {
        var arena=new AuthoritativeArena(Roster,0,9,60,new FlatArenaWorld(),PracticeModeCatalog.Assassinate);
        Assert.Equal(-1,arena.PrivateFor(1).TargetAppearance);
        Assert.True(arena.Submit(1,new ArenaInput(1,0,0,false,5)));
        arena.Step();
        Assert.NotEqual(0,arena.PrivateFor(1).Skills.RevealedEntityId);
        Assert.All(Roster.Skip(1),slot=>Assert.Equal(0,arena.PrivateFor(slot).Skills.RevealedEntityId));
    }

    [Fact]
    public void BackendAndSimulationModeCatalogsAgree()
    {
        Assert.Equal(new[]{"deathmatch","wanted","assassinate","manhunt"},Game.Maskyr.Domains.Matchmaking.PracticeModes.Ids);
        Assert.All(Game.Maskyr.Domains.Matchmaking.PracticeModes.Ids,id=>Assert.True(PracticeModeCatalog.Supports(id)));
    }

    [Fact]
    public void WorkerStartPinsModeAndRejectsUnknownMode()
    {
        var start=SceneBridgeCodec.DecodeStart(SceneBridgeCodec.EncodeStart(42,24,480,PracticeModeCatalog.Wanted));
        Assert.Equal(PracticeModeCatalog.Wanted,start.Mode);
        Assert.Throws<InvalidDataException>(()=>SceneBridgeCodec.EncodeStart(42,24,480,"ranked"));
        Assert.Throws<ArgumentException>(()=>new AuthoritativeArena(Roster,0,7,30,new FlatArenaWorld(),"unknown"));
    }
}

using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class ManhuntTests
{
    private static MatchSession Session()=>new(new ManhuntRules(),new[]{1,2,3,4},60000,42);

    [Fact]
    public void TeamsAndRolesAreStableAndSwapExactlyAtHalftime()
    {
        var match=Session();
        Assert.Equal(1,match.TeamOf(1));Assert.Equal(1,match.TeamOf(2));
        Assert.Equal(2,match.TeamOf(3));Assert.Equal(2,match.TeamOf(4));
        Assert.True(match.IsHunter(1));Assert.False(match.IsHunter(3));
        Assert.Equal(1,match.Round);Assert.Equal(30000,match.RoundRemainingMs);
        Assert.Equal(0,match.TargetOf(1));
        match.AdvanceTo(29999);Assert.Equal(1,match.RoundRemainingMs);
        match.AdvanceTo(30000);
        Assert.Equal(2,match.Round);Assert.Equal(30000,match.RoundRemainingMs);
        Assert.False(match.IsHunter(1));Assert.True(match.IsHunter(3));
        Assert.Equal(1,match.TeamOf(1));
    }

    [Fact]
    public void OnlyHuntersCanStrikeAndFriendlyFireDoesNotEliminate()
    {
        var match=Session();
        Assert.Equal(StrikeResult.Rejected,match.Strike(3,1,true,false));
        Assert.Equal(StrikeResult.WrongTarget,match.Strike(1,2,true,false));
        Assert.True(match.IsAlive(2));Assert.Equal(-50,match.ScoreOf(1));
        match.AdvanceTo(1000);
        Assert.Equal(StrikeResult.Hit,match.Strike(1,3,true,false));
        Assert.Equal(50,match.ScoreOf(1));Assert.False(match.IsAlive(3));
    }

    [Fact]
    public void SurvivalIsAwardedOncePerIntervalAndTeamTotalsDetermineWinner()
    {
        var match=Session();
        match.AdvanceTo(14999);Assert.Equal(0,match.ScoreOf(3));
        match.AdvanceTo(15000);Assert.Equal(50,match.ScoreOf(3));
        match.AdvanceTo(15000);Assert.Equal(50,match.ScoreOf(3));
        match.AdvanceTo(30000);Assert.Equal(100,match.ScoreOf(3));
        Assert.Equal(StrikeResult.Hit,match.Strike(3,1,true,false));
        match.AdvanceTo(60000);
        Assert.Equal(new[]{3,4},match.Winners());
        Assert.Equal(300,match.TeamScoreOf(3));
        Assert.Equal(150,match.TeamScoreOf(1));
    }

    [Fact]
    public void DeadRunnerDoesNotReceiveSurvivalAtMilestone()
    {
        var match=Session();
        match.AdvanceTo(14000);
        Assert.Equal(StrikeResult.Hit,match.Strike(1,3,true,false));
        match.AdvanceTo(15000);
        Assert.Equal(0,match.ScoreOf(3));Assert.Equal(50,match.ScoreOf(4));
    }

    [Fact]
    public void TeamDrawReturnsAllFourAndRejectsUnsupportedRoster()
    {
        var match=Session();match.AdvanceTo(60000);
        Assert.Equal(new[]{1,2,3,4},match.Winners());
        Assert.Throws<ArgumentException>(()=>new MatchSession(new ManhuntRules(),new[]{1,2,3},60000,1));
    }

    [Fact]
    public void PrivateRoundStateRoundTripsWithoutPublicTeamFields()
    {
        var arena=new AuthoritativeArena(new[]{1,2,3,4},0,7,60,new FlatArenaWorld(),PracticeModeCatalog.Manhunt);
        var frame=SceneBridgeCodec.DecodeSnapshot(SceneBridgeCodec.EncodeSnapshot(SceneBridgeFrame.Capture(arena)));
        Assert.Equal(1,frame.Private[0].Team);
        Assert.True(frame.Private[0].Hunter);
        Assert.False(frame.Private[2].Hunter);
        Assert.Equal(1,frame.Private[2].Round);
        Assert.Equal(30000,frame.Private[2].RoundRemainingMs);
        Assert.Equal(-1,frame.Private[0].TargetAppearance);
        Assert.DoesNotContain(typeof(ArenaEntity).GetFields(),f=>f.Name.Contains("team",StringComparison.OrdinalIgnoreCase)||f.Name.Contains("hunter",StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData(1000,50)]
    [InlineData(12000,50)]
    [InlineData(12001,0)]
    [InlineData(14000,0)]
    public void SurvivalRequiresUninterruptedLogicalLifeSinceIntervalStart(long eliminatedAt,int expectedAtHalftime)
    {
        var match=Session();
        match.AdvanceTo(eliminatedAt);
        Assert.Equal(StrikeResult.Hit,match.Strike(1,3,true,false));
        match.AdvanceTo(15000);
        Assert.Equal(0,match.ScoreOf(3));
        match.AdvanceTo(30000);
        Assert.Equal(expectedAtHalftime,match.ScoreOf(3));
        Assert.Equal(100,match.ScoreOf(4));
        match.AdvanceTo(30000);
        Assert.Equal(expectedAtHalftime,match.ScoreOf(3));
    }

    [Fact]
    public void CatchupAcrossHalftimePreservesOldRoundOwnershipAndIntervalEligibility()
    {
        var stepped=Session();var catchup=Session();
        foreach(var match in new[]{stepped,catchup})
        {
            match.AdvanceTo(1000);
            Assert.Equal(StrikeResult.Hit,match.Strike(1,3,true,false));
        }
        foreach(long checkpoint in new long[]{15000,30000,45000,60000})stepped.AdvanceTo(checkpoint);
        catchup.AdvanceTo(60000);
        Assert.Equal(50,catchup.ScoreOf(3));
        Assert.Equal(100,catchup.ScoreOf(4));
        Assert.Equal(200,catchup.ScoreOf(1));
        Assert.Equal(100,catchup.ScoreOf(2));
        for(int slot=1;slot<=4;slot++)Assert.Equal(stepped.ScoreOf(slot),catchup.ScoreOf(slot));
        Assert.Equal(stepped.Winners(),catchup.Winners());
    }


    [Fact]
    public void ConfirmedRespawnRequiresPlacementAndRestartsSurvivalInterval()
    {
        var match=new MatchSession(new ManhuntRules(),new[]{1,2,3,4},120000,42,requireRespawnConfirmation:true);
        match.AdvanceTo(1000);
        Assert.Equal(StrikeResult.Hit,match.Strike(1,3,true,false));
        Assert.False(match.CanRespawn(3));Assert.False(match.ConfirmRespawn(3));
        match.AdvanceTo(4000);
        Assert.True(match.CanRespawn(3));Assert.False(match.IsAlive(3));
        Assert.Equal(StrikeResult.Rejected,match.Strike(1,3,true,false));
        match.AdvanceTo(30000);
        Assert.Equal(0,match.ScoreOf(3));
        Assert.True(match.ConfirmRespawn(3));Assert.True(match.IsAlive(3));
        Assert.False(match.ConfirmRespawn(3));Assert.False(match.CanRespawn(3));
        match.AdvanceTo(45000);
        Assert.Equal(50,match.ScoreOf(3));
        Assert.Equal(150,match.ScoreOf(4));
        Assert.False(match.ConfirmRespawn(99));
    }

    [Fact]
    public void TerminalMatchCannotConfirmPendingRespawn()
    {
        var match=new MatchSession(new DeathmatchRules(),new[]{1,2},4000,42,requireRespawnConfirmation:true);
        Assert.Equal(StrikeResult.Hit,match.Strike(1,2,true,false));
        match.AdvanceTo(4000);
        Assert.False(match.CanRespawn(2));Assert.False(match.ConfirmRespawn(2));Assert.False(match.IsAlive(2));
    }

}

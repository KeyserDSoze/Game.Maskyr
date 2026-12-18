using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Game.Maskyr.Domains.Players;
using Game.Maskyr.Domains.Progression;
using Game.Maskyr.Infrastructures.Persistence;
using Game.Maskyr.Infrastructures.Players;
using Game.Maskyr.Infrastructures.Progression;
using Xunit;

namespace Game.Maskyr.Applications.Tests;

[Trait("Category","Postgres")]
public sealed class RankedSettlementTests
{
    private static readonly CancellationToken Ct=CancellationToken.None;
    private static ProgressionPolicy Policy(string version="alpha-v1")=>new(version,100,40,[0L,250L],
        [new("noble",UnlockKind.Character,1),new("smoke",UnlockKind.Skill,1)]);
    private static PostgresConnection Database()=>new(Environment.GetEnvironmentVariable("MASKYR_TEST_POSTGRES")
        ?? throw new InvalidOperationException("Run the isolated PostgreSQL smoke script."),null);

    [Fact]
    public async Task ExactRosterSettlesAtomicallyAndReplayReturnsOriginalAwards()
    {
        using var db=Database();
        var match=await Fixture(db,"ranked");
        var store=new PostgresRankedSettlement(db,Policy(),TimeProvider.System);
        RankedScore[] scores=[new(1,150),new(2,100),new(3,50),new(4,-100)];
        var results=await Task.WhenAll(Enumerable.Range(0,5).Select(_=>store.SettleAsync(match.Id,scores,Ct)));
        foreach(var result in results) Assert.Equal(results[0].ToArray(),result.ToArray());
        Assert.Equal(new[]{100,40,40,40},results[0].Select(r=>r.AwardedXp));
        Assert.Equal(new[]{"Victory","Defeat","Defeat","Defeat"},results[0].Select(r=>r.Outcome));
        Assert.Equal(4L,await LedgerCount(db,match.Id));
        var own=Assert.Single((await new Game.Maskyr.Infrastructures.Matchmaking.PostgresMatchHistory(db).GetAsync(match.Players[0],20,Ct)).Items);
        Assert.Equal("ranked",own.Kind);Assert.Equal(150,own.Score);Assert.Equal("Victory",own.Outcome);
        Assert.Equal(100,own.AwardedXp);Assert.Equal(100L,own.TotalXpAfter);
        var stats=Assert.Single((await new Game.Maskyr.Infrastructures.Matchmaking.PostgresMatchHistory(db).GetStatisticsAsync(match.Players[0],Ct)).Modes);
        Assert.Equal("ranked",stats.Kind);Assert.Equal(1L,stats.Victories);Assert.Equal(100L,stats.AwardedXp);
        var replay=await new PostgresRankedSettlement(db,Policy("next"),TimeProvider.System).SettleAsync(match.Id,scores,Ct);
        Assert.Equal(results[0].ToArray(),replay.ToArray());
        await Assert.ThrowsAsync<InvalidOperationException>(()=>store.SettleAsync(match.Id,
            [new(1,0),new(2,100),new(3,50),new(4,-100)],Ct));
    }

    [Fact]
    public async Task PracticeIncompleteAndWrongVersionCannotAwardXp()
    {
        using var db=Database();
        var practice=await Fixture(db,"practice");
        var ranked=await Fixture(db,"ranked");
        var store=new PostgresRankedSettlement(db,Policy(),TimeProvider.System);
        RankedScore[] scores=[new(1,100),new(2,0),new(3,0),new(4,0)];
        await Assert.ThrowsAsync<InvalidOperationException>(()=>store.SettleAsync(practice.Id,scores,Ct));
        await Assert.ThrowsAsync<ArgumentException>(()=>store.SettleAsync(ranked.Id,[new(1,100)],Ct));
        await Assert.ThrowsAsync<InvalidOperationException>(()=>
            new PostgresRankedSettlement(db,Policy("next"),TimeProvider.System).SettleAsync(ranked.Id,scores,Ct));
        Assert.Equal(0L,await LedgerCount(db,practice.Id));
        Assert.Equal(0L,await LedgerCount(db,ranked.Id));
    }

    [Fact]
    public async Task TiedLeadersReceiveNoXpWhileOtherCompletedPlayersReceiveDefeatXp()
    {
        using var db=Database();
        var match=await Fixture(db,"ranked");
        var result=await new PostgresRankedSettlement(db,Policy(),TimeProvider.System).SettleAsync(match.Id,
            [new(1,100),new(2,100),new(3,0),new(4,-50)],Ct);
        Assert.Equal(new[]{"Draw","Draw","Defeat","Defeat"},result.Select(x=>x.Outcome));
        Assert.Equal(new[]{0,0,40,40},result.Select(x=>x.AwardedXp));
        Assert.Equal(2L,await LedgerCount(db,match.Id));
    }

    [Fact]
    public async Task OverflowRollsBackEveryAwardAndMatchClosure()
    {
        using var db=Database();
        var match=await Fixture(db,"ranked");
        await using(var c=await db.OpenAsync(Ct))
        await using(var cmd=c.CreateCommand())
        {
            cmd.CommandText="UPDATE maskyr_players SET total_xp=@xp WHERE id=(SELECT player_id FROM maskyr_match_members WHERE match_id=@match ORDER BY player_id DESC LIMIT 1)";
            cmd.Parameters.AddWithValue("xp",long.MaxValue);
            cmd.Parameters.AddWithValue("match",match.Id);
            await cmd.ExecuteNonQueryAsync(Ct);
        }
        await Assert.ThrowsAsync<OverflowException>(()=>new PostgresRankedSettlement(db,Policy(),TimeProvider.System)
            .SettleAsync(match.Id,[new(1,100),new(2,0),new(3,0),new(4,0)],Ct));
        Assert.Equal(0L,await LedgerCount(db,match.Id));
        await using var connection=await db.OpenAsync(Ct);
        await using var check=connection.CreateCommand();
        check.CommandText="SELECT state FROM maskyr_matches WHERE id=@match";
        check.Parameters.AddWithValue("match",match.Id);
        Assert.Equal("allocated",await check.ExecuteScalarAsync(Ct));
    }

    [Fact]
    public async Task MissingAdmissionRejectsWholeMatch()
    {
        using var db=Database();
        var match=await Fixture(db,"ranked");
        await using(var c=await db.OpenAsync(Ct))
        await using(var cmd=c.CreateCommand())
        {
            cmd.CommandText="UPDATE maskyr_match_members SET admitted_at=NULL WHERE match_id=@match AND slot=4";
            cmd.Parameters.AddWithValue("match",match.Id);
            await cmd.ExecuteNonQueryAsync(Ct);
        }
        await Assert.ThrowsAsync<InvalidOperationException>(()=>new PostgresRankedSettlement(db,Policy(),TimeProvider.System)
            .SettleAsync(match.Id,[new(1,100),new(2,0),new(3,0),new(4,0)],Ct));
        Assert.Equal(0L,await LedgerCount(db,match.Id));
    }

    [Fact]
    public async Task PreexistingPartialLedgerCannotBeSilentlyFinalized()
    {
        using var db=Database();
        var match=await Fixture(db,"ranked");
        await InjectPartialLedger(db,match.Id,match.Players[0]);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>new PostgresRankedSettlement(db,Policy(),TimeProvider.System)
            .SettleAsync(match.Id,[new(1,100),new(2,0),new(3,0),new(4,0)],Ct));
        Assert.Equal(1L,await LedgerCount(db,match.Id));
    }

    [Fact]
    public async Task RankedLoadoutPinningIsImmutableAndCannotUsePracticeOrAdmittedRoster()
    {
        using var db=Database();
        var ranked=await Fixture(db,"ranked");
        var practice=await Fixture(db,"practice");
        var admitted=await Fixture(db,"ranked");
        await using(var c=await db.OpenAsync(Ct))
        await using(var cmd=c.CreateCommand())
        {
            cmd.CommandText="UPDATE maskyr_match_members SET admitted_at=NULL WHERE match_id=@match; UPDATE maskyr_matches SET created_at=now(),admission_until=now()+interval '2 minutes',expires_at=now()+interval '15 minutes' WHERE id=@match";
            cmd.Parameters.AddWithValue("match",ranked.Id);
            await cmd.ExecuteNonQueryAsync(Ct);
        }
        var policy=new ProgressionPolicy("alpha-v1",100,40,[0L,250L],
            [new("noble",UnlockKind.Character,1),new("smoke",UnlockKind.Skill,1),new("disguise",UnlockKind.Skill,1)]);
        var selections=new PostgresLoadoutStore(db,policy);
        Assert.True(await selections.SaveAsync(ranked.Players[0],new("noble",["smoke"]),Ct));
        var pins=new PostgresRankedLoadoutPinning(db,policy,TimeProvider.System);
        var first=await pins.PinAsync(ranked.Id,Ct);
        Assert.Equal(4,first.Count);
        Assert.Equal(new[]{"smoke"},first[0].Skills);
        Assert.True(await selections.SaveAsync(ranked.Players[0],new("noble",["disguise"]),Ct));
        var replay=await pins.PinAsync(ranked.Id,Ct);
        Assert.Equal(new[]{"smoke"},replay[0].Skills);
        Assert.Equal("alpha-v1",replay[0].PolicyVersion);
        Assert.Equal(0L,await LedgerCount(db,ranked.Id));
        await Assert.ThrowsAsync<InvalidOperationException>(()=>pins.PinAsync(practice.Id,Ct));
        await Assert.ThrowsAsync<InvalidOperationException>(()=>pins.PinAsync(admitted.Id,Ct));
    }

    [Fact]
    public async Task ScopedRankedRunRequiresPinnedRosterAndExplicitStartAndRejectsCrossMatchReplay()
    {
        using var db=Database();
        var match=await Fixture(db,"ranked");
        var practice=await Fixture(db,"practice");
        var other=await Fixture(db,"ranked");
        var clock=new RunClock();
        var policy=Policy();
        var runs=new PostgresRankedRunStore(db,clock);
        var settlement=new PostgresRankedSettlement(db,policy,clock);
        RankedScore[] scores=[new(1,100),new(2,50),new(3,0),new(4,-100)];
        Assert.Null(await runs.IssueAsync(practice.Id,Ct));
        Assert.Null(await runs.IssueAsync(match.Id,Ct));
        await PrepareRun(db,match.Id,clock,policy);
        await PrepareRun(db,other.Id,clock,policy);
        var grant=Assert.IsType<RankedRunGrant>(await runs.IssueAsync(match.Id,Ct));
        Assert.Equal(64,grant.Token.Length);
        Assert.Null(await runs.IssueAsync(match.Id,Ct));
        var second=Assert.IsType<RankedRunGrant>(await runs.IssueAsync(other.Id,Ct));
        Assert.False(await runs.StartAsync(match.Id,second.Token,Ct));
        Assert.False(await runs.StartAsync(match.Id,grant.Token,Ct));
        await AdmitRoster(db,match.Id,clock);
        await AdmitRoster(db,other.Id,clock);
        Assert.True(await runs.StartAsync(match.Id,grant.Token,Ct));
        Assert.True(await runs.StartAsync(match.Id,grant.Token,Ct));
        Assert.True(await runs.StartAsync(other.Id,second.Token,Ct));
        await Assert.ThrowsAsync<InvalidOperationException>(()=>settlement.SettleAsync(match.Id,scores,Ct));
        await Assert.ThrowsAsync<InvalidOperationException>(()=>settlement.SettleRunAsync(match.Id,grant.Token,14400,scores,Ct));
        clock.Now=clock.Now.AddMinutes(8);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>settlement.SettleRunAsync(match.Id,second.Token,14400,scores,Ct));
        await Assert.ThrowsAsync<InvalidOperationException>(async()=>await settlement.SettleRunAsync(match.Id,grant.Token,14399,scores,Ct));
        Assert.Equal(0L,await LedgerCount(db,match.Id));
        var awarded=await settlement.SettleRunAsync(match.Id,grant.Token,14400,scores,Ct);
        Assert.Equal(new[]{100,40,40,40},awarded.Select(a=>a.AwardedXp));
        Assert.Equal(awarded.ToArray(),(await settlement.SettleRunAsync(match.Id,grant.Token,14400,scores.Reverse().ToArray(),Ct)).ToArray());
        await Assert.ThrowsAsync<InvalidOperationException>(()=>settlement.SettleRunAsync(match.Id,grant.Token,14400,
            [new(1,0),new(2,50),new(3,0),new(4,-100)],Ct));
        Assert.Equal(4L,await LedgerCount(db,match.Id));
        Assert.Equal(0L,await LedgerCount(db,other.Id));
    }

    [Fact]
    public async Task RevokedRunCannotStartOrSettleAndAbortsWithoutXp()
    {
        using var db=Database();
        var match=await Fixture(db,"ranked");
        var clock=new RunClock();
        await PrepareRun(db,match.Id,clock,Policy());
        var runs=new PostgresRankedRunStore(db,clock);
        var grant=Assert.IsType<RankedRunGrant>(await runs.IssueAsync(match.Id,Ct));
        Assert.False(await runs.AbortAsync(match.Id,new string('0',64),Ct));
        Assert.True(await runs.AbortAsync(match.Id,grant.Token,Ct));
        Assert.True(await runs.AbortAsync(match.Id,grant.Token,Ct));
        Assert.False(await runs.StartAsync(match.Id,grant.Token,Ct));
        Assert.Null(await runs.IssueAsync(match.Id,Ct));
        clock.Now=clock.Now.AddMinutes(8);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>new PostgresRankedSettlement(db,Policy(),clock)
            .SettleRunAsync(match.Id,grant.Token,14400,[new(1,100),new(2,0),new(3,0),new(4,0)],Ct));
        Assert.Equal(0L,await LedgerCount(db,match.Id));
    }

    [Fact]
    public async Task SeasonsPinAtIssueAndRankOnlyCompletedScopedRankedResults()
    {
        using var db=Database();
        await new SchemaMigrator(db).MigrateAsync(Ct);
        // Non-overlapping deterministic window isolated from ordinary system-time fixtures.
        var clock=new RunClock{Now=new DateTimeOffset(2040,1,1,12,0,0,TimeSpan.Zero)};
        var seasons=new PostgresRankedSeasonStore(db,clock);
        string key="test-2040-alpha";
        var start=clock.Now.AddDays(-1);var end=clock.Now.AddMinutes(4);
        Assert.True(await seasons.CreateAsync(key,start,end,Ct));
        Assert.True(await seasons.CreateAsync(key,start,end,Ct));
        Assert.False(await seasons.CreateAsync(key,start,end.AddHours(1),Ct));
        Assert.False(await seasons.CreateAsync("test-overlap",start.AddHours(1),end.AddDays(1),Ct));
        Assert.True(await seasons.CreateAsync("test-2040-beta",end,end.AddDays(30),Ct));
        var match=await Fixture(db,"ranked");
        var practice=await Fixture(db,"practice");
        await PrepareRun(db,match.Id,clock,Policy());
        var runs=new PostgresRankedRunStore(db,clock);
        var grant=Assert.IsType<RankedRunGrant>(await runs.IssueAsync(match.Id,Ct));
        await AdmitRoster(db,match.Id,clock);
        Assert.True(await runs.StartAsync(match.Id,grant.Token,Ct));
        Assert.Empty((await seasons.GetHistoryAsync(match.Players[0],12,Ct)).Items);
        var empty=await seasons.GetAsync(match.Players[0],null,Ct);
        Assert.Equal(key,empty.SeasonKey);Assert.Null(empty.Position);Assert.Equal(0L,empty.Participants);
        clock.Now=clock.Now.AddMinutes(8);
        await new PostgresRankedSettlement(db,Policy(),clock).SettleRunAsync(match.Id,grant.Token,14400,
            [new(1,100),new(2,50),new(3,50),new(4,-100)],Ct);
        var winner=await seasons.GetAsync(match.Players[0],key,Ct);
        Assert.Equal(1L,winner.Position);Assert.Equal(3L,winner.Points);Assert.Equal(4L,winner.Participants);
        Assert.Equal(1L,winner.Played);Assert.Equal(1L,winner.Victories);
        var loser=await seasons.GetAsync(match.Players[1],key,Ct);
        Assert.Equal(2L,loser.Position);Assert.Equal(0L,loser.Points);
        Assert.Equal(loser.Position,(await seasons.GetAsync(match.Players[2],key,Ct)).Position);
        Assert.Null((await seasons.GetAsync(practice.Players[0],key,Ct)).Position);
        var current=await seasons.GetAsync(match.Players[0],null,Ct);
        Assert.Equal("test-2040-beta",current.SeasonKey);Assert.Equal(0L,current.Played);
        Assert.Equal("inactive",(await seasons.GetAsync(match.Players[0],"missing-season",Ct)).State);
        Assert.Equal(winner,Assert.Single((await seasons.GetHistoryAsync(match.Players[0],12,Ct)).Items));
        Assert.Equal(loser,Assert.Single((await seasons.GetHistoryAsync(match.Players[1],12,Ct)).Items));
        Assert.Empty((await seasons.GetHistoryAsync(practice.Players[0],12,Ct)).Items);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(()=>seasons.GetHistoryAsync(match.Players[0],0,Ct));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(()=>seasons.GetHistoryAsync(match.Players[0],13,Ct));

        // Reuse the same players for a second scoped season, but change the winner.
        var next=await Fixture(db,"ranked",match.Players);
        await PrepareRun(db,next.Id,clock,Policy());
        var nextGrant=Assert.IsType<RankedRunGrant>(await runs.IssueAsync(next.Id,Ct));
        await AdmitRoster(db,next.Id,clock);
        Assert.True(await runs.StartAsync(next.Id,nextGrant.Token,Ct));
        clock.Now=clock.Now.AddMinutes(8);
        await new PostgresRankedSettlement(db,Policy(),clock).SettleRunAsync(next.Id,nextGrant.Token,14400,
            [new(1,0),new(2,100),new(3,0),new(4,-100)],Ct);
        Assert.Single((await seasons.GetHistoryAsync(match.Players[0],12,Ct)).Items);
        clock.Now=end.AddDays(30);
        var archive=(await seasons.GetHistoryAsync(match.Players[0],12,Ct)).Items;
        Assert.Equal(new[]{"test-2040-beta",key},archive.Select(x=>x.SeasonKey));
        Assert.Equal(new long[]{2,1},archive.Select(x=>x.Position!.Value));
        Assert.Equal(new long[]{0,3},archive.Select(x=>x.Points));
        Assert.Equal(archive[0],Assert.Single((await seasons.GetHistoryAsync(match.Players[0],1,Ct)).Items));
        Assert.All(archive,x=>Assert.Equal("closed",x.State));
    }

    [Fact]
    public async Task InternalRankedAllocationPinsRosterAndAdmitsOnlyScopedTicketsBeforeSettlement()
    {
        using var db=Database();
        await new SchemaMigrator(db).MigrateAsync(Ct);
        var fixture=await Fixture(db,"practice");
        // Close fixture to release its four players. Allocation itself creates all ranked rows.
        await new Game.Maskyr.Infrastructures.Matchmaking.PostgresMatchmakingStore(db,TimeProvider.System)
            .ClosePracticeAsync(fixture.Id,"aborted",Ct);
        var clock=new RunClock();
        var allocator=new PostgresRankedAllocator(db,Policy(),clock);
        Assert.Null(await allocator.AllocateAsync(fixture.Players.Take(3).ToArray(),Ct));
        Assert.Null(await allocator.AllocateAsync(new[]{fixture.Players[0],fixture.Players[0],fixture.Players[2],fixture.Players[3]},Ct));
        var allocation=Assert.IsType<RankedAllocation>(await allocator.AllocateAsync(fixture.Players,Ct));
        Assert.Equal(4,allocation.Loadouts.Count);
        Assert.Equal(fixture.Players,allocation.Loadouts.Select(p=>p.PlayerId));
        Assert.Null(await allocator.AllocateAsync(fixture.Players,Ct));
        var grant=allocation.Grant;
        var runs=new PostgresRankedRunStore(db,clock);
        var practice=new Game.Maskyr.Infrastructures.Matchmaking.PostgresMatchmakingStore(db,clock);
        Assert.False(await runs.StartAsync(grant.MatchId,grant.Token,Ct));
        Assert.Null(await allocator.IssueTicketAsync(grant.MatchId,fixture.Players[0],new string('F',64),Ct));
        Assert.Null(await allocator.IssueTicketAsync(grant.MatchId,Guid.NewGuid(),grant.Token,Ct));
        Assert.Null(await practice.IssueAsync(fixture.Players[0],Ct));
        for(int i=0;i<4;i++)
        {
            var ticket=Assert.IsType<Game.Maskyr.Domains.Matchmaking.AdmissionTicket>(
                await allocator.IssueTicketAsync(grant.MatchId,fixture.Players[i],grant.Token,Ct));
            Assert.Null(await practice.ConsumeAsync(grant.MatchId,ticket.Token,Ct));
            Assert.Null(await allocator.AdmitAsync(grant.MatchId,ticket.Token,new string('0',64),Ct));
            var pin=Assert.IsType<RankedLoadout>(await allocator.AdmitAsync(grant.MatchId,ticket.Token,grant.Token,Ct));
            Assert.Equal(i+1,pin.Slot);
            Assert.Equal(fixture.Players[i],pin.PlayerId);
            Assert.Equal(allocation.Loadouts[i].Skills,pin.Skills);
            Assert.Null(await allocator.AdmitAsync(grant.MatchId,ticket.Token,grant.Token,Ct));
        }
        Assert.True(await runs.StartAsync(grant.MatchId,grant.Token,Ct));
        clock.Now=clock.Now.AddMinutes(8);
        var awards=await new PostgresRankedSettlement(db,Policy(),clock).SettleRunAsync(grant.MatchId,grant.Token,14400,
            [new(1,150),new(2,50),new(3,0),new(4,-100)],Ct);
        Assert.Equal(new[]{100,40,40,40},awards.Select(a=>a.AwardedXp));
        Assert.Equal(4L,await LedgerCount(db,grant.MatchId));
    }

    [Fact]
    public async Task ExpiredUnstartedRunReconcilesAndDoesNotLeakIntoPracticeQueue()
    {
        using var db=Database();
        var match=await Fixture(db,"ranked");
        var clock=new RunClock{Now=new DateTimeOffset(2042,1,1,12,0,0,TimeSpan.Zero)};
        await PrepareRun(db,match.Id,clock,Policy());
        var runs=new PostgresRankedRunStore(db,clock);
        var grant=Assert.IsType<RankedRunGrant>(await runs.IssueAsync(match.Id,Ct));
        var allocator=new PostgresRankedAllocator(db,Policy(),clock);
        Assert.NotNull(await allocator.IssueTicketAsync(match.Id,match.Players[0],grant.Token,Ct));
        var practice=new Game.Maskyr.Infrastructures.Matchmaking.PostgresMatchmakingStore(db,clock);
        var busy=await practice.GetAsync(match.Players[0],Ct);
        Assert.Equal("busy",busy.State);Assert.Null(busy.MatchId);Assert.Null(busy.Slot);Assert.Null(busy.Mode);
        Assert.False(busy.Admitted);
        Assert.Equal(busy,await practice.JoinAsync(match.Players[0],Ct));
        Assert.Null(await practice.IssueAsync(match.Players[0],Ct));
        Assert.Null(await allocator.AllocateAsync(match.Players,Ct));
        // Even four admissions do not prolong an unstarted ranked allocation.
        await AdmitRoster(db,match.Id,clock);
        clock.Now=clock.Now.AddMinutes(2).AddTicks(-10);
        Assert.Equal("busy",(await practice.GetAsync(match.Players[0],Ct)).State);
        clock.Now=clock.Now.AddTicks(10);
        Assert.Equal("idle",(await practice.GetAsync(match.Players[0],Ct)).State);
        Assert.False(await runs.StartAsync(match.Id,grant.Token,Ct));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(()=>runs.ReconcileExpiredAsync(0,Ct));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(()=>runs.ReconcileExpiredAsync(101,Ct));
        Assert.InRange(await runs.ReconcileExpiredAsync(1,Ct),0,1);
        await runs.ReconcileExpiredAsync(100,Ct);
        await AssertReconciled(db,match.Id);
        Assert.Equal(0L,await LedgerCount(db,match.Id));
        Assert.Equal(0,await runs.ReconcileExpiredAsync(100,Ct));
        Assert.True(await runs.AbortAsync(match.Id,grant.Token,Ct));
        Assert.Equal("aborted",Assert.Single((await new Game.Maskyr.Infrastructures.Matchmaking.PostgresMatchHistory(db)
            .GetAsync(match.Players[0],20,Ct)).Items).State);
    }

    [Fact]
    public async Task ReconciliationPreservesLiveStartedCompletedPracticeLegacyAndAnomalousRuns()
    {
        using var db=Database();
        var clock=new RunClock{Now=new DateTimeOffset(2043,1,1,12,0,0,TimeSpan.Zero)};
        var policy=Policy();
        var runs=new PostgresRankedRunStore(db,clock);
        async Task<RankedRunGrant> Issue(bool start)
        {
            var match=await Fixture(db,"ranked");
            await PrepareRun(db,match.Id,clock,policy);
            var grant=Assert.IsType<RankedRunGrant>(await runs.IssueAsync(match.Id,Ct));
            if(start){await AdmitRoster(db,match.Id,clock);Assert.True(await runs.StartAsync(match.Id,grant.Token,Ct));}
            return grant;
        }
        var started=await Issue(true);
        var completed=await Issue(true);
        var anomaly=await Fixture(db,"ranked");
        await PrepareRun(db,anomaly.Id,clock,policy);
        Assert.NotNull(await runs.IssueAsync(anomaly.Id,Ct));
        await AdmitRoster(db,anomaly.Id,clock);
        await InjectPartialLedger(db,anomaly.Id,anomaly.Players[0]);
        var practice=await Fixture(db,"practice");
        var legacy=await Fixture(db,"ranked");
        clock.Now=clock.Now.AddMinutes(8);
        var scores=new RankedScore[]{new(1,100),new(2,50),new(3,0),new(4,-100)};
        var settlement=new PostgresRankedSettlement(db,policy,clock);
        var awards=await settlement.SettleRunAsync(completed.MatchId,completed.Token,14400,scores,Ct);
        await runs.ReconcileExpiredAsync(100,Ct);
        Assert.Equal("allocated",await MatchState(db,started.MatchId));
        Assert.Equal("allocated",await MatchState(db,anomaly.Id));
        clock.Now=started.ExpiresAt;
        await runs.ReconcileExpiredAsync(100,Ct);
        await AssertReconciled(db,started.MatchId);
        Assert.Equal(0L,await LedgerCount(db,started.MatchId));
        await Assert.ThrowsAsync<InvalidOperationException>(()=>settlement.SettleRunAsync(started.MatchId,started.Token,14400,scores,Ct));
        Assert.Equal("completed",await MatchState(db,completed.MatchId));
        Assert.Equal(awards.ToArray(),(await settlement.SettleRunAsync(completed.MatchId,completed.Token,14400,scores,Ct)).ToArray());
        Assert.Equal("allocated",await MatchState(db,practice.Id));
        Assert.Equal("allocated",await MatchState(db,legacy.Id));
        Assert.Equal("allocated",await MatchState(db,anomaly.Id));
        Assert.Equal(1L,await LedgerCount(db,anomaly.Id));
    }

    [Fact]
    public async Task RankedWorkerHttpRoundTripPersistsOnlyScopedTerminalAwards()
    {
        using var db=Database();
        var fixture=await Fixture(db,"practice");
        var clock=new RunClock();
        await new Game.Maskyr.Infrastructures.Matchmaking.PostgresMatchmakingStore(db,clock)
            .ClosePracticeAsync(fixture.Id,"aborted",Ct);
        string key=new('E',64);
        using var factory=new WebApplicationFactory<Program>().WithWebHostBuilder(b=>
        {
            b.UseEnvironment("Development");
            b.UseSetting("RankedWorker:Enabled","true");
            b.UseSetting("RankedWorker:Key",key);
            b.UseSetting("MatchServer:Key",new string('F',64));
            b.ConfigureTestServices(s=>
            {
                s.RemoveAll<PostgresConnection>();s.AddSingleton(db);
                s.RemoveAll<TimeProvider>();s.AddSingleton<TimeProvider>(clock);
                s.RemoveAll<ProgressionPolicy>();s.AddSingleton(Policy());
            });
        });
        using var client=factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Maskyr-Ranked-Key",key);
        Task<HttpResponseMessage> Post(string route,object body)=>client.PostAsJsonAsync("/internal/ranked/"+route,body,Ct);
        using var allocation=await Post("allocate",new{players=fixture.Players});
        allocation.EnsureSuccessStatusCode();
        var run=Assert.IsType<RankedAllocation>(await allocation.Content.ReadFromJsonAsync<RankedAllocation>(cancellationToken:Ct));
        var matchId=run.Grant.MatchId;var runToken=run.Grant.Token;
        using var premature=await Post("start",new{matchId,runToken});
        Assert.Equal(HttpStatusCode.Conflict,premature.StatusCode);
        for(int i=0;i<4;i++)
        {
            using var issue=await Post("ticket",new{matchId,playerId=fixture.Players[i],runToken});
            issue.EnsureSuccessStatusCode();
            var ticket=Assert.IsType<Game.Maskyr.Domains.Matchmaking.AdmissionTicket>(
                await issue.Content.ReadFromJsonAsync<Game.Maskyr.Domains.Matchmaking.AdmissionTicket>(cancellationToken:Ct));
            using var admit=await Post("admit",new{matchId,ticket=ticket.Token,runToken});
            admit.EnsureSuccessStatusCode();
            var pin=Assert.IsType<RankedLoadout>(await admit.Content.ReadFromJsonAsync<RankedLoadout>(cancellationToken:Ct));
            Assert.Equal(i+1,pin.Slot);
            Assert.Equal(fixture.Players[i],pin.PlayerId);
            using var replayTicket=await Post("admit",new{matchId,ticket=ticket.Token,runToken});
            Assert.Equal(HttpStatusCode.Conflict,replayTicket.StatusCode);
        }
        using var started=await Post("start",new{matchId,runToken});
        Assert.Equal(HttpStatusCode.NoContent,started.StatusCode);
        RankedScore[] scores=[new(1,100),new(2,50),new(3,0),new(4,-100)];
        using var early=await Post("settle",new{matchId,runToken,terminalTick=14400,scores});
        Assert.Equal(HttpStatusCode.Conflict,early.StatusCode);
        Assert.Equal(0L,await LedgerCount(db,matchId));
        clock.Now=clock.Now.AddMinutes(8);
        using var wrong=await Post("settle",new{matchId,runToken=new string('0',64),terminalTick=14400,scores});
        Assert.Equal(HttpStatusCode.Conflict,wrong.StatusCode);
        using var finish=await Post("settle",new{matchId,runToken,terminalTick=14400,scores});
        Assert.Equal(HttpStatusCode.NoContent,finish.StatusCode);
        using var replay=await Post("settle",new{matchId,runToken,terminalTick=14400,scores=scores.Reverse().ToArray()});
        Assert.Equal(HttpStatusCode.NoContent,replay.StatusCode);
        using var abort=await Post("abort",new{matchId,runToken});
        Assert.Equal(HttpStatusCode.Conflict,abort.StatusCode);
        Assert.Equal(4L,await LedgerCount(db,matchId));
        var history=new Game.Maskyr.Infrastructures.Matchmaking.PostgresMatchHistory(db);
        var winner=Assert.Single((await history.GetAsync(fixture.Players[0],20,Ct)).Items,x=>x.Kind=="ranked");
        Assert.Equal("Victory",winner.Outcome);Assert.Equal(100,winner.AwardedXp);
        var loser=Assert.Single((await history.GetAsync(fixture.Players[1],20,Ct)).Items,x=>x.Kind=="ranked");
        Assert.Equal("Defeat",loser.Outcome);Assert.Equal(40,loser.AwardedXp);
        var exact=await history.GetMatchAsync(fixture.Players[0],matchId,Ct);
        Assert.Equal(winner,exact);
        Assert.True(exact!.HasTotalXpAfter);
        Assert.Equal(100L,exact.TotalXpAfter);
        Assert.Null(await history.GetMatchAsync(Guid.NewGuid(),matchId,Ct));
        Assert.Null(await history.GetMatchAsync(fixture.Players[0],Guid.NewGuid(),Ct));
        Assert.Equal(loser,await history.GetMatchAsync(fixture.Players[1],matchId,Ct));
    }

    [Fact]
    public async Task RankedInvitationPreflightIsReadOnlyAndBoundToOwnLiveTicketAndMatch()
    {
        using var db=Database();
        var fixture=await Fixture(db,"practice");
        var clock=new RunClock();
        var practice=new Game.Maskyr.Infrastructures.Matchmaking.PostgresMatchmakingStore(db,clock);
        await practice.ClosePracticeAsync(fixture.Id,"aborted",Ct);
        var allocator=new PostgresRankedAllocator(db,Policy(),clock);
        var allocation=Assert.IsType<RankedAllocation>(await allocator.AllocateAsync(fixture.Players,Ct));
        var match=allocation.Grant.MatchId;var grant=allocation.Grant.Token;
        var ticket=Assert.IsType<Game.Maskyr.Domains.Matchmaking.AdmissionTicket>(
            await allocator.IssueTicketAsync(match,fixture.Players[0],grant,Ct));
        Assert.False(await allocator.CheckInvitationAsync(match,fixture.Players[1],ticket.Token,Ct));
        Assert.False(await allocator.CheckInvitationAsync(Guid.NewGuid(),fixture.Players[0],ticket.Token,Ct));
        Assert.False(await allocator.CheckInvitationAsync(match,fixture.Players[0],grant,Ct));
        Assert.True(await allocator.CheckInvitationAsync(match,fixture.Players[0],ticket.Token,Ct));
        Assert.True(await allocator.CheckInvitationAsync(match,fixture.Players[0],ticket.Token,Ct));
        var rotated=Assert.IsType<Game.Maskyr.Domains.Matchmaking.AdmissionTicket>(
            await allocator.IssueTicketAsync(match,fixture.Players[0],grant,Ct));
        Assert.False(await allocator.CheckInvitationAsync(match,fixture.Players[0],ticket.Token,Ct));
        Assert.True(await allocator.CheckInvitationAsync(match,fixture.Players[0],rotated.Token,Ct));
        Assert.NotNull(await allocator.AdmitAsync(match,rotated.Token,grant,Ct));
        Assert.False(await allocator.CheckInvitationAsync(match,fixture.Players[0],rotated.Token,Ct));
        var other=Assert.IsType<Game.Maskyr.Domains.Matchmaking.AdmissionTicket>(
            await allocator.IssueTicketAsync(match,fixture.Players[1],grant,Ct));
        clock.Now=other.ExpiresAt;
        Assert.False(await allocator.CheckInvitationAsync(match,fixture.Players[1],other.Token,Ct));
        Assert.True(await new PostgresRankedRunStore(db,clock).AbortAsync(match,grant,Ct));
        Assert.False(await allocator.CheckInvitationAsync(match,fixture.Players[1],other.Token,Ct));
    }

    [Fact]
    public async Task RankedExposureCapsIncludeAbortsAndRotatedPairsAndExpireAtExactBoundary()
    {
        using var db=Database();
        var clock=new RunClock{Now=new DateTimeOffset(2044,1,1,12,0,0,TimeSpan.Zero)};
        var allocator=new PostgresRankedAllocator(db,Policy(),clock);
        var runs=new PostgresRankedRunStore(db,clock);
        var players=await NewPlayers(db,8);
        var first=players.Take(4).ToArray();
        for(int i=0;i<RankedRosterRules.PairLimit-1;i++)
        {
            var grant=Assert.IsType<RankedAllocation>(await allocator.AllocateAsync(first,Ct)).Grant;
            Assert.True(await runs.AbortAsync(grant.MatchId,grant.Token,Ct));
        }
        var competing=await Task.WhenAll(allocator.AllocateAsync(first,Ct),allocator.AllocateAsync(first.Reverse().ToArray(),Ct));
        var last=Assert.IsType<RankedAllocation>(Assert.Single(competing,a=>a!=null)).Grant;
        Assert.True(await runs.AbortAsync(last.MatchId,last.Token,Ct));
        Assert.Null(await allocator.AllocateAsync(first,Ct));
        Assert.Null(await allocator.AllocateAsync(new[]{players[1],players[0],players[4],players[5]},Ct));
        var legacy=await Fixture(db,"ranked",first);
        await PrepareRun(db,legacy.Id,clock,Policy());
        Assert.Null(await runs.IssueAsync(legacy.Id,Ct));
        // Release the unscoped fixture from ordinary allocation eligibility.
        await using(var c=await db.OpenAsync(Ct))
        await using(var cmd=c.CreateCommand())
        {
            cmd.CommandText="UPDATE maskyr_matches SET state='aborted',closed_at=@now WHERE id=@match";
            cmd.Parameters.AddWithValue("now",clock.Now);cmd.Parameters.AddWithValue("match",legacy.Id);
            await cmd.ExecuteNonQueryAsync(Ct);
        }
        var next=Assert.IsType<RankedAllocation>(await allocator.AllocateNextAsync(players,Ct));
        Assert.Equal(new[]{players[0],players[4],players[5],players[6]},next.Loadouts.Select(p=>p.PlayerId));
        Assert.True(await runs.AbortAsync(next.Grant.MatchId,next.Grant.Token,Ct));
        clock.Now=clock.Now.AddHours(1).AddTicks(-10);
        Assert.Null(await allocator.AllocateAsync(first,Ct));
        clock.Now=clock.Now.AddTicks(10);
        var allowed=Assert.IsType<RankedAllocation>(await allocator.AllocateAsync(first,Ct));
        Assert.Equal(first,allowed.Loadouts.Select(p=>p.PlayerId));
        Assert.Equal(0L,await LedgerCount(db,allowed.Grant.MatchId));
        Assert.True(await runs.AbortAsync(allowed.Grant.MatchId,allowed.Grant.Token,Ct));
    }

    [Fact]
    public async Task RankedExposurePerPlayerCapAndCandidateSelectionSkipIneligiblePlayers()
    {
        using var db=Database();
        var clock=new RunClock{Now=new DateTimeOffset(2045,1,1,12,0,0,TimeSpan.Zero)};
        var allocator=new PostgresRankedAllocator(db,Policy(),clock);
        var runs=new PostgresRankedRunStore(db,clock);
        var players=await NewPlayers(db,1+RankedRosterRules.PlayerLimit*3+8);
        for(int i=0;i<RankedRosterRules.PlayerLimit;i++)
        {
            var roster=new[]{players[0]}.Concat(players.Skip(1+i*3).Take(3)).ToArray();
            var allocation=Assert.IsType<RankedAllocation>(await allocator.AllocateAsync(roster,Ct));
            Assert.True(await runs.AbortAsync(allocation.Grant.MatchId,allocation.Grant.Token,Ct));
        }
        var fresh=players.TakeLast(8).ToArray();
        Assert.Null(await allocator.AllocateAsync(new[]{players[0],fresh[0],fresh[1],fresh[2]},Ct));
        var busy=Assert.IsType<RankedAllocation>(await allocator.AllocateAsync(fresh.Take(4).ToArray(),Ct));
        var candidates=new[]{players[0],Guid.NewGuid()}.Concat(fresh).ToArray();
        var next=Assert.IsType<RankedAllocation>(await allocator.AllocateNextAsync(candidates,Ct));
        Assert.Equal(fresh.Skip(4),next.Loadouts.Select(p=>p.PlayerId));
        Assert.Null(await allocator.AllocateNextAsync(candidates,Ct));
        Assert.Null(await allocator.AllocateNextAsync(new[]{fresh[0],fresh[0],fresh[1],fresh[2]},Ct));
        Assert.Null(await allocator.AllocateNextAsync(Enumerable.Range(0,17).Select(_=>Guid.NewGuid()).ToArray(),Ct));
        Assert.True(await runs.AbortAsync(busy.Grant.MatchId,busy.Grant.Token,Ct));
        Assert.True(await runs.AbortAsync(next.Grant.MatchId,next.Grant.Token,Ct));
    }

    [Fact]
    public async Task RankedQueuePreservesPriorityExpiresAndClaimsExactlyFourWithoutMixingPractice()
    {
        using var db=Database();
        var clock=new RunClock{Now=new DateTimeOffset(2046,1,1,12,0,0,TimeSpan.Zero)};
        var queue=new PostgresRankedIntentQueue(db,clock);
        var allocator=new PostgresRankedAllocator(db,Policy(),clock);
        var runs=new PostgresRankedRunStore(db,clock);
        var practice=new Game.Maskyr.Infrastructures.Matchmaking.PostgresMatchmakingStore(db,clock);
        var lobbies=new Game.Maskyr.Infrastructures.Matchmaking.PostgresPracticeLobbyStore(db,clock);
        var players=await NewPlayers(db,7);
        Assert.Equal("idle",(await queue.GetAsync(players[0],Ct)).State);
        Assert.Equal("queued",(await queue.JoinAsync(players[0],Ct)).State);
        clock.Now=clock.Now.AddSeconds(1);
        for(int i=1;i<6;i++)
        {
            Assert.Equal("queued",(await queue.JoinAsync(players[i],Ct)).State);
            clock.Now=clock.Now.AddSeconds(1);
        }
        Assert.Equal("queued",(await queue.JoinAsync(players[0],Ct)).State);
        Assert.Equal("busy",(await practice.JoinAsync(players[0],Ct)).State);
        Assert.Null(await practice.IssueAsync(players[0],Ct));
        Assert.Null(await lobbies.CreateAsync(players[0],"deathmatch",Ct));
        await queue.LeaveAsync(players[1],Ct);
        Assert.Equal("idle",(await queue.GetAsync(players[1],Ct)).State);
        Assert.Equal("queued",(await practice.JoinAsync(players[1],Ct)).State);
        Assert.Equal("busy",(await queue.JoinAsync(players[1],Ct)).State);
        Assert.True(await practice.LeaveAsync(players[1],Ct));
        var claims=await Task.WhenAll(allocator.AllocateQueuedAsync(Ct),allocator.AllocateQueuedAsync(Ct));
        var allocated=Assert.IsType<RankedAllocation>(Assert.Single(claims,a=>a!=null));
        Assert.Equal(new[]{players[0],players[2],players[3],players[4]},allocated.Loadouts.Select(p=>p.PlayerId));
        Assert.Equal("reserved",(await queue.GetAsync(players[0],Ct)).State);
        await queue.LeaveAsync(players[0],Ct);
        Assert.Equal("reserved",(await queue.GetAsync(players[0],Ct)).State);
        Assert.Equal("queued",(await queue.GetAsync(players[5],Ct)).State);
        Assert.True(await runs.AbortAsync(allocated.Grant.MatchId,allocated.Grant.Token,Ct));
        Assert.Equal("idle",(await queue.GetAsync(players[0],Ct)).State);
        var last=await queue.GetAsync(players[5],Ct);
        clock.Now=last.ExpiresAt!.Value.AddTicks(-10);
        Assert.Equal("queued",(await queue.GetAsync(players[5],Ct)).State);
        clock.Now=clock.Now.AddTicks(10);
        Assert.Equal("idle",(await queue.GetAsync(players[5],Ct)).State);
        Assert.Equal("idle",(await practice.GetAsync(players[5],Ct)).State);
        Assert.Null(await allocator.AllocateQueuedAsync(Ct));
    }

    [Fact]
    public async Task ManualRankedAllocationClearsOnlySelectedQueueIntentsAndExpiredJoinResetsPriority()
    {
        using var db=Database();
        var clock=new RunClock{Now=new DateTimeOffset(2047,1,1,12,0,0,TimeSpan.Zero)};
        var queue=new PostgresRankedIntentQueue(db,clock);
        var allocator=new PostgresRankedAllocator(db,Policy(),clock);
        var runs=new PostgresRankedRunStore(db,clock);
        var p=await NewPlayers(db,6);
        var expired=await queue.JoinAsync(p[0],Ct);
        clock.Now=clock.Now.AddSeconds(45);
        for(int i=1;i<5;i++)
        {
            await queue.JoinAsync(p[i],Ct);
            clock.Now=clock.Now.AddSeconds(1);
        }
        clock.Now=expired.ExpiresAt!.Value;
        Assert.Equal("queued",(await queue.JoinAsync(p[0],Ct)).State);
        var next=Assert.IsType<RankedAllocation>(await allocator.AllocateQueuedAsync(Ct));
        Assert.Equal(p.Skip(1).Take(4),next.Loadouts.Select(x=>x.PlayerId));
        Assert.Equal("queued",(await queue.GetAsync(p[0],Ct)).State);
        Assert.True(await runs.AbortAsync(next.Grant.MatchId,next.Grant.Token,Ct));
        var manual=Assert.IsType<RankedAllocation>(await allocator.AllocateAsync(new[]{p[0],p[1],p[2],p[5]},Ct));
        Assert.True(await runs.AbortAsync(manual.Grant.MatchId,manual.Grant.Token,Ct));
        Assert.Equal("idle",(await queue.GetAsync(p[0],Ct)).State);
    }

    [Fact]
    public async Task QueuedTicketDeliveryRequiresReadyRoomAndCannotRotateLiveTicket()
    {
        using var db=Database();
        var clock=new RunClock{Now=new DateTimeOffset(2048,1,1,12,0,0,TimeSpan.Zero)};
        var queue=new PostgresRankedIntentQueue(db,clock);
        var allocator=new PostgresRankedAllocator(db,Policy(),clock);
        var runs=new PostgresRankedRunStore(db,clock);
        var p=await NewPlayers(db,5);
        var manual=Assert.IsType<RankedAllocation>(await allocator.AllocateAsync(p.Take(4).ToArray(),Ct));
        Assert.False(await allocator.MarkReadyAsync(manual.Grant.MatchId,manual.Grant.Token,Ct));
        Assert.Null(await allocator.ClaimOwnTicketAsync(p[0],Ct));
        Assert.True(await runs.AbortAsync(manual.Grant.MatchId,manual.Grant.Token,Ct));
        for(int i=0;i<4;i++){await queue.JoinAsync(p[i],Ct);clock.Now=clock.Now.AddSeconds(1);}
        var allocation=Assert.IsType<RankedAllocation>(await allocator.AllocateQueuedAsync(Ct));
        var match=allocation.Grant.MatchId;var grant=allocation.Grant.Token;
        Assert.Null(await allocator.ClaimOwnTicketAsync(p[0],Ct));
        Assert.False(await allocator.MarkReadyAsync(match,manual.Grant.Token,Ct));
        Assert.True(await allocator.MarkReadyAsync(match,grant,Ct));
        Assert.True(await allocator.MarkReadyAsync(match,grant,Ct));
        Assert.Null(await allocator.ClaimOwnTicketAsync(p[4],Ct));
        var concurrent=await Task.WhenAll(allocator.ClaimOwnTicketAsync(p[0],Ct),allocator.ClaimOwnTicketAsync(p[0],Ct));
        var ticket=Assert.IsType<Game.Maskyr.Domains.Matchmaking.AdmissionTicket>(Assert.Single(concurrent,t=>t!=null));
        Assert.Equal(match,ticket.MatchId);
        Assert.True(await allocator.CheckInvitationAsync(match,p[0],ticket.Token,Ct));
        Assert.False(await allocator.CheckInvitationAsync(match,p[1],ticket.Token,Ct));
        Assert.Null(await allocator.ClaimOwnTicketAsync(p[0],Ct));
        Assert.Null(await allocator.IssueTicketAsync(match,p[0],grant,Ct));
        var second=Assert.IsType<Game.Maskyr.Domains.Matchmaking.AdmissionTicket>(await allocator.ClaimOwnTicketAsync(p[1],Ct));
        Assert.NotEqual(ticket.Token,second.Token);
        Assert.NotNull(await allocator.AdmitAsync(match,ticket.Token,grant,Ct));
        Assert.Null(await allocator.ClaimOwnTicketAsync(p[0],Ct));
        clock.Now=second.ExpiresAt;
        var replacement=Assert.IsType<Game.Maskyr.Domains.Matchmaking.AdmissionTicket>(await allocator.ClaimOwnTicketAsync(p[1],Ct));
        Assert.NotEqual(second.Token,replacement.Token);
        Assert.False(await allocator.CheckInvitationAsync(match,p[1],second.Token,Ct));
        clock.Now=clock.Now.AddSeconds(75);
        Assert.Null(await allocator.ClaimOwnTicketAsync(p[2],Ct));
        Assert.False(await allocator.MarkReadyAsync(match,grant,Ct));
        Assert.True(await runs.AbortAsync(match,grant,Ct));
        Assert.Null(await allocator.ClaimOwnTicketAsync(p[3],Ct));
        Assert.Equal(0L,await LedgerCount(db,match));
    }

    [Fact]
    public async Task LegacyPlayerWriterCannotAwardManagedPracticeOrRankedMatches()
    {
        using var db=Database();
        var legacy=new PostgresProgressionStore(db,Policy());
        var practice=await Fixture(db,"practice");
        var ranked=await Fixture(db,"ranked");
        foreach(var managed in new[]{practice,ranked})
        {
            await Assert.ThrowsAsync<InvalidOperationException>(()=>legacy.SettleAsync(managed.Id,managed.Players[0],MatchOutcome.Victory,Ct));
            Assert.Equal(0L,await LedgerCount(db,managed.Id));
        }
        var clock=new RunClock{Now=new DateTimeOffset(2049,1,1,12,0,0,TimeSpan.Zero)};
        var allocator=new PostgresRankedAllocator(db,Policy(),clock);
        var runs=new PostgresRankedRunStore(db,clock);
        var players=await NewPlayers(db,4);
        var allocation=Assert.IsType<RankedAllocation>(await allocator.AllocateAsync(players,Ct));
        var match=allocation.Grant.MatchId;var grant=allocation.Grant.Token;
        await Assert.ThrowsAsync<InvalidOperationException>(()=>legacy.SettleAsync(match,players[0],MatchOutcome.Victory,Ct));
        for(int i=0;i<4;i++)
        {
            var ticket=Assert.IsType<Game.Maskyr.Domains.Matchmaking.AdmissionTicket>(await allocator.IssueTicketAsync(match,players[i],grant,Ct));
            Assert.NotNull(await allocator.AdmitAsync(match,ticket.Token,grant,Ct));
        }
        Assert.True(await runs.StartAsync(match,grant,Ct));
        clock.Now=clock.Now.AddMinutes(8);
        var settlement=new PostgresRankedSettlement(db,Policy(),clock);
        RankedScore[] scores=[new(1,100),new(2,50),new(3,0),new(4,-100)];
        var awards=await settlement.SettleRunAsync(match,grant,14400,scores,Ct);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>legacy.SettleAsync(match,players[0],MatchOutcome.Victory,Ct));
        Assert.Equal(awards.ToArray(),(await settlement.SettleRunAsync(match,grant,14400,scores,Ct)).ToArray());
        Assert.Equal(4L,await LedgerCount(db,match));
        var standalone=Guid.NewGuid();
        var receipt=await legacy.SettleAsync(standalone,players[0],MatchOutcome.Victory,Ct);
        Assert.Equal(receipt,await legacy.SettleAsync(standalone,players[0],MatchOutcome.Victory,Ct));
        Assert.Equal(1L,await LedgerCount(db,standalone));
    }

    [Fact]
    public async Task AnomalousManagedResultPreventsGrantStartAbortAndAutomaticReconciliation()
    {
        using var db=Database();
        var clock=new RunClock{Now=new DateTimeOffset(2050,1,1,12,0,0,TimeSpan.Zero)};
        var runs=new PostgresRankedRunStore(db,clock);
        var settlement=new PostgresRankedSettlement(db,Policy(),clock);
        var unscoped=await Fixture(db,"ranked");
        await PrepareRun(db,unscoped.Id,clock,Policy());
        await InjectPartialLedger(db,unscoped.Id,unscoped.Players[0]);
        Assert.Null(await runs.IssueAsync(unscoped.Id,Ct));
        var scoped=await Fixture(db,"ranked");
        await PrepareRun(db,scoped.Id,clock,Policy());
        var grant=Assert.IsType<RankedRunGrant>(await runs.IssueAsync(scoped.Id,Ct));
        await AdmitRoster(db,scoped.Id,clock);
        // A partial draw has no XP ledger entry but is still an anomalous managed result.
        await using(var c=await db.OpenAsync(Ct))
        await using(var cmd=c.CreateCommand())
        {
            cmd.CommandText="INSERT INTO maskyr_ranked_results(match_id,player_id,slot,score,outcome,awarded_xp,total_xp_after) SELECT match_id,player_id,slot,0,'Draw',0,NULL FROM maskyr_match_members WHERE match_id=@match AND slot=1";
            cmd.Parameters.AddWithValue("match",scoped.Id);await cmd.ExecuteNonQueryAsync(Ct);
        }
        Assert.False(await runs.StartAsync(scoped.Id,grant.Token,Ct));
        Assert.False(await runs.AbortAsync(scoped.Id,grant.Token,Ct));
        clock.Now=clock.Now.AddMinutes(16);
        await runs.ReconcileExpiredAsync(100,Ct);
        Assert.Equal("allocated",await MatchState(db,scoped.Id));
        Assert.Equal("allocated",await MatchState(db,unscoped.Id));
        Assert.Equal(0L,await LedgerCount(db,scoped.Id));
        Assert.Equal(1L,await LedgerCount(db,unscoped.Id));
    }

    // Explicit corruption fixture, never through an authorized application writer.
    private static async Task InjectPartialLedger(PostgresConnection db,Guid match,Guid player)
    {
        await using var c=await db.OpenAsync(Ct);
        await using var cmd=c.CreateCommand();
        cmd.CommandText="""
            UPDATE maskyr_players SET total_xp=total_xp+100 WHERE id=@player;
            INSERT INTO maskyr_xp_ledger(match_id,player_id,outcome,policy_version,awarded_xp,total_xp_after)
                SELECT @match,id,'Victory','alpha-v1',100,total_xp FROM maskyr_players WHERE id=@player;
            """;
        cmd.Parameters.AddWithValue("match",match);cmd.Parameters.AddWithValue("player",player);
        await cmd.ExecuteNonQueryAsync(Ct);
    }

    [Fact]
    public async Task ScopedRatingIsAtomicPrivateAndNeverReappliedOnReplay()
    {
        using var db=Database();
        var clock=new RunClock{Now=new DateTimeOffset(2051,1,1,12,0,0,TimeSpan.Zero)};
        var allocator=new PostgresRankedAllocator(db,Policy(),clock);
        var runs=new PostgresRankedRunStore(db,clock);
        var settlement=new PostgresRankedSettlement(db,Policy(),clock);
        var ratings=new PostgresRankedRatingStore(db);
        var p=await NewPlayers(db,5);
        Assert.Equal(new RankedRatingView("elo-v1",1000,0,"provisional"),await ratings.GetAsync(p[0],Ct));
        var first=Assert.IsType<RankedAllocation>(await allocator.AllocateAsync(p.Take(4).ToArray(),Ct));
        Assert.Null(await ratings.GetChangeAsync(p[0],first.Grant.MatchId,Ct));
        for(int i=0;i<4;i++)
        {
            var ticket=Assert.IsType<Game.Maskyr.Domains.Matchmaking.AdmissionTicket>(await allocator.IssueTicketAsync(first.Grant.MatchId,p[i],first.Grant.Token,Ct));
            Assert.NotNull(await allocator.AdmitAsync(first.Grant.MatchId,ticket.Token,first.Grant.Token,Ct));
        }
        Assert.True(await runs.StartAsync(first.Grant.MatchId,first.Grant.Token,Ct));
        RankedScore[] scores=[new(1,100),new(2,50),new(3,0),new(4,-100)];
        await Assert.ThrowsAsync<InvalidOperationException>(()=>settlement.SettleRunAsync(first.Grant.MatchId,first.Grant.Token,14400,scores,Ct));
        Assert.Equal(0L,(await ratings.GetAsync(p[0],Ct)).Played);
        clock.Now=clock.Now.AddMinutes(8);
        var replies=await Task.WhenAll(settlement.SettleRunAsync(first.Grant.MatchId,first.Grant.Token,14400,scores,Ct),
            settlement.SettleRunAsync(first.Grant.MatchId,first.Grant.Token,14400,scores.Reverse().ToArray(),Ct));
        Assert.Equal(replies[0].ToArray(),replies[1].ToArray());
        var expected=new[]{1016,1005,995,984};
        for(int i=0;i<4;i++)
        {
            var change=Assert.IsType<RankedRatingChange>(await ratings.GetChangeAsync(p[i],first.Grant.MatchId,Ct));
            Assert.Equal(new RankedRatingChange(first.Grant.MatchId,"elo-v1",1000,expected[i],1),change);
            Assert.Equal(new RankedRatingView("elo-v1",expected[i],1,"provisional"),await ratings.GetAsync(p[i],Ct));
        }
        Assert.Null(await ratings.GetChangeAsync(p[4],first.Grant.MatchId,Ct));
        Assert.Null(await ratings.GetChangeAsync(p[0],Guid.NewGuid(),Ct));
        Assert.Equal(4L,await LedgerCount(db,first.Grant.MatchId));
        await Assert.ThrowsAsync<InvalidOperationException>(()=>settlement.SettleRunAsync(first.Grant.MatchId,first.Grant.Token,14400,
            [new(1,0),new(2,50),new(3,0),new(4,-100)],Ct));
        Assert.Equal(1L,(await ratings.GetAsync(p[0],Ct)).Played);
        var aborted=Assert.IsType<RankedAllocation>(await allocator.AllocateAsync(p.Take(4).ToArray(),Ct));
        Assert.True(await runs.AbortAsync(aborted.Grant.MatchId,aborted.Grant.Token,Ct));
        Assert.Null(await ratings.GetChangeAsync(p[0],aborted.Grant.MatchId,Ct));
        Assert.Equal(1L,(await ratings.GetAsync(p[0],Ct)).Played);
        var legacy=await Fixture(db,"ranked");
        await new PostgresRankedSettlement(db,Policy(),TimeProvider.System).SettleAsync(legacy.Id,scores,Ct);
        Assert.Equal(0L,(await ratings.GetAsync(legacy.Players[0],Ct)).Played);
        Assert.Null(await ratings.GetChangeAsync(legacy.Players[0],legacy.Id,Ct));
    }

    [Fact]
    public async Task ScopedRatingDrawsCountButOldUnversionedGrantsRemainUnrated()
    {
        using var db=Database();
        var clock=new RunClock{Now=new DateTimeOffset(2052,1,1,12,0,0,TimeSpan.Zero)};
        var allocator=new PostgresRankedAllocator(db,Policy(),clock);
        var runs=new PostgresRankedRunStore(db,clock);
        var settlement=new PostgresRankedSettlement(db,Policy(),clock);
        var ratings=new PostgresRankedRatingStore(db);
        var p=await NewPlayers(db,4);
        for(int run=0;run<2;run++)
        {
            var allocation=Assert.IsType<RankedAllocation>(await allocator.AllocateAsync(p,Ct));
            var id=allocation.Grant.MatchId;var token=allocation.Grant.Token;
            if(run==1)
            {
                await using var c=await db.OpenAsync(Ct);
                await using var cmd=c.CreateCommand();
                cmd.CommandText="UPDATE maskyr_ranked_runs SET rating_version=NULL WHERE match_id=@match";
                cmd.Parameters.AddWithValue("match",id);await cmd.ExecuteNonQueryAsync(Ct);
            }
            await AdmitRoster(db,id,clock);
            Assert.True(await runs.StartAsync(id,token,Ct));
            clock.Now=clock.Now.AddMinutes(8);
            await settlement.SettleRunAsync(id,token,14400,[new(1,0),new(2,0),new(3,0),new(4,0)],Ct);
            Assert.Equal(0L,await LedgerCount(db,id));
            foreach(var player in p)
            {
                Assert.Equal(new RankedRatingView("elo-v1",1000,1,"provisional"),await ratings.GetAsync(player,Ct));
                if(run==0)Assert.Equal(new RankedRatingChange(id,"elo-v1",1000,1000,1),await ratings.GetChangeAsync(player,id,Ct));
                else Assert.Null(await ratings.GetChangeAsync(player,id,Ct));
            }
        }
    }

    [Fact]
    public async Task QueuedRatingSelectionSkipsIncompatibleCandidateAndExpandsOnlyAfterAllWait()
    {
        using var db=Database();
        var clock=new RunClock{Now=new DateTimeOffset(2053,1,1,12,0,0,TimeSpan.Zero)};
        var queue=new PostgresRankedIntentQueue(db,clock);
        var allocator=new PostgresRankedAllocator(db,Policy(),clock);
        var runs=new PostgresRankedRunStore(db,clock);
        var p=await NewPlayers(db,9);
        // Controlled matchmaking fixture: seed current rating, not historical match receipts.
        await using(var c=await db.OpenAsync(Ct))
        await using(var cmd=c.CreateCommand())
        {
            cmd.CommandText="INSERT INTO maskyr_ranked_ratings(player_id,policy_version,rating,played) VALUES(@a,'elo-v1',1500,10),(@b,'elo-v1',1600,10)";
            cmd.Parameters.AddWithValue("a",p[3]);cmd.Parameters.AddWithValue("b",p[8]);
            await cmd.ExecuteNonQueryAsync(Ct);
        }
        for(int i=0;i<5;i++){await queue.JoinAsync(p[i],Ct);clock.Now=clock.Now.AddSeconds(1);}
        var selected=Assert.IsType<RankedAllocation>(await allocator.AllocateQueuedAsync(Ct));
        Assert.Equal(new[]{p[0],p[1],p[2],p[4]},selected.Loadouts.Select(x=>x.PlayerId));
        Assert.Equal("queued",(await queue.GetAsync(p[3],Ct)).State);
        Assert.True(await runs.AbortAsync(selected.Grant.MatchId,selected.Grant.Token,Ct));
        await queue.LeaveAsync(p[3],Ct);
        for(int i=5;i<8;i++)await queue.JoinAsync(p[i],Ct);
        clock.Now=clock.Now.AddSeconds(30);
        await queue.JoinAsync(p[8],Ct);
        Assert.Null(await allocator.AllocateQueuedAsync(Ct));
        clock.Now=clock.Now.AddSeconds(29);
        for(int i=5;i<8;i++)await queue.JoinAsync(p[i],Ct);
        Assert.Null(await allocator.AllocateQueuedAsync(Ct));
        clock.Now=clock.Now.AddSeconds(30);
        Assert.Null(await allocator.AllocateQueuedAsync(Ct));
        clock.Now=clock.Now.AddSeconds(1);
        var expanded=Assert.IsType<RankedAllocation>(await allocator.AllocateQueuedAsync(Ct));
        Assert.True(p.Skip(5).ToHashSet().SetEquals(expanded.Loadouts.Select(x=>x.PlayerId)));
        Assert.True(await runs.AbortAsync(expanded.Grant.MatchId,expanded.Grant.Token,Ct));
        // Explicit operator practice of a mixed-skill roster is not the automatic queue.
        var manual=Assert.IsType<RankedAllocation>(await allocator.AllocateAsync(p.Skip(5).ToArray(),Ct));
        Assert.True(await runs.AbortAsync(manual.Grant.MatchId,manual.Grant.Token,Ct));
    }

    [Fact]
    public async Task RatingFailureRollsBackWholeSettlementAndMissingRatedReplayIsRejected()
    {
        using var db=Database();
        var clock=new RunClock{Now=new DateTimeOffset(2054,1,1,12,0,0,TimeSpan.Zero)};
        var allocator=new PostgresRankedAllocator(db,Policy(),clock);
        var runs=new PostgresRankedRunStore(db,clock);
        var settlement=new PostgresRankedSettlement(db,Policy(),clock);
        var ratings=new PostgresRankedRatingStore(db);
        var players=await NewPlayers(db,4);
        var allocation=Assert.IsType<RankedAllocation>(await allocator.AllocateAsync(players,Ct));
        var match=allocation.Grant.MatchId;var token=allocation.Grant.Token;
        await AdmitRoster(db,match,clock);
        Assert.True(await runs.StartAsync(match,token,Ct));
        clock.Now=clock.Now.AddMinutes(8);
        // Deliberate isolated corruption fixture: count overflow happens inside the
        // rating writer after the ordinary authoritative result/XP writes.
        await using(var c=await db.OpenAsync(Ct))
        await using(var cmd=c.CreateCommand())
        {
            cmd.CommandText="INSERT INTO maskyr_ranked_ratings(player_id,policy_version,rating,played) VALUES(@player,'elo-v1',1000,@played)";
            cmd.Parameters.AddWithValue("player",players[0]);cmd.Parameters.AddWithValue("played",long.MaxValue);
            await cmd.ExecuteNonQueryAsync(Ct);
        }
        RankedScore[] scores=[new(1,100),new(2,50),new(3,0),new(4,-100)];
        await Assert.ThrowsAsync<OverflowException>(()=>settlement.SettleRunAsync(match,token,14400,scores,Ct));
        Assert.Equal("allocated",await MatchState(db,match));
        Assert.Equal(0L,await LedgerCount(db,match));
        foreach(var player in players.Skip(1))
            Assert.Equal(0L,(await ratings.GetAsync(player,Ct)).Played);
        await using(var c=await db.OpenAsync(Ct))
        await using(var cmd=c.CreateCommand())
        {
            cmd.CommandText="""
                SELECT (SELECT count(*) FROM maskyr_ranked_results WHERE match_id=@match)
                  + (SELECT count(*) FROM maskyr_ranked_rating_changes WHERE match_id=@match)
                  + (SELECT sum(total_xp) FROM maskyr_players WHERE id=ANY(@players))
                """;
            cmd.Parameters.AddWithValue("match",match);cmd.Parameters.AddWithValue("players",players);
            Assert.Equal(0m,Convert.ToDecimal(await cmd.ExecuteScalarAsync(Ct)));
            cmd.CommandText="DELETE FROM maskyr_ranked_ratings WHERE player_id=@player";
            cmd.Parameters.AddWithValue("player",players[0]);await cmd.ExecuteNonQueryAsync(Ct);
        }
        var original=await settlement.SettleRunAsync(match,token,14400,scores,Ct);
        Assert.Equal(4,original.Count);
        await using(var c=await db.OpenAsync(Ct))
        await using(var cmd=c.CreateCommand())
        {
            cmd.CommandText="DELETE FROM maskyr_ranked_rating_changes WHERE match_id=@match AND player_id=@player";
            cmd.Parameters.AddWithValue("match",match);cmd.Parameters.AddWithValue("player",players[0]);
            await cmd.ExecuteNonQueryAsync(Ct);
        }
        await Assert.ThrowsAsync<InvalidOperationException>(()=>settlement.SettleRunAsync(match,token,14400,scores,Ct));
        Assert.Equal("completed",await MatchState(db,match));
        Assert.Equal(4L,await LedgerCount(db,match));
        Assert.Equal(1L,(await ratings.GetAsync(players[0],Ct)).Played);
        Assert.Null(await ratings.GetChangeAsync(players[0],match,Ct));
    }

    [Fact]
    public async Task PrivateRatingHistoryPagesByPlayedOrdinalAndStandingSharesRanksAfterPlacement()
    {
        using var db=Database();
        var clock=new RunClock{Now=new DateTimeOffset(2055,1,1,12,0,0,TimeSpan.Zero)};
        var allocator=new PostgresRankedAllocator(db,Policy(),clock);
        var runs=new PostgresRankedRunStore(db,clock);
        var settlement=new PostgresRankedSettlement(db,Policy(),clock);
        var ratings=new PostgresRankedRatingStore(db);
        var p=await NewPlayers(db,5);
        var initial=await ratings.GetStandingAsync(p[4],Ct);
        Assert.Equal(1000,initial.Rating);Assert.Equal(1000,initial.PeakRating);
        Assert.False(initial.HasPosition);Assert.Null(initial.Position);
        Assert.Empty((await ratings.GetHistoryAsync(p[4],20,null,Ct)).Items);
        var matches=new List<Guid>();
        for(int i=0;i<11;i++)
        {
            var a=Assert.IsType<RankedAllocation>(await allocator.AllocateAsync(p.Take(4).ToArray(),Ct));
            matches.Add(a.Grant.MatchId);
            await AdmitRoster(db,a.Grant.MatchId,clock);
            Assert.True(await runs.StartAsync(a.Grant.MatchId,a.Grant.Token,Ct));
            clock.Now=clock.Now.AddMinutes(8);
            await settlement.SettleRunAsync(a.Grant.MatchId,a.Grant.Token,14400,[new(1,100),new(2,100),new(3,0),new(4,0)],Ct);
            if(i==8)Assert.False((await ratings.GetStandingAsync(p[0],Ct)).HasPosition);
            clock.Now=clock.Now.AddHours(1);
        }
        var first=await ratings.GetHistoryAsync(p[0],3,null,Ct);
        Assert.Equal(new long[]{11,10,9},first.Items.Select(x=>x.PlayedAfter));
        Assert.Equal(matches.TakeLast(3).Reverse(),first.Items.Select(x=>x.MatchId));
        Assert.True(first.HasMore);Assert.Equal(9L,first.NextBeforePlayed);
        Assert.All(first.Items,x=>Assert.Equal("elo-v1",x.PolicyVersion));
        var second=await ratings.GetHistoryAsync(p[0],3,first.NextBeforePlayed,Ct);
        Assert.Equal(new long[]{8,7,6},second.Items.Select(x=>x.PlayedAfter));
        var rest=await ratings.GetHistoryAsync(p[0],50,second.NextBeforePlayed,Ct);
        Assert.Equal(new long[]{5,4,3,2,1},rest.Items.Select(x=>x.PlayedAfter));
        Assert.False(rest.HasMore);Assert.Null(rest.NextBeforePlayed);
        Assert.Empty((await ratings.GetHistoryAsync(p[0],20,1,Ct)).Items);
        Assert.Empty((await ratings.GetHistoryAsync(p[4],20,null,Ct)).Items);
        var high=await ratings.GetStandingAsync(p[0],Ct);
        var tied=await ratings.GetStandingAsync(p[1],Ct);
        var low=await ratings.GetStandingAsync(p[2],Ct);
        Assert.Equal(11L,high.Played);Assert.Equal(high.Rating,high.PeakRating);
        Assert.Equal(high.Position,tied.Position);Assert.True(high.HasPosition);
        Assert.True(low.Position>high.Position);Assert.Equal(1000,low.PeakRating);
        Assert.True(high.Participants>=4);
        Assert.Equal(high.Participants,(await ratings.GetStandingAsync(p[4],Ct)).Participants);
        var aborted=Assert.IsType<RankedAllocation>(await allocator.AllocateAsync(p.Take(4).ToArray(),Ct));
        Assert.True(await runs.AbortAsync(aborted.Grant.MatchId,aborted.Grant.Token,Ct));
        Assert.Equal(11,(await ratings.GetHistoryAsync(p[0],50,null,Ct)).Items.Count);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(()=>ratings.GetHistoryAsync(p[0],0,null,Ct));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(()=>ratings.GetHistoryAsync(p[0],51,null,Ct));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(()=>ratings.GetHistoryAsync(p[0],20,0,Ct));
    }

    [Fact]
    public async Task RankedResumeRequiresStartedScopedMembershipAndOneUseTicket()
    {
        using var db=Database();
        var clock=new RunClock{Now=new DateTimeOffset(2056,1,1,12,0,0,TimeSpan.Zero)};
        var allocator=new PostgresRankedAllocator(db,Policy(),clock);
        var runs=new PostgresRankedRunStore(db,clock);
        var resume=new PostgresRankedResumeStore(db,clock);
        var p=await NewPlayers(db,5);
        var a=Assert.IsType<RankedAllocation>(await allocator.AllocateAsync(p.Take(4).ToArray(),Ct));
        var match=a.Grant.MatchId;var grant=a.Grant.Token;
        Assert.False(await resume.OpenAsync(match,p[0],grant,Ct));
        Assert.Null(await resume.ClaimAsync(p[0],match,Ct));
        await AdmitRoster(db,match,clock);
        Assert.True(await runs.StartAsync(match,grant,Ct));
        Assert.False(await resume.OpenAsync(match,p[0],new string('F',64),Ct));
        Assert.False(await resume.OpenAsync(match,p[4],grant,Ct));
        Assert.Null(await resume.ClaimAsync(p[0],match,Ct));
        Assert.True(await resume.OpenAsync(match,p[0],grant,Ct));
        Assert.Null(await resume.ClaimAsync(p[1],match,Ct));
        Assert.Null(await resume.ClaimAsync(p[0],Guid.NewGuid(),Ct));
        var claims=await Task.WhenAll(resume.ClaimAsync(p[0],match,Ct),resume.ClaimAsync(p[0],match,Ct));
        var ticket=Assert.IsType<Game.Maskyr.Domains.Matchmaking.AdmissionTicket>(Assert.Single(claims,t=>t!=null));
        Assert.Equal(clock.Now.AddSeconds(10),ticket.ExpiresAt);
        Assert.Null(await allocator.AdmitAsync(match,ticket.Token,grant,Ct));
        Assert.Null(await resume.ConsumeAsync(match,ticket.Token,new string('F',64),Ct));
        var consumed=await Task.WhenAll(resume.ConsumeAsync(match,ticket.Token,grant,Ct),resume.ConsumeAsync(match,ticket.Token,grant,Ct));
        var pin=Assert.IsType<RankedLoadout>(Assert.Single(consumed,x=>x!=null));
        Assert.Equal(p[0],pin.PlayerId);Assert.Equal(1,pin.Slot);
        Assert.False(await resume.OpenAsync(match,p[0],grant,Ct));
        Assert.Null(await resume.ClaimAsync(p[0],match,Ct));
        Assert.True(await resume.OpenAsync(match,p[1],grant,Ct));
        var deadline=clock.Now.AddSeconds(15);
        clock.Now=clock.Now.AddSeconds(9);
        Assert.True(await resume.OpenAsync(match,p[1],grant,Ct)); // cannot extend
        var shortTicket=Assert.IsType<Game.Maskyr.Domains.Matchmaking.AdmissionTicket>(await resume.ClaimAsync(p[1],match,Ct));
        Assert.Equal(deadline,shortTicket.ExpiresAt);
        clock.Now=deadline;
        Assert.Null(await resume.ConsumeAsync(match,shortTicket.Token,grant,Ct));
        Assert.False(await resume.OpenAsync(match,p[1],grant,Ct));
        Assert.True(await resume.OpenAsync(match,p[2],grant,Ct));
        Assert.True(await runs.AbortAsync(match,grant,Ct));
        Assert.Null(await resume.ClaimAsync(p[2],match,Ct));
        Assert.Equal(0L,await LedgerCount(db,match));
    }

    private static async Task<Guid[]> NewPlayers(PostgresConnection db,int count)
    {
        await new SchemaMigrator(db).MigrateAsync(Ct);
        var players=new Guid[count];
        for(int i=0;i<count;i++)
        {
            Assert.True(ExternalIdentity.TryCreate("https://ranked-roster.test",Guid.NewGuid().ToString("N"),out var identity));
            players[i]=(await new PostgresPlayerStore(db).FindOrCreateAsync(identity!,Ct)).Id;
        }
        return players;
    }

    private static async Task<string> MatchState(PostgresConnection db,Guid match)
    {
        await using var c=await db.OpenAsync(Ct);
        await using var cmd=c.CreateCommand();
        cmd.CommandText="SELECT state FROM maskyr_matches WHERE id=@match";
        cmd.Parameters.AddWithValue("match",match);
        return Assert.IsType<string>(await cmd.ExecuteScalarAsync(Ct));
    }

    private static async Task AssertReconciled(PostgresConnection db,Guid match)
    {
        await using var c=await db.OpenAsync(Ct);
        await using var cmd=c.CreateCommand();
        cmd.CommandText="""
            SELECT m.state='aborted' AND m.closed_at IS NOT NULL AND r.revoked_at IS NOT NULL
              AND NOT EXISTS(SELECT 1 FROM maskyr_match_members p WHERE p.match_id=m.id
                AND (p.ticket_hash IS NOT NULL OR p.ticket_until IS NOT NULL))
            FROM maskyr_matches m JOIN maskyr_ranked_runs r ON r.match_id=m.id WHERE m.id=@match
            """;
        cmd.Parameters.AddWithValue("match",match);
        Assert.True(Assert.IsType<bool>(await cmd.ExecuteScalarAsync(Ct)));
    }

    private sealed class RunClock:TimeProvider
    {
        public DateTimeOffset Now=DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow()=>Now;
    }

    private static async Task PrepareRun(PostgresConnection db,Guid match,RunClock clock,ProgressionPolicy policy)
    {
        await using(var c=await db.OpenAsync(Ct))
        await using(var cmd=c.CreateCommand())
        {
            cmd.CommandText="UPDATE maskyr_match_members SET admitted_at=NULL WHERE match_id=@match; UPDATE maskyr_matches SET created_at=@now,admission_until=@admit,expires_at=@expires WHERE id=@match";
            cmd.Parameters.AddWithValue("match",match);cmd.Parameters.AddWithValue("now",clock.Now);
            cmd.Parameters.AddWithValue("admit",clock.Now.AddMinutes(2));cmd.Parameters.AddWithValue("expires",clock.Now.AddMinutes(15));
            await cmd.ExecuteNonQueryAsync(Ct);
        }
        await new PostgresRankedLoadoutPinning(db,policy,clock).PinAsync(match,Ct);
    }

    private static async Task AdmitRoster(PostgresConnection db,Guid match,RunClock clock)
    {
        await using var c=await db.OpenAsync(Ct);
        await using var cmd=c.CreateCommand();
        cmd.CommandText="UPDATE maskyr_match_members SET admitted_at=@now WHERE match_id=@match";
        cmd.Parameters.AddWithValue("match",match);cmd.Parameters.AddWithValue("now",clock.Now);
        await cmd.ExecuteNonQueryAsync(Ct);
    }

    private static async Task<(Guid Id,Guid[] Players)> Fixture(PostgresConnection db,string kind,Guid[]? existingPlayers=null)
    {
        await new SchemaMigrator(db).MigrateAsync(Ct);
        var players=existingPlayers??new Guid[4];
        for(int i=0;existingPlayers==null&&i<4;i++)
        {
            Assert.True(ExternalIdentity.TryCreate("https://ranked.test",Guid.NewGuid().ToString("N"),out var identity));
            players[i]=(await new PostgresPlayerStore(db).FindOrCreateAsync(identity!,Ct)).Id;
        }
        var match=Guid.NewGuid();
        await using var c=await db.OpenAsync(Ct);
        await using var tx=await c.BeginTransactionAsync(Ct);
        await using(var cmd=c.CreateCommand())
        {
            cmd.Transaction=tx;
            cmd.CommandText="""
                INSERT INTO maskyr_matches(id,mode,policy_version,created_at,admission_until,expires_at,kind)
                VALUES(@match,'deathmatch','alpha-v1',now()-interval '10 minutes',now()-interval '8 minutes',now()+interval '5 minutes',@kind)
                """;
            cmd.Parameters.AddWithValue("match",match);cmd.Parameters.AddWithValue("kind",kind);
            await cmd.ExecuteNonQueryAsync(Ct);
        }
        for(int i=0;i<4;i++)
        {
            await using var cmd=c.CreateCommand();cmd.Transaction=tx;
            cmd.CommandText="INSERT INTO maskyr_match_members(match_id,player_id,slot,admitted_at) VALUES(@match,@player,@slot,now()-interval '9 minutes')";
            cmd.Parameters.AddWithValue("match",match);cmd.Parameters.AddWithValue("player",players[i]);cmd.Parameters.AddWithValue("slot",i+1);
            await cmd.ExecuteNonQueryAsync(Ct);
        }
        await tx.CommitAsync(Ct);
        return (match,players);
    }

    private static async Task<long> LedgerCount(PostgresConnection db,Guid match)
    {
        await using var c=await db.OpenAsync(Ct);
        await using var cmd=c.CreateCommand();
        cmd.CommandText="SELECT count(*) FROM maskyr_xp_ledger WHERE match_id=@match";
        cmd.Parameters.AddWithValue("match",match);
        return Assert.IsType<long>(await cmd.ExecuteScalarAsync(Ct));
    }
}

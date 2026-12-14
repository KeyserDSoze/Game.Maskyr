using Game.Maskyr.Domains.Players;
using Game.Maskyr.Domains.Matchmaking;
using Game.Maskyr.Infrastructures.Matchmaking;
using Game.Maskyr.Infrastructures.Persistence;
using Game.Maskyr.Infrastructures.Players;
using Xunit;

namespace Game.Maskyr.Applications.Tests;

[Trait("Category","Postgres")]
public sealed class PostgresMatchmakingTests
{
    private static readonly CancellationToken Ct=CancellationToken.None;
    private static PostgresConnection Database()=>new(Environment.GetEnvironmentVariable("MASKYR_TEST_POSTGRES")
        ?? throw new InvalidOperationException("Run the isolated PostgreSQL smoke script."),null);

    private static async Task<Guid[]> Players(PostgresConnection db,int count)
    {
        await new SchemaMigrator(db).MigrateAsync(Ct);
        // Only this test class uses the matchmaking queue; smoke DB is disposable.
        await using(var connection=await db.OpenAsync(Ct))
        await using(var command=connection.CreateCommand())
        {
            command.CommandText="DELETE FROM maskyr_match_queue";
            await command.ExecuteNonQueryAsync(Ct);
        }
        var players=new Guid[count];
        for(int i=0;i<count;i++)
        {
            Assert.True(ExternalIdentity.TryCreate("https://matchmaking.test",Guid.NewGuid().ToString("N"),out var identity));
            players[i]=(await new PostgresPlayerStore(db).FindOrCreateAsync(identity!,Ct)).Id;
        }
        return players;
    }

    [Fact]
    public async Task FourConcurrentPlayersReceiveOneRosterAndDuplicateJoinIsIdempotent()
    {
        using var db=Database();
        var ids=await Players(db,4);
        var store=new PostgresMatchmakingStore(db,TimeProvider.System);
        await Task.WhenAll(ids.Select(id=>store.JoinAsync(id,Ct)));
        var views=await Task.WhenAll(ids.Select(id=>store.GetAsync(id,Ct)));
        Assert.All(views,v=>Assert.Equal("assigned",v.State));
        Assert.Single(views.Select(v=>v.MatchId).Distinct());
        Assert.Equal(4,views.Select(v=>v.Slot).Distinct().Count());
        Assert.Equal(views[0],await store.JoinAsync(ids[0],Ct));
        Assert.False(await store.LeaveAsync(ids[0],Ct));
    }

    [Fact]
    public async Task QueueExpiresAndCanBeCancelledBeforeAssignment()
    {
        using var db=Database();
        var ids=await Players(db,4);
        var clock=new ManualClock();
        var store=new PostgresMatchmakingStore(db,clock);
        Assert.Equal("queued",(await store.JoinAsync(ids[0],Ct)).State);
        Assert.True(await store.LeaveAsync(ids[0],Ct));
        Assert.Equal("idle",(await store.GetAsync(ids[0],Ct)).State);
        await store.JoinAsync(ids[1],Ct);
        clock.Now=clock.Now.AddSeconds(91);
        Assert.Equal("idle",(await store.GetAsync(ids[1],Ct)).State);
        await Task.WhenAll(new[]{ids[0],ids[2],ids[3]}.Select(id=>store.JoinAsync(id,Ct)));
        Assert.Equal("queued",(await store.GetAsync(ids[0],Ct)).State);
    }

    [Fact]
    public async Task TicketsAreScopedRotatableExpiringAndConsumedExactlyOnce()
    {
        using var db=Database();
        var ids=await Players(db,4);
        var clock=new ManualClock();
        var store=new PostgresMatchmakingStore(db,clock);
        foreach(var id in ids) await store.JoinAsync(id,Ct);
        var match=(await store.GetAsync(ids[0],Ct)).MatchId!.Value;
        var old=Assert.IsType<AdmissionTicket>(await store.IssueAsync(ids[0],Ct));
        var fresh=Assert.IsType<AdmissionTicket>(await store.IssueAsync(ids[0],Ct));
        Assert.NotEqual(old.Token,fresh.Token);
        Assert.Null(await store.ConsumeAsync(match,old.Token,Ct));
        Assert.Null(await store.ConsumeAsync(Guid.NewGuid(),fresh.Token,Ct));
        var admissions=await Task.WhenAll(Enumerable.Range(0,8).Select(_=>store.ConsumeAsync(match,fresh.Token,Ct)));
        var admission=Assert.Single(admissions,x=>x!=null);
        Assert.Equal(ids[0],admission!.PlayerId);
        Assert.Equal(match,admission.MatchId);
        Assert.Null(await store.IssueAsync(ids[0],Ct));
        var expiring=Assert.IsType<AdmissionTicket>(await store.IssueAsync(ids[1],Ct));
        clock.Now=clock.Now.AddSeconds(46);
        Assert.Null(await store.ConsumeAsync(match,expiring.Token,Ct));
        clock.Now=clock.Now.AddMinutes(16);
        Assert.Equal("idle",(await store.GetAsync(ids[0],Ct)).State);
    }

    [Fact]
    public async Task PracticeClosureReleasesPlayersAndRevokesOutstandingTickets()
    {
        using var db=Database();
        var ids=await Players(db,4);
        var store=new PostgresMatchmakingStore(db,TimeProvider.System);
        foreach(var id in ids) await store.JoinAsync(id,Ct);
        var match=(await store.GetAsync(ids[0],Ct)).MatchId!.Value;
        var ticket=Assert.IsType<AdmissionTicket>(await store.IssueAsync(ids[0],Ct));
        var pending=Assert.IsType<AdmissionTicket>(await store.IssueAsync(ids[1],Ct));
        Assert.False(await store.ClosePracticeAsync(match,"aborted",Ct));
        Assert.NotNull(await store.ConsumeAsync(match,ticket.Token,Ct));
        Assert.False(await store.ClosePracticeAsync(match,"completed",Ct));
        Assert.True(await store.ClosePracticeAsync(match,"aborted",Ct));
        Assert.True(await store.ClosePracticeAsync(match,"aborted",Ct));
        Assert.False(await store.ClosePracticeAsync(match,"completed",Ct));
        Assert.Null(await store.ConsumeAsync(match,pending.Token,Ct));
        Assert.All(await Task.WhenAll(ids.Select(id=>store.GetAsync(id,Ct))),v=>Assert.Equal("idle",v.State));
        Assert.Equal("queued",(await store.JoinAsync(ids[0],Ct)).State);
    }

    [Fact]
    public async Task PracticeQueuesAreIsolatedByModeAndSwitchResetsQueue()
    {
        using var db=Database();
        var ids=await Players(db,8);
        var store=new PostgresMatchmakingStore(db,TimeProvider.System);
        for(int i=0;i<3;i++)await store.JoinAsync(ids[i],Ct,"wanted");
        for(int i=4;i<7;i++)await store.JoinAsync(ids[i],Ct,"assassinate");
        Assert.All(await Task.WhenAll(new[]{ids[0],ids[4]}.Select(id=>store.GetAsync(id,Ct))),v=>Assert.Equal("queued",v.State));
        await store.JoinAsync(ids[3],Ct,"wanted");
        var wanted=await store.GetAsync(ids[0],Ct);
        Assert.Equal("wanted",wanted.Mode);Assert.Equal("assigned",wanted.State);
        Assert.Equal("queued",(await store.GetAsync(ids[4],Ct)).State);
        await store.JoinAsync(ids[7],Ct,"assassinate");
        var other=await store.GetAsync(ids[4],Ct);
        Assert.Equal("assassinate",other.Mode);Assert.Equal("assigned",other.State);
        Assert.NotEqual(wanted.MatchId,other.MatchId);
        Assert.Equal(wanted,await store.JoinAsync(ids[0],Ct,"assassinate"));
        var ticket=Assert.IsType<AdmissionTicket>(await store.IssueAsync(ids[0],Ct));
        var admission=await store.ConsumeAsync(wanted.MatchId!.Value,ticket.Token,Ct);
        Assert.Equal("wanted",admission!.Mode);
        Assert.Equal("practice",admission.Kind);
    }

    [Fact]
    public async Task ChangingUnassignedModeMovesPlayerWithoutDuplicateQueueEntry()
    {
        using var db=Database();
        var ids=await Players(db,5);
        var store=new PostgresMatchmakingStore(db,TimeProvider.System);
        await store.JoinAsync(ids[0],Ct,"wanted");
        Assert.Equal("assassinate",(await store.JoinAsync(ids[0],Ct,"assassinate")).Mode);
        for(int i=1;i<4;i++)await store.JoinAsync(ids[i],Ct,"wanted");
        Assert.Equal("queued",(await store.GetAsync(ids[1],Ct)).State);
        await store.JoinAsync(ids[4],Ct,"wanted");
        Assert.Equal("assigned",(await store.GetAsync(ids[1],Ct)).State);
        Assert.Equal("queued",(await store.GetAsync(ids[0],Ct)).State);
        await Assert.ThrowsAsync<ArgumentException>(()=>store.JoinAsync(ids[0],Ct,"ranked"));
    }

    [Fact]
    public async Task CompletedPracticePersistsOwnScoreWithoutXpAndRejectsConflictingReplay()
    {
        using var db=Database();
        var ids=await Players(db,5);
        var store=new PostgresMatchmakingStore(db,TimeProvider.System);
        foreach(var id in ids.Take(4))await store.JoinAsync(id,Ct,"wanted");
        var match=(await store.GetAsync(ids[0],Ct)).MatchId!.Value;
        var slotByPlayer=new Dictionary<Guid,int>();
        foreach(var id in ids.Take(4))
        {
            var ticket=Assert.IsType<AdmissionTicket>(await store.IssueAsync(id,Ct));
            var admission=await store.ConsumeAsync(match,ticket.Token,Ct);
            slotByPlayer.Add(id,admission!.Slot);
        }
        PracticeScore[] scores=[new(1,100),new(2,50),new(3,0),new(4,-100)];
        Assert.True(await store.ClosePracticeAsync(match,"completed",Ct,scores));
        Assert.True(await store.ClosePracticeAsync(match,"completed",Ct,scores.Reverse().ToArray()));
        Assert.False(await store.ClosePracticeAsync(match,"completed",Ct,[new(1,0),new(2,50),new(3,0),new(4,-100)]));
        var history=new PostgresMatchHistory(db);
        foreach(var id in ids.Take(4))
        {
            var item=Assert.Single((await history.GetAsync(id,20,Ct)).Items);
            Assert.Equal(match,item.MatchId);
            Assert.Equal("wanted",item.Mode);
            Assert.Equal(scores[slotByPlayer[id]-1].Score,item.Score);
            Assert.Equal(slotByPlayer[id]==1?"Victory":"Defeat",item.Outcome);
            Assert.Equal(0,item.AwardedXp);
            Assert.Null(item.TotalXpAfter);
        }
        Assert.Empty((await history.GetAsync(ids[4],20,Ct)).Items);
        await using var c=await db.OpenAsync(Ct);
        await using var command=c.CreateCommand();
        command.CommandText="SELECT count(*) FROM maskyr_xp_ledger WHERE match_id=@match";
        command.Parameters.AddWithValue("match",match);
        Assert.Equal(0L,await command.ExecuteScalarAsync(Ct));
    }

    [Fact]
    public async Task ManhuntPersistsBothWinningTeamMembersAndRejectsConflictingReplay()
    {
        using var db=Database();
        var ids=await Players(db,4);
        var store=new PostgresMatchmakingStore(db,TimeProvider.System);
        foreach(var id in ids)await store.JoinAsync(id,Ct,"manhunt");
        var match=(await store.GetAsync(ids[0],Ct)).MatchId!.Value;
        var slots=new Dictionary<Guid,int>();
        foreach(var id in ids)
        {
            var ticket=Assert.IsType<AdmissionTicket>(await store.IssueAsync(id,Ct));
            var admission=await store.ConsumeAsync(match,ticket.Token,Ct);
            Assert.Equal("manhunt",admission!.Mode);
            slots.Add(id,admission.Slot);
        }
        PracticeScore[] scores=[new(1,200),new(2,-100),new(3,100),new(4,100)];
        Assert.True(await store.ClosePracticeAsync(match,"completed",Ct,scores));
        Assert.True(await store.ClosePracticeAsync(match,"completed",Ct,scores));
        Assert.False(await store.ClosePracticeAsync(match,"completed",Ct,[new(1,300),new(2,-100),new(3,100),new(4,100)]));
        foreach(var id in ids)
        {
            var row=Assert.Single((await new PostgresMatchHistory(db).GetAsync(id,20,Ct)).Items);
            Assert.Equal(slots[id]<=2?"Defeat":"Victory",row.Outcome);
            Assert.Equal(0,row.AwardedXp);
        }
    }

    [Fact]
    public async Task AbortedPracticeHistoryOnlyIncludesActuallyAdmittedPlayers()
    {
        using var db=Database();
        var ids=await Players(db,4);
        var store=new PostgresMatchmakingStore(db,TimeProvider.System);
        foreach(var id in ids)await store.JoinAsync(id,Ct);
        var match=(await store.GetAsync(ids[0],Ct)).MatchId!.Value;
        var ticket=Assert.IsType<AdmissionTicket>(await store.IssueAsync(ids[0],Ct));
        Assert.NotNull(await store.ConsumeAsync(match,ticket.Token,Ct));
        Assert.False(await store.ClosePracticeAsync(match,"aborted",Ct,[new(1,0),new(2,0),new(3,0),new(4,0)]));
        Assert.True(await store.ClosePracticeAsync(match,"aborted",Ct));
        var history=new PostgresMatchHistory(db);
        var entry=Assert.Single((await history.GetAsync(ids[0],1,Ct)).Items);
        Assert.Equal("aborted",entry.State);
        Assert.Null(entry.Score);Assert.Null(entry.Outcome);
        Assert.Empty((await history.GetAsync(ids[1],20,Ct)).Items);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(()=>history.GetAsync(ids[0],51,Ct));
    }

    [Fact]
    public async Task PrivateStatisticsGroupResultsByModeAndExcludeOtherPlayersAndUnknownScores()
    {
        using var db=Database();
        var ids=await Players(db,5);
        var store=new PostgresMatchmakingStore(db,TimeProvider.System);
        var stats=new PostgresMatchHistory(db);
        foreach(var mode in new[]{"wanted","wanted","manhunt","deathmatch"})
        {
            foreach(var id in ids.Take(4))await store.JoinAsync(id,Ct,mode);
            var view=await store.GetAsync(ids[0],Ct);
            var match=view.MatchId!.Value;
            foreach(var id in ids.Take(4))
            {
                var ticket=Assert.IsType<AdmissionTicket>(await store.IssueAsync(id,Ct));
                Assert.NotNull(await store.ConsumeAsync(match,ticket.Token,Ct));
            }
            if(mode=="manhunt")Assert.True(await store.ClosePracticeAsync(match,"aborted",Ct));
            else if(mode=="deathmatch")Assert.True(await store.ClosePracticeAsync(match,"completed",Ct));
            else
            {
                var scores=Enumerable.Range(1,4).Select(slot=>new PracticeScore(slot,slot==view.Slot?100:50)).ToArray();
                Assert.True(await store.ClosePracticeAsync(match,"completed",Ct,scores));
            }
        }
        var result=await stats.GetStatisticsAsync(ids[0],Ct);
        Assert.Equal(3,result.Modes.Count);
        var wanted=Assert.Single(result.Modes,m=>m.Mode=="wanted");
        Assert.Equal("practice",wanted.Kind);Assert.Equal(2L,wanted.Completed);
        Assert.Equal(2L,wanted.Victories);Assert.Equal(2L,wanted.Scored);
        Assert.Equal(200L,wanted.TotalScore);Assert.Equal(100,wanted.BestScore);
        Assert.Equal(0L,wanted.AwardedXp);
        var manhunt=Assert.Single(result.Modes,m=>m.Mode=="manhunt");
        Assert.Equal(1L,manhunt.Aborted);Assert.Null(manhunt.BestScore);
        var legacy=Assert.Single(result.Modes,m=>m.Mode=="deathmatch");
        Assert.Equal(1L,legacy.Completed);Assert.Equal(0L,legacy.Scored);Assert.Null(legacy.BestScore);
        Assert.Empty((await stats.GetStatisticsAsync(ids[4],Ct)).Modes);
    }

    [Fact]
    public async Task PrivateLobbyAllocatesExactlyItsFourMembersAndOnlyOwnerCanStart()
    {
        using var db=Database();
        var ids=await Players(db,5);
        var clock=new ManualClock();
        var queue=new PostgresMatchmakingStore(db,clock);
        var lobby=new PostgresPracticeLobbyStore(db,clock);
        var created=Assert.IsType<CreatedLobby>(await lobby.CreateAsync(ids[0],"manhunt",Ct));
        Assert.Equal(32,created.InviteCode.Length);
        Assert.True(created.Lobby.IsOwner);
        Assert.Equal(1,created.Lobby.MemberCount);
        Assert.Null(await lobby.StartAsync(ids[0],Ct));
        Assert.Equal("lobby",(await queue.JoinAsync(ids[0],Ct)).State);
        Assert.Null(await lobby.GetAsync(ids[4],Ct));
        Assert.Null(await lobby.JoinAsync(ids[4],new string('F',32),Ct));
        var joins=await Task.WhenAll(ids.Skip(1).Select(id=>lobby.JoinAsync(id,created.InviteCode,Ct)));
        Assert.Equal(3,joins.Count(v=>v is not null));
        var members=new List<Guid>{ids[0]};
        for(int i=0;i<joins.Length;i++)if(joins[i]!=null)members.Add(ids[i+1]);
        var rejected=Assert.Single(ids.Except(members));
        Assert.Null(await lobby.StartAsync(members[1],Ct));
        Assert.Equal(4,(await lobby.GetAsync(ids[0],Ct))!.MemberCount);
        var assigned=Assert.IsType<QueueView>(await lobby.StartAsync(ids[0],Ct));
        Assert.Equal("assigned",assigned.State);Assert.Equal("manhunt",assigned.Mode);
        foreach(var id in members)
        {
            Assert.Null(await lobby.GetAsync(id,Ct));
            Assert.Equal(assigned.MatchId,(await queue.GetAsync(id,Ct)).MatchId);
            Assert.NotNull(await queue.IssueAsync(id,Ct));
        }
        Assert.Equal("idle",(await queue.GetAsync(rejected,Ct)).State);
        Assert.Null(await lobby.JoinAsync(rejected,created.InviteCode,Ct));
    }

    [Fact]
    public async Task PrivateLobbyAndPublicQueueAreMutuallyExclusiveAndExpiryReleasesMembership()
    {
        using var db=Database();
        var ids=await Players(db,3);
        var clock=new ManualClock();
        var queue=new PostgresMatchmakingStore(db,clock);
        var lobby=new PostgresPracticeLobbyStore(db,clock);
        await queue.JoinAsync(ids[1],Ct);
        Assert.Null(await lobby.CreateAsync(ids[1],"deathmatch",Ct));
        var created=Assert.IsType<CreatedLobby>(await lobby.CreateAsync(ids[0],"wanted",Ct));
        Assert.Null(await lobby.JoinAsync(ids[1],created.InviteCode,Ct));
        Assert.NotNull(await lobby.JoinAsync(ids[2],created.InviteCode,Ct));
        Assert.True(await lobby.LeaveAsync(ids[2],Ct));
        Assert.NotNull(await lobby.JoinAsync(ids[2],created.InviteCode,Ct));
        Assert.True(await lobby.LeaveAsync(ids[0],Ct));
        Assert.Null(await lobby.GetAsync(ids[2],Ct));
        var next=Assert.IsType<CreatedLobby>(await lobby.CreateAsync(ids[0],"assassinate",Ct));
        clock.Now=clock.Now.AddMinutes(11);
        Assert.Null(await lobby.JoinAsync(ids[2],next.InviteCode,Ct));
        Assert.Equal("queued",(await queue.JoinAsync(ids[0],Ct)).State);
    }

    [Fact]
    public async Task ResumeTicketsRequireFullyAdmittedExactMatchAndRotateIndependently()
    {
        using var db=Database();
        var ids=await Players(db,5);
        var clock=new ManualClock();
        var store=new PostgresMatchmakingStore(db,clock);
        foreach(var id in ids.Take(4))await store.JoinAsync(id,Ct);
        var match=(await store.GetAsync(ids[0],Ct)).MatchId!.Value;
        Assert.Null(await store.IssueResumeAsync(ids[0],match,Ct));
        var first=Assert.IsType<AdmissionTicket>(await store.IssueAsync(ids[0],Ct));
        Assert.False((await store.ConsumeAsync(match,first.Token,Ct))!.Resumed);
        Assert.Null(await store.IssueResumeAsync(ids[0],match,Ct));
        foreach(var id in ids.Skip(1).Take(3))
        {
            var ticket=Assert.IsType<AdmissionTicket>(await store.IssueAsync(id,Ct));
            Assert.NotNull(await store.ConsumeAsync(match,ticket.Token,Ct));
        }
        Assert.True((await store.GetAsync(ids[0],Ct)).Admitted);
        Assert.Null(await store.IssueResumeAsync(ids[4],match,Ct));
        Assert.Null(await store.IssueResumeAsync(ids[0],Guid.NewGuid(),Ct));
        Assert.Null(await store.IssueAsync(ids[0],Ct));
        var old=Assert.IsType<AdmissionTicket>(await store.IssueResumeAsync(ids[0],match,Ct));
        var fresh=Assert.IsType<AdmissionTicket>(await store.IssueResumeAsync(ids[0],match,Ct));
        Assert.Null(await store.ConsumeAsync(match,old.Token,Ct));
        var attempts=await Task.WhenAll(Enumerable.Range(0,6).Select(_=>store.ConsumeAsync(match,fresh.Token,Ct)));
        var admission=Assert.Single(attempts,a=>a!=null)!;
        Assert.True(admission.Resumed);Assert.Equal(ids[0],admission.PlayerId);
        Assert.Equal((await store.GetAsync(ids[0],Ct)).Slot,admission.Slot);
        var pending=Assert.IsType<AdmissionTicket>(await store.IssueResumeAsync(ids[0],match,Ct));
        clock.Now=clock.Now.AddSeconds(16);
        Assert.Null(await store.ConsumeAsync(match,pending.Token,Ct));
        Assert.True(await store.ClosePracticeAsync(match,"aborted",Ct));
        Assert.Null(await store.IssueResumeAsync(ids[0],match,Ct));
    }

    private sealed class ManualClock : TimeProvider
    {
        public DateTimeOffset Now {get;set;}=DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow()=>Now;
    }
}

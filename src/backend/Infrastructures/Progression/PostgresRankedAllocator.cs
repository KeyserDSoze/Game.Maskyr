using System.Security.Cryptography;
using Game.Maskyr.Business.Progression;
using Game.Maskyr.Domains.Matchmaking;
using Game.Maskyr.Domains.Progression;
using Game.Maskyr.Infrastructures.Persistence;
using Npgsql;
using static Game.Maskyr.Infrastructures.Matchmaking.PostgresMatchmakingStore;

namespace Game.Maskyr.Infrastructures.Progression;

public sealed class PostgresRankedAllocator(PostgresConnection db,ProgressionPolicy policy,TimeProvider clock):IRankedAllocator,IRankedCandidateAllocator,IRankedInvitationCheck
{
    private async Task<T> Transaction<T>(Func<NpgsqlConnection,NpgsqlTransaction,DateTimeOffset,Task<T>> action,CancellationToken ct)
    {
        await using var c=await db.OpenAsync(ct);
        await using var tx=await c.BeginTransactionAsync(ct);
        await using(var gate=Cmd(c,tx,"SELECT pg_advisory_xact_lock(128019,3)"))
            await gate.ExecuteNonQueryAsync(ct);
        var result=await action(c,tx,clock.GetUtcNow());
        await tx.CommitAsync(ct);
        return result;
    }

    public Task<RankedAllocation?> AllocateAsync(IReadOnlyList<Guid> players,CancellationToken ct)=>
        AllocatePoolAsync(players,true,ct);

    public Task<RankedAllocation?> AllocateNextAsync(IReadOnlyList<Guid> candidates,CancellationToken ct)=>
        AllocatePoolAsync(candidates,false,ct);

    public Task<RankedAllocation?> AllocateQueuedAsync(CancellationToken ct)=>
        Transaction<RankedAllocation?>(async(c,tx,now)=>
        {
            await PostgresRankedIntentQueue.PruneAsync(c,tx,now,ct);
            var pool=new List<Guid>(RankedRosterRules.PoolLimit);
            await using(var query=Cmd(c,tx,"""
                SELECT player_id FROM maskyr_ranked_queue WHERE expires_at>@now AND joined_at<=@now
                ORDER BY joined_at,player_id LIMIT @limit
                """,("now",now),("limit",RankedRosterRules.PoolLimit)))
            await using(var reader=await query.ExecuteReaderAsync(ct))
                while(await reader.ReadAsync(ct))pool.Add(reader.GetGuid(0));
            return await AllocateWithinAsync(c,tx,now,pool,ct);
        },ct);

    private Task<RankedAllocation?> AllocatePoolAsync(IReadOnlyList<Guid> candidates,bool exact,CancellationToken ct)
    {
        if(!RankedRosterRules.ValidPool(candidates)||(exact&&candidates.Count!=4))
            return Task.FromResult<RankedAllocation?>(null);
        var pool=candidates.ToArray();
        // Copy caller-owned collection before asynchronous work; preserve supplied priority.
        if(!RankedRosterRules.ValidPool(pool)||(exact&&pool.Length!=4))
            return Task.FromResult<RankedAllocation?>(null);
        return Transaction((c,tx,now)=>AllocateWithinAsync(c,tx,now,pool,ct),ct);
    }

    private async Task<RankedAllocation?> AllocateWithinAsync(NpgsqlConnection c,NpgsqlTransaction tx,
        DateTimeOffset now,IReadOnlyList<Guid> pool,CancellationToken ct)
    {
            if(!RankedRosterRules.ValidPool(pool))return null;
            var idle=new List<Guid>(pool.Count);
            foreach(var player in pool)
                if(await PostgresRankedIntentQueue.IsIdleAsync(c,tx,player,now,ct))idle.Add(player);
            if(idle.Count<4)return null;
            var exposure=await PostgresRankedExposure.ReadAsync(c,tx,idle.ToArray(),now,ct);
            var roster=RankedRosterRules.Select(idle,exposure);
            if(roster is null)return null;
            var match=Guid.NewGuid();
            await using(var create=Cmd(c,tx,"""
                INSERT INTO maskyr_matches(id,mode,kind,policy_version,created_at,admission_until,expires_at)
                VALUES(@match,'deathmatch','ranked',@version,@now,@admit,@expiry)
                """,("match",match),("version",policy.Version),("now",now),("admit",now.AddMinutes(2)),("expiry",now.AddMinutes(15))))
                await create.ExecuteNonQueryAsync(ct);
            for(int i=0;i<roster.Length;i++)
            {
                await using var member=Cmd(c,tx,"INSERT INTO maskyr_match_members(match_id,player_id,slot) VALUES(@match,@player,@slot)",
                    ("match",match),("player",roster[i]),("slot",i+1));
                await member.ExecuteNonQueryAsync(ct);
            }
            var pins=await PostgresRankedLoadoutPinning.PinWithinAsync(c,tx,policy,match,now,ct);
            var grant=await PostgresRankedRunStore.IssueWithinAsync(c,tx,now,match,ct)
                ??throw new InvalidOperationException("Ranked grant could not be issued.");
            // Manual and queued allocation both consume only selected intents atomically.
            await using(var dequeue=Cmd(c,tx,"DELETE FROM maskyr_ranked_queue WHERE player_id=ANY(@players)",("players",roster)))
                await dequeue.ExecuteNonQueryAsync(ct);
            return new RankedAllocation(grant,pins);
    }

    public Task<AdmissionTicket?> IssueTicketAsync(Guid matchId,Guid playerId,string runToken,CancellationToken ct)
    {
        var hash=PostgresRankedRunStore.TokenHash(runToken);
        if(hash is null||matchId==Guid.Empty||playerId==Guid.Empty)return Task.FromResult<AdmissionTicket?>(null);
        return Transaction<AdmissionTicket?>(async(c,tx,now)=>
        {
            var token=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            await using var update=Cmd(c,tx,"""
                UPDATE maskyr_match_members p SET ticket_hash=@ticket,ticket_until=LEAST(@until,m.admission_until)
                FROM maskyr_matches m,maskyr_ranked_runs run,maskyr_ranked_loadouts pin
                WHERE m.id=@match AND p.match_id=m.id AND p.player_id=@player
                AND run.match_id=m.id AND run.token_hash=@run AND run.revoked_at IS NULL AND run.started_at IS NULL AND run.expires_at>@now
                AND pin.match_id=p.match_id AND pin.player_id=p.player_id AND pin.slot=p.slot AND pin.policy_version=m.policy_version
                AND p.admitted_at IS NULL AND m.state='allocated' AND m.kind='ranked' AND m.admission_until>@now
                RETURNING p.ticket_until
                """,("ticket",PostgresRankedRunStore.TokenHash(token)!),("until",now.AddSeconds(45)),("match",matchId),
                ("player",playerId),("run",hash),("now",now));
            await using var reader=await update.ExecuteReaderAsync(ct);
            return await reader.ReadAsync(ct)?new AdmissionTicket(matchId,token,reader.GetFieldValue<DateTimeOffset>(0)):null;
        },ct);
    }

    public Task<bool> CheckInvitationAsync(Guid matchId,Guid playerId,string ticket,CancellationToken ct)
    {
        var hash=PostgresRankedRunStore.TokenHash(ticket);
        if(hash is null||matchId==Guid.Empty||playerId==Guid.Empty)return Task.FromResult(false);
        return Transaction(async(c,tx,now)=>
        {
            await using var check=Cmd(c,tx,"""
                SELECT EXISTS(
                    SELECT 1 FROM maskyr_match_members p
                    JOIN maskyr_matches m ON m.id=p.match_id
                    JOIN maskyr_ranked_runs run ON run.match_id=m.id
                    JOIN maskyr_ranked_loadouts pin ON pin.match_id=p.match_id AND pin.player_id=p.player_id
                        AND pin.slot=p.slot AND pin.policy_version=m.policy_version
                    WHERE p.match_id=@match AND p.player_id=@player AND p.ticket_hash=@ticket AND p.ticket_until>@now
                      AND p.admitted_at IS NULL AND m.kind='ranked' AND m.state='allocated'
                      AND m.admission_until>@now AND m.expires_at>@now
                      AND run.revoked_at IS NULL AND run.started_at IS NULL AND run.expires_at>@now)
                """,("match",matchId),("player",playerId),("ticket",hash),("now",now));
            return await check.ExecuteScalarAsync(ct) is true;
        },ct);
    }

    public Task<RankedLoadout?> AdmitAsync(Guid matchId,string ticket,string runToken,CancellationToken ct)
    {
        var hash=PostgresRankedRunStore.TokenHash(runToken);
        var ticketHash=PostgresRankedRunStore.TokenHash(ticket);
        if(hash is null||ticketHash is null||matchId==Guid.Empty)return Task.FromResult<RankedLoadout?>(null);
        return Transaction<RankedLoadout?>(async(c,tx,now)=>
        {
            await using var update=Cmd(c,tx,"""
                UPDATE maskyr_match_members p SET admitted_at=@now,ticket_hash=NULL,ticket_until=NULL
                FROM maskyr_matches m,maskyr_ranked_runs run,maskyr_ranked_loadouts pin
                WHERE m.id=@match AND p.match_id=m.id AND p.ticket_hash=@ticket AND p.ticket_until>@now
                AND run.match_id=m.id AND run.token_hash=@run AND run.revoked_at IS NULL AND run.started_at IS NULL AND run.expires_at>@now
                AND pin.match_id=p.match_id AND pin.player_id=p.player_id AND pin.slot=p.slot AND pin.policy_version=m.policy_version
                AND p.admitted_at IS NULL AND m.state='allocated' AND m.kind='ranked' AND m.admission_until>@now
                RETURNING pin.slot,pin.player_id,pin.policy_version,pin.character_id,pin.skill_ids
                """,("match",matchId),("ticket",ticketHash),("run",hash),("now",now));
            await using var reader=await update.ExecuteReaderAsync(ct);
            return await reader.ReadAsync(ct)?new RankedLoadout(reader.GetInt32(0),reader.GetGuid(1),reader.GetString(2),
                reader.GetString(3),Array.AsReadOnly(reader.GetFieldValue<string[]>(4))):null;
        },ct);
    }
}

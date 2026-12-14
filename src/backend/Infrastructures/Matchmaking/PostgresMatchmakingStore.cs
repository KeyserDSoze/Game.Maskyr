using System.Security.Cryptography;
using Game.Maskyr.Business.Matchmaking;
using Game.Maskyr.Domains.Matchmaking;
using Game.Maskyr.Infrastructures.Persistence;
using Npgsql;

namespace Game.Maskyr.Infrastructures.Matchmaking;

// Mode-isolated practice queues and a single configured game-server trust domain.
// Serialize control-plane changes only; never use this store on a simulation tick.
public sealed class PostgresMatchmakingStore(PostgresConnection db,TimeProvider clock) : IMatchmakingStore
{
    private const int Size=4;

    private async Task<T> Transaction<T>(Func<NpgsqlConnection,NpgsqlTransaction,DateTimeOffset,Task<T>> action,CancellationToken ct)
    {
        await using var connection=await db.OpenAsync(ct);
        await using var tx=await connection.BeginTransactionAsync(ct);
        await using(var gate=new NpgsqlCommand("SELECT pg_advisory_xact_lock(128019, 3)",connection,tx))
            await gate.ExecuteNonQueryAsync(ct);
        var result=await action(connection,tx,clock.GetUtcNow());
        await tx.CommitAsync(ct);
        return result;
    }

    internal static NpgsqlCommand Cmd(NpgsqlConnection c,NpgsqlTransaction tx,string sql,params (string Name,object Value)[] values)
    {
        var cmd=new NpgsqlCommand(sql,c,tx);
        foreach(var (name,value) in values) cmd.Parameters.AddWithValue(name,value);
        return cmd;
    }

    internal static async Task<QueueView> View(NpgsqlConnection c,NpgsqlTransaction tx,Guid player,DateTimeOffset now,CancellationToken ct,bool ignoreRankedIntent=false)
    {
        await using(var cmd=Cmd(c,tx,"""
            SELECT m.id, p.slot, m.expires_at, m.mode,p.admitted_at IS NOT NULL,m.kind
            FROM maskyr_match_members p JOIN maskyr_matches m ON m.id=p.match_id
            LEFT JOIN maskyr_ranked_runs run ON run.match_id=m.id
            WHERE p.player_id=@player AND m.state='allocated' AND m.expires_at>@now
            AND (CASE WHEN run.match_id IS NOT NULL THEN
                run.revoked_at IS NULL AND run.expires_at>@now AND (run.started_at IS NOT NULL OR m.admission_until>@now)
                ELSE (m.admission_until>@now OR
                    (SELECT count(*) FROM maskyr_match_members a WHERE a.match_id=m.id AND a.admitted_at IS NOT NULL)=4)
                END)
            ORDER BY m.created_at DESC LIMIT 1
            """,("player",player),("now",now)))
        await using(var reader=await cmd.ExecuteReaderAsync(ct))
            if(await reader.ReadAsync(ct))
                return reader.GetString(5)=="ranked"?new QueueView("busy"):
                    new QueueView("assigned",reader.GetGuid(0),reader.GetInt32(1),
                        reader.GetFieldValue<DateTimeOffset>(2),reader.GetString(3),reader.GetBoolean(4));
        await using(var cmd=Cmd(c,tx,"SELECT expires_at,mode FROM maskyr_match_queue WHERE player_id=@player AND expires_at>@now",
            ("player",player),("now",now)))
        await using(var reader=await cmd.ExecuteReaderAsync(ct))
            if(await reader.ReadAsync(ct))
                return new QueueView("queued",ExpiresAt:reader.GetFieldValue<DateTimeOffset>(0),Mode:reader.GetString(1));
        if(!ignoreRankedIntent)
        {
            await using var ranked=Cmd(c,tx,"SELECT EXISTS(SELECT 1 FROM maskyr_ranked_queue WHERE player_id=@player AND expires_at>@now)",
                ("player",player),("now",now));
            if(await ranked.ExecuteScalarAsync(ct) is true)return new QueueView("busy");
        }
        return new QueueView("idle");
    }

    public Task<QueueView> GetAsync(Guid playerId,CancellationToken ct) =>
        Transaction((c,tx,now)=>View(c,tx,playerId,now,ct),ct);

    public Task<QueueView> JoinAsync(Guid playerId,CancellationToken ct,string mode=PracticeModes.Default)
    {
        if(!PracticeModes.Supports(mode))return Task.FromException<QueueView>(new ArgumentException("Unsupported practice mode.",nameof(mode)));
        return Transaction(async(c,tx,now)=>
        {
            var current=await View(c,tx,playerId,now,ct);
            if(current.State is "assigned" or "busy") return current;
            await using(var activeLobby=Cmd(c,tx,"SELECT EXISTS(SELECT 1 FROM maskyr_practice_lobby_members m JOIN maskyr_practice_lobbies l ON l.id=m.lobby_id WHERE m.player_id=@player AND l.expires_at>@now)",("player",playerId),("now",now)))
                if(await activeLobby.ExecuteScalarAsync(ct) is true)return new QueueView("lobby");
            await using(var prune=Cmd(c,tx,"DELETE FROM maskyr_match_queue WHERE expires_at<=@now",("now",now)))
                await prune.ExecuteNonQueryAsync(ct);
            await using(var join=Cmd(c,tx,"""
                INSERT INTO maskyr_match_queue(player_id,joined_at,expires_at,mode) VALUES(@player,@now,@expiry,@mode)
                ON CONFLICT(player_id) DO UPDATE SET expires_at=EXCLUDED.expires_at,mode=EXCLUDED.mode,
                    joined_at=CASE WHEN maskyr_match_queue.mode=EXCLUDED.mode THEN maskyr_match_queue.joined_at ELSE EXCLUDED.joined_at END
                """,("player",playerId),("now",now),("expiry",now.AddSeconds(90)),("mode",mode)))
                await join.ExecuteNonQueryAsync(ct);

            var roster=new List<Guid>();
            await using(var candidates=Cmd(c,tx,"""
                SELECT player_id FROM maskyr_match_queue WHERE mode=@mode ORDER BY joined_at,player_id LIMIT 4
                """,("mode",mode)))
            await using(var reader=await candidates.ExecuteReaderAsync(ct))
                while(await reader.ReadAsync(ct)) roster.Add(reader.GetGuid(0));

            if(roster.Count==Size)
            {
                await AllocateAsync(c,tx,roster,mode,now,ct);
                await using var dequeue=Cmd(c,tx,"DELETE FROM maskyr_match_queue WHERE player_id=ANY(@roster)",("roster",roster.ToArray()));
                await dequeue.ExecuteNonQueryAsync(ct);
            }
            return await View(c,tx,playerId,now,ct);
        },ct);
    }

    internal static async Task AllocateAsync(NpgsqlConnection c,NpgsqlTransaction tx,IReadOnlyList<Guid> roster,string mode,
        DateTimeOffset now,CancellationToken ct)
    {
        if(roster.Count!=Size||roster.Distinct().Count()!=Size||!PracticeModes.Supports(mode))
            throw new ArgumentException("Expected a complete practice roster.");
        var match=Guid.NewGuid();
        await using(var create=Cmd(c,tx,"""
            INSERT INTO maskyr_matches(id,mode,policy_version,created_at,admission_until,expires_at)
            VALUES(@match,@mode,'alpha-v1',@now,@admit,@expiry)
            """,("match",match),("mode",mode),("now",now),("admit",now.AddMinutes(2)),("expiry",now.AddMinutes(15))))
            await create.ExecuteNonQueryAsync(ct);
        for(int i=0;i<roster.Count;i++)
        {
            await using var member=Cmd(c,tx,"INSERT INTO maskyr_match_members(match_id,player_id,slot) VALUES(@match,@player,@slot)",
                ("match",match),("player",roster[i]),("slot",i+1));
            await member.ExecuteNonQueryAsync(ct);
        }
    }

    public Task<bool> LeaveAsync(Guid playerId,CancellationToken ct) =>
        Transaction(async(c,tx,now)=>
        {
            await using var cmd=Cmd(c,tx,"DELETE FROM maskyr_match_queue WHERE player_id=@player AND expires_at>@now",
                ("player",playerId),("now",now));
            return await cmd.ExecuteNonQueryAsync(ct)>0;
        },ct);

    public Task<AdmissionTicket?> IssueAsync(Guid playerId,CancellationToken ct) =>
        Transaction<AdmissionTicket?>(async(c,tx,now)=>
        {
            var view=await View(c,tx,playerId,now,ct);
            if(view.MatchId is not Guid match) return null;
            var token=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            var hash=SHA256.HashData(Convert.FromHexString(token));
            var expires=now.AddSeconds(45);
            await using var cmd=Cmd(c,tx,"""
                UPDATE maskyr_match_members p SET ticket_hash=@hash,ticket_until=LEAST(@expiry,m.admission_until)
                FROM maskyr_matches m
                WHERE p.match_id=m.id AND p.match_id=@match AND p.player_id=@player
                AND p.admitted_at IS NULL AND m.state='allocated' AND m.kind='practice' AND m.admission_until>@now
                RETURNING p.ticket_until
                """,("hash",hash),("expiry",expires),("match",match),("player",playerId),("now",now));
            await using var reader=await cmd.ExecuteReaderAsync(ct);
            return await reader.ReadAsync(ct) ? new AdmissionTicket(match,token,reader.GetFieldValue<DateTimeOffset>(0)) : null;
        },ct);

    public Task<AdmissionTicket?> IssueResumeAsync(Guid playerId,Guid matchId,CancellationToken ct)
    {
        if(playerId==Guid.Empty||matchId==Guid.Empty)return Task.FromResult<AdmissionTicket?>(null);
        return Transaction<AdmissionTicket?>(async(c,tx,now)=>
        {
            var token=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            var hash=SHA256.HashData(Convert.FromHexString(token));
            await using var cmd=Cmd(c,tx,"""
                UPDATE maskyr_match_members p SET ticket_hash=@hash,ticket_until=LEAST(@expiry,m.expires_at)
                FROM maskyr_matches m WHERE p.match_id=m.id AND p.match_id=@match AND p.player_id=@player
                AND p.admitted_at IS NOT NULL AND m.state='allocated' AND m.kind='practice' AND m.expires_at>@now
                AND (SELECT count(*) FROM maskyr_match_members a WHERE a.match_id=m.id AND a.admitted_at IS NOT NULL)=4
                RETURNING p.ticket_until
                """,("hash",hash),("expiry",now.AddSeconds(15)),("match",matchId),("player",playerId),("now",now));
            await using var reader=await cmd.ExecuteReaderAsync(ct);
            return await reader.ReadAsync(ct)?new AdmissionTicket(matchId,token,reader.GetFieldValue<DateTimeOffset>(0)):null;
        },ct);
    }

    public Task<bool> ClosePracticeAsync(Guid matchId,string state,CancellationToken ct,IReadOnlyList<PracticeScore>? scores=null)
    {
        if(matchId==Guid.Empty||(state!="completed"&&state!="aborted")||(state=="aborted"&&scores is not null))
            return Task.FromResult(false);
        return Transaction(async(c,tx,now)=>
        {
            PracticeResult[]? results=null;
            if(scores is not null)
            {
                await using var modeQuery=Cmd(c,tx,"SELECT mode FROM maskyr_matches WHERE id=@match AND kind='practice' FOR UPDATE",("match",matchId));
                if(await modeQuery.ExecuteScalarAsync(ct) is not string mode)return false;
                try{results=PracticeResultRules.Resolve(scores,mode);}
                catch(ArgumentException){return false;}
            }
            await using(var update=Cmd(c,tx,"""
                UPDATE maskyr_matches m SET state=@state,closed_at=@now
                WHERE m.id=@match AND m.kind='practice' AND m.state='allocated'
                AND (SELECT count(*) FROM maskyr_match_members p WHERE p.match_id=m.id AND p.admitted_at IS NOT NULL)>=@minimum
                """,("state",state),("now",now),("match",matchId),("minimum",state=="completed"?4:1)))
            {
                if(await update.ExecuteNonQueryAsync(ct)==0)
                {
                    await using(var replay=Cmd(c,tx,"SELECT EXISTS(SELECT 1 FROM maskyr_matches WHERE id=@match AND kind='practice' AND state=@state)",
                        ("match",matchId),("state",state)))
                        if(await replay.ExecuteScalarAsync(ct) is not true)return false;
                    await using var existing=Cmd(c,tx,"SELECT slot,score,outcome FROM maskyr_practice_results WHERE match_id=@match ORDER BY slot",
                        ("match",matchId));
                    await using var reader=await existing.ExecuteReaderAsync(ct);
                    var historical=new List<PracticeResult>();
                    while(await reader.ReadAsync(ct))historical.Add(new PracticeResult(reader.GetInt32(0),reader.GetInt32(1),reader.GetString(2)));
                    return results is null?historical.Count==0:historical.SequenceEqual(results);
                }
            }
            if(results is not null)
                foreach(var result in results)
                {
                    await using var insert=Cmd(c,tx,"""
                        INSERT INTO maskyr_practice_results(match_id,player_id,slot,score,outcome)
                        SELECT match_id,player_id,slot,@score,@outcome FROM maskyr_match_members
                        WHERE match_id=@match AND slot=@slot AND admitted_at IS NOT NULL
                        """,("match",matchId),("slot",result.Slot),("score",result.Score),("outcome",result.Outcome));
                    if(await insert.ExecuteNonQueryAsync(ct)!=1)
                        throw new InvalidOperationException("Practice result roster mismatch.");
                }
            await using var revoke=Cmd(c,tx,"UPDATE maskyr_match_members SET ticket_hash=NULL,ticket_until=NULL WHERE match_id=@match",
                ("match",matchId));
            await revoke.ExecuteNonQueryAsync(ct);
            return true;
        },ct);
    }

    public Task<MatchAdmission?> ConsumeAsync(Guid matchId,string token,CancellationToken ct)
    {
        if(matchId==Guid.Empty || token is null || token.Length!=64 || !token.All(Uri.IsHexDigit))
            return Task.FromResult<MatchAdmission?>(null);
        var hash=SHA256.HashData(Convert.FromHexString(token));
        return Transaction<MatchAdmission?>(async(c,tx,now)=>
        {
            await using var cmd=Cmd(c,tx,"""
                WITH candidate AS (
                    SELECT p.player_id,p.match_id,p.admitted_at IS NOT NULL AS resumed
                    FROM maskyr_match_members p JOIN maskyr_matches m ON m.id=p.match_id
                    WHERE p.match_id=@match AND p.ticket_hash=@hash AND p.ticket_until>@now
                      AND m.state='allocated' AND m.kind='practice' AND m.expires_at>@now
                      AND ((p.admitted_at IS NULL AND m.admission_until>@now) OR
                          (p.admitted_at IS NOT NULL AND
                            (SELECT count(*) FROM maskyr_match_members a WHERE a.match_id=m.id AND a.admitted_at IS NOT NULL)=4))
                )
                UPDATE maskyr_match_members p SET admitted_at=COALESCE(p.admitted_at,@now),ticket_hash=NULL,ticket_until=NULL
                FROM maskyr_matches m,candidate q
                WHERE m.id=p.match_id AND q.match_id=p.match_id AND q.player_id=p.player_id
                RETURNING p.player_id,p.slot,m.mode,m.policy_version,m.expires_at,m.kind,q.resumed
                """,("match",matchId),("hash",hash),("now",now));
            await using var reader=await cmd.ExecuteReaderAsync(ct);
            return await reader.ReadAsync(ct) ? new MatchAdmission(matchId,reader.GetGuid(0),reader.GetInt32(1),
                Size,reader.GetString(2),reader.GetString(3),reader.GetFieldValue<DateTimeOffset>(4),reader.GetString(5),reader.GetBoolean(6)) : null;
        },ct);
    }
}

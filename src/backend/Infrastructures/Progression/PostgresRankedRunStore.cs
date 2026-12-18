using System.Security.Cryptography;
using Game.Maskyr.Business.Progression;
using Game.Maskyr.Domains.Progression;
using Game.Maskyr.Infrastructures.Persistence;
using Npgsql;
using static Game.Maskyr.Infrastructures.Matchmaking.PostgresMatchmakingStore;

namespace Game.Maskyr.Infrastructures.Progression;

public sealed class PostgresRankedRunStore(PostgresConnection db,TimeProvider clock):IRankedRunStore
{
    internal static byte[]? TokenHash(string? token)=>token is {Length:64}&&token.All(Uri.IsHexDigit)?
        SHA256.HashData(Convert.FromHexString(token)):null;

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

    public Task<RankedRunGrant?> IssueAsync(Guid matchId,CancellationToken ct)
    {
        if(matchId==Guid.Empty)return Task.FromResult<RankedRunGrant?>(null);
        return Transaction((c,tx,now)=>IssueWithinAsync(c,tx,now,matchId,ct),ct);
    }

    internal static async Task<RankedRunGrant?> IssueWithinAsync(NpgsqlConnection c,NpgsqlTransaction tx,
        DateTimeOffset now,Guid matchId,CancellationToken ct)
    {
            // Enforce exposure at the grant boundary as well as candidate selection.
            // Callers hold the same matchmaking advisory lock.
            var roster=new List<Guid>(4);
            await using(var members=Cmd(c,tx,"SELECT player_id FROM maskyr_match_members WHERE match_id=@match ORDER BY slot",("match",matchId)))
            await using(var rows=await members.ExecuteReaderAsync(ct))
                while(await rows.ReadAsync(ct))roster.Add(rows.GetGuid(0));
            if(roster.Count!=4)return null;
            var exposure=await PostgresRankedExposure.ReadAsync(c,tx,roster.ToArray(),now,ct);
            if(RankedRosterRules.Select(roster,exposure) is null)return null;
            string token=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            await using var insert=Cmd(c,tx,"""
                INSERT INTO maskyr_ranked_runs(match_id,token_hash,issued_at,expires_at,season_key,rating_version)
                SELECT m.id,@hash,@now,m.expires_at,(SELECT season_key FROM maskyr_ranked_seasons WHERE starts_at<=@now AND ends_at>@now),@rating
                FROM maskyr_matches m
                WHERE m.id=@match AND m.kind='ranked' AND m.mode='deathmatch' AND m.state='allocated'
                  AND m.admission_until>@now AND m.expires_at>@finish
                  AND (SELECT count(*) FROM maskyr_match_members p WHERE p.match_id=m.id AND p.admitted_at IS NULL)=4
                  AND (SELECT count(*) FROM maskyr_ranked_loadouts p WHERE p.match_id=m.id AND p.policy_version=m.policy_version)=4
                  AND NOT EXISTS(SELECT 1 FROM maskyr_xp_ledger l WHERE l.match_id=m.id)
                  AND NOT EXISTS(SELECT 1 FROM maskyr_ranked_results r WHERE r.match_id=m.id)
                ON CONFLICT(match_id) DO NOTHING RETURNING expires_at
                """,("hash",TokenHash(token)!),("now",now),("match",matchId),("finish",now.AddSeconds(RankedRunRules.DurationSeconds)),("rating",RankedRatingRules.Version));
            await using var reader=await insert.ExecuteReaderAsync(ct);
            return await reader.ReadAsync(ct)?new RankedRunGrant(matchId,token,reader.GetFieldValue<DateTimeOffset>(0)):null;
    }

    public Task<bool> StartAsync(Guid matchId,string token,CancellationToken ct)
    {
        var hash=TokenHash(token);
        if(matchId==Guid.Empty||hash is null)return Task.FromResult(false);
        return Transaction(async(c,tx,now)=>
        {
            await using var update=Cmd(c,tx,"""
                UPDATE maskyr_ranked_runs run SET started_at=COALESCE(run.started_at,@now)
                FROM maskyr_matches m WHERE run.match_id=m.id AND m.id=@match AND run.token_hash=@hash
                  AND m.kind='ranked' AND m.state='allocated' AND run.revoked_at IS NULL AND run.expires_at>@now
                  AND NOT EXISTS(SELECT 1 FROM maskyr_xp_ledger l WHERE l.match_id=m.id)
                  AND NOT EXISTS(SELECT 1 FROM maskyr_ranked_results r WHERE r.match_id=m.id)
                  AND (run.started_at IS NOT NULL OR (m.admission_until>@now AND run.expires_at>@finish
                    AND (SELECT count(*) FROM maskyr_match_members p WHERE p.match_id=m.id AND p.admitted_at IS NOT NULL)=4))
                """,("match",matchId),("hash",hash),("now",now),("finish",now.AddSeconds(RankedRunRules.DurationSeconds)));
            return await update.ExecuteNonQueryAsync(ct)==1;
        },ct);
    }

    public Task<int> ReconcileExpiredAsync(int limit,CancellationToken ct)
    {
        if(limit<1||limit>RankedRunRules.ReconciliationLimit)throw new ArgumentOutOfRangeException(nameof(limit));
        return Transaction(async(c,tx,now)=>
        {
            var closed=new List<Guid>();
            // Same control-plane lock as allocation, admission, start and settlement.
            // Never mutate an ambiguous partial result: leave it for explicit investigation.
            await using(var reconcile=Cmd(c,tx,"""
                WITH candidates AS (
                    SELECT m.id FROM maskyr_matches m JOIN maskyr_ranked_runs run ON run.match_id=m.id
                    WHERE m.kind='ranked' AND m.state='allocated'
                      AND (m.expires_at<=@now OR run.expires_at<=@now OR
                           (run.started_at IS NULL AND m.admission_until<=@now))
                      AND NOT EXISTS(SELECT 1 FROM maskyr_xp_ledger l WHERE l.match_id=m.id)
                      AND NOT EXISTS(SELECT 1 FROM maskyr_ranked_results r WHERE r.match_id=m.id)
                    ORDER BY CASE WHEN run.started_at IS NULL THEN LEAST(m.admission_until,run.expires_at,m.expires_at)
                        ELSE LEAST(run.expires_at,m.expires_at) END,m.id
                    LIMIT @limit
                ), revoked AS (
                    UPDATE maskyr_ranked_runs run SET revoked_at=COALESCE(run.revoked_at,@now)
                    FROM candidates q WHERE run.match_id=q.id RETURNING run.match_id
                )
                UPDATE maskyr_matches m SET state='aborted',closed_at=@now
                FROM revoked r WHERE m.id=r.match_id RETURNING m.id
                """,("now",now),("limit",limit)))
            await using(var reader=await reconcile.ExecuteReaderAsync(ct))
                while(await reader.ReadAsync(ct))closed.Add(reader.GetGuid(0));
            if(closed.Count>0)
            {
                await using var clear=Cmd(c,tx,"UPDATE maskyr_match_members SET ticket_hash=NULL,ticket_until=NULL,ranked_resume_until=NULL,ranked_resume_hash=NULL,ranked_resume_ticket_until=NULL WHERE match_id=ANY(@matches)",
                    ("matches",closed.ToArray()));
                await clear.ExecuteNonQueryAsync(ct);
            }
            return closed.Count;
        },ct);
    }

    public Task<bool> AbortAsync(Guid matchId,string token,CancellationToken ct)
    {
        var hash=TokenHash(token);
        if(matchId==Guid.Empty||hash is null)return Task.FromResult(false);
        return Transaction(async(c,tx,now)=>
        {
            await using(var revoke=Cmd(c,tx,"""
                UPDATE maskyr_ranked_runs run SET revoked_at=COALESCE(run.revoked_at,@now)
                FROM maskyr_matches m WHERE run.match_id=m.id AND m.id=@match AND run.token_hash=@hash
                  AND m.kind='ranked' AND m.state IN ('allocated','aborted')
                  AND NOT EXISTS(SELECT 1 FROM maskyr_xp_ledger l WHERE l.match_id=m.id)
                  AND NOT EXISTS(SELECT 1 FROM maskyr_ranked_results r WHERE r.match_id=m.id)
                """,("match",matchId),("hash",hash),("now",now)))
                if(await revoke.ExecuteNonQueryAsync(ct)!=1)return false;
            await using(var close=Cmd(c,tx,"UPDATE maskyr_matches SET state='aborted',closed_at=@now WHERE id=@match AND state='allocated'",
                ("match",matchId),("now",now)))await close.ExecuteNonQueryAsync(ct);
            await using(var tickets=Cmd(c,tx,"UPDATE maskyr_match_members SET ticket_hash=NULL,ticket_until=NULL,ranked_resume_until=NULL,ranked_resume_hash=NULL,ranked_resume_ticket_until=NULL WHERE match_id=@match",
                ("match",matchId)))await tickets.ExecuteNonQueryAsync(ct);
            return true;
        },ct);
    }
}

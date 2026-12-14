using System.Security.Cryptography;
using Game.Maskyr.Business.Progression;
using Game.Maskyr.Domains.Matchmaking;
using Game.Maskyr.Domains.Progression;
using Game.Maskyr.Infrastructures.Persistence;
using Npgsql;
using static Game.Maskyr.Infrastructures.Matchmaking.PostgresMatchmakingStore;

namespace Game.Maskyr.Infrastructures.Progression;

// Only a retained worker may open a grace period. A player can claim its own
// one-use ticket but cannot open, extend or consume that grace.
public sealed class PostgresRankedResumeStore(PostgresConnection db,TimeProvider clock):IRankedResumeStore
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

    private const string LiveMember="""
        FROM maskyr_matches m,maskyr_ranked_runs run,maskyr_ranked_loadouts pin
        WHERE m.id=@match AND p.match_id=m.id AND run.match_id=m.id
        AND m.kind='ranked' AND m.state='allocated' AND m.expires_at>@now
        AND run.started_at IS NOT NULL AND run.started_at<=@now
        AND run.revoked_at IS NULL AND run.expires_at>@now
        AND p.admitted_at IS NOT NULL AND NOT p.ranked_resume_used
        AND pin.match_id=p.match_id AND pin.player_id=p.player_id AND pin.slot=p.slot AND pin.policy_version=m.policy_version
        AND NOT EXISTS(SELECT 1 FROM maskyr_ranked_results result WHERE result.match_id=m.id)
        AND NOT EXISTS(SELECT 1 FROM maskyr_xp_ledger ledger WHERE ledger.match_id=m.id)
        """;

    public Task<bool> OpenAsync(Guid matchId,Guid playerId,string runToken,CancellationToken ct)
    {
        var proof=PostgresRankedRunStore.TokenHash(runToken);
        if(matchId==Guid.Empty||playerId==Guid.Empty||proof is null)return Task.FromResult(false);
        return Transaction(async(c,tx,now)=>
        {
            await using var update=Cmd(c,tx,"""
                UPDATE maskyr_match_members p SET ranked_resume_until=COALESCE(p.ranked_resume_until,LEAST(@until,m.expires_at,run.expires_at))
                """+" "+LiveMember+"""
                 AND p.player_id=@player AND run.token_hash=@proof
                 AND (p.ranked_resume_until IS NULL OR p.ranked_resume_until>@now)
                """,("until",now.AddSeconds(RankedRunRules.ResumeGraceSeconds)),("match",matchId),("player",playerId),("proof",proof),("now",now));
            return await update.ExecuteNonQueryAsync(ct)==1;
        },ct);
    }

    public Task<AdmissionTicket?> ClaimAsync(Guid playerId,Guid matchId,CancellationToken ct)
    {
        if(playerId==Guid.Empty||matchId==Guid.Empty)return Task.FromResult<AdmissionTicket?>(null);
        return Transaction<AdmissionTicket?>(async(c,tx,now)=>
        {
            var token=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            await using var update=Cmd(c,tx,"""
                UPDATE maskyr_match_members p SET ranked_resume_hash=@ticket,
                    ranked_resume_ticket_until=LEAST(@until,p.ranked_resume_until,m.expires_at,run.expires_at)
                """+" "+LiveMember+"""
                 AND p.player_id=@player AND p.ranked_resume_until>@now
                 AND (p.ranked_resume_ticket_until IS NULL OR p.ranked_resume_ticket_until<=@now)
                 RETURNING p.ranked_resume_ticket_until
                """,("ticket",PostgresRankedRunStore.TokenHash(token)!),("until",now.AddSeconds(RankedRunRules.ResumeTicketSeconds)),
                ("match",matchId),("player",playerId),("now",now));
            await using var reader=await update.ExecuteReaderAsync(ct);
            return await reader.ReadAsync(ct)?new AdmissionTicket(matchId,token,reader.GetFieldValue<DateTimeOffset>(0)):null;
        },ct);
    }

    public Task<RankedLoadout?> ConsumeAsync(Guid matchId,string ticket,string runToken,CancellationToken ct)
    {
        var proof=PostgresRankedRunStore.TokenHash(runToken);
        var hash=PostgresRankedRunStore.TokenHash(ticket);
        if(matchId==Guid.Empty||proof is null||hash is null)return Task.FromResult<RankedLoadout?>(null);
        return Transaction<RankedLoadout?>(async(c,tx,now)=>
        {
            await using var update=Cmd(c,tx,"""
                UPDATE maskyr_match_members p SET ranked_resume_used=true,ranked_resume_until=NULL,
                    ranked_resume_hash=NULL,ranked_resume_ticket_until=NULL
                """+" "+LiveMember+"""
                 AND run.token_hash=@proof AND p.ranked_resume_hash=@ticket
                 AND p.ranked_resume_until>@now AND p.ranked_resume_ticket_until>@now
                 RETURNING pin.slot,pin.player_id,pin.policy_version,pin.character_id,pin.skill_ids
                """,("match",matchId),("ticket",hash),("proof",proof),("now",now));
            await using var reader=await update.ExecuteReaderAsync(ct);
            return await reader.ReadAsync(ct)?new RankedLoadout(reader.GetInt32(0),reader.GetGuid(1),reader.GetString(2),
                reader.GetString(3),Array.AsReadOnly(reader.GetFieldValue<string[]>(4))):null;
        },ct);
    }
}

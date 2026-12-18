using Game.Maskyr.Business.Progression;
using Game.Maskyr.Domains.Progression;
using Game.Maskyr.Infrastructures.Persistence;
using Npgsql;
using System.Security.Cryptography;

namespace Game.Maskyr.Infrastructures.Progression;

// Durable whole-roster settlement. Scoped ingress is trusted machine-only.
public sealed class PostgresRankedSettlement(PostgresConnection db,ProgressionPolicy policy,TimeProvider clock)
    : IRankedMatchSettlement, IRankedRunSettlement
{
    private readonly PostgresProgressionStore progression=new(db,policy);

    public Task<IReadOnlyList<RankedAward>> SettleAsync(Guid matchId,IReadOnlyList<RankedScore> scores,CancellationToken ct)=>
        SettleCoreAsync(matchId,scores,null,0,ct);

    public Task<IReadOnlyList<RankedAward>> SettleRunAsync(Guid matchId,string token,int terminalTick,IReadOnlyList<RankedScore> scores,CancellationToken ct)
    {
        var hash=PostgresRankedRunStore.TokenHash(token);
        if(hash is null||terminalTick!=RankedRunRules.TerminalTick)
            throw new InvalidOperationException("Invalid ranked run proof.");
        return SettleCoreAsync(matchId,scores,hash,terminalTick,ct);
    }

    private async Task<IReadOnlyList<RankedAward>> SettleCoreAsync(Guid matchId,IReadOnlyList<RankedScore> scores,byte[]? runHash,int terminalTick,CancellationToken ct)
    {
        if(matchId==Guid.Empty||scores is null||scores.Count!=4||
            scores.Any(s=>s is null||s.Slot<1||s.Slot>4||s.Score< -48000||s.Score>72000)||
            scores.Select(s=>s.Slot).Distinct().Count()!=4)
            throw new ArgumentException("Expected all four unique ranked slots with valid scores.");
        var ordered=scores.OrderBy(s=>s.Slot).ToArray();
        await using var connection=await db.OpenAsync(ct);
        await using var tx=await connection.BeginTransactionAsync(ct);

        // Coordinate match lifecycle with queue/admission; then lock players in database UUID order.
        await using(var gate=new NpgsqlCommand("SELECT pg_advisory_xact_lock(128019,3)",connection,tx))
            await gate.ExecuteNonQueryAsync(ct);
        var now=clock.GetUtcNow();
        string kind,state,version,mode;
        DateTimeOffset created,expires;
        await using(var lookup=new NpgsqlCommand("""
            SELECT kind,state,policy_version,mode,created_at,expires_at
            FROM maskyr_matches WHERE id=@match FOR UPDATE
            """,connection,tx))
        {
            lookup.Parameters.AddWithValue("match",matchId);
            await using var reader=await lookup.ExecuteReaderAsync(ct);
            if(!await reader.ReadAsync(ct))throw new InvalidOperationException("Unknown ranked match.");
            kind=reader.GetString(0);state=reader.GetString(1);version=reader.GetString(2);mode=reader.GetString(3);
            created=reader.GetFieldValue<DateTimeOffset>(4);expires=reader.GetFieldValue<DateTimeOffset>(5);
        }
        if(kind!="ranked"||mode!="deathmatch")throw new InvalidOperationException("Practice or unsupported match cannot award XP.");
        string? ratingVersion=null;
        await using(var proof=new NpgsqlCommand("SELECT token_hash,started_at,expires_at,revoked_at,rating_version FROM maskyr_ranked_runs WHERE match_id=@match FOR UPDATE",connection,tx))
        {
            proof.Parameters.AddWithValue("match",matchId);
            await using var reader=await proof.ExecuteReaderAsync(ct);
            if(await reader.ReadAsync(ct))
            {
                if(runHash is null||terminalTick!=RankedRunRules.TerminalTick||
                    !CryptographicOperations.FixedTimeEquals(runHash,reader.GetFieldValue<byte[]>(0))||
                    reader.IsDBNull(1)||!reader.IsDBNull(3)||
                    (state!="completed"&&(now<reader.GetFieldValue<DateTimeOffset>(1).AddSeconds(RankedRunRules.DurationSeconds)||
                        now>=reader.GetFieldValue<DateTimeOffset>(2))))
                    throw new InvalidOperationException("Ranked run proof rejected.");
                ratingVersion=reader.IsDBNull(4)?null:reader.GetString(4);
            }
            else if(runHash is not null)throw new InvalidOperationException("Ranked run proof rejected.");
        }
        if(state=="completed")
        {
            var historical=await ReadAwards(connection,tx,matchId,ct);
            if(historical.Count!=4||!historical.Select(a=>new RankedScore(a.Slot,a.Score)).SequenceEqual(ordered))
                throw new InvalidOperationException("Conflicting ranked result replay.");
            // A completed versioned run must have exactly the four matching durable
            // rating receipts. Never recreate missing history during a retry.
            await using(var check=new NpgsqlCommand("""
                SELECT count(*),count(*) FILTER(WHERE policy_version=@rating)
                FROM maskyr_ranked_rating_changes WHERE match_id=@match
                """,connection,tx))
            {
                check.Parameters.AddWithValue("match",matchId);
                check.Parameters.AddWithValue("rating",ratingVersion??"");
                await using var reader=await check.ExecuteReaderAsync(ct);
                if(!await reader.ReadAsync(ct)||reader.GetInt64(0)!=(ratingVersion is null?0:4)||
                    reader.GetInt64(1)!=(ratingVersion is null?0:4))
                    throw new InvalidOperationException("Incomplete historical rating receipts.");
            }
            await tx.CommitAsync(ct);
            return historical;
        }
        if(state!="allocated"||version!=policy.Version||now>=expires||now<created.AddMinutes(8))
            throw new InvalidOperationException("Ranked match is not eligible for settlement.");

        var roster=new List<(Guid Player,int Slot)>();
        await using(var members=new NpgsqlCommand("""
            SELECT player_id,slot,admitted_at FROM maskyr_match_members
            WHERE match_id=@match ORDER BY player_id
            """,connection,tx))
        {
            members.Parameters.AddWithValue("match",matchId);
            await using var reader=await members.ExecuteReaderAsync(ct);
            while(await reader.ReadAsync(ct))
            {
                if(reader.IsDBNull(2))throw new InvalidOperationException("Ranked roster was not fully admitted.");
                roster.Add((reader.GetGuid(0),reader.GetInt32(1)));
            }
        }
        if(roster.Count!=4||!roster.Select(p=>p.Slot).OrderBy(s=>s).SequenceEqual(ordered.Select(s=>s.Slot)))
            throw new InvalidOperationException("Ranked roster mismatch.");

        // A preexisting partial ledger or result needs explicit reconciliation,
        // including a partial draw that has no XP ledger entry.
        await using(var check=new NpgsqlCommand("""
            SELECT EXISTS(SELECT 1 FROM maskyr_xp_ledger WHERE match_id=@match)
                OR EXISTS(SELECT 1 FROM maskyr_ranked_results WHERE match_id=@match)
            """,connection,tx))
        {
            check.Parameters.AddWithValue("match",matchId);
            if(await check.ExecuteScalarAsync(ct) is true)
                throw new InvalidOperationException("Allocated ranked match already has ledger or result entries.");
        }
        var max=ordered.Max(s=>s.Score);
        var leaders=ordered.Count(s=>s.Score==max);
        var awards=new List<RankedAward>(4);
        foreach(var member in roster)
        {
            var score=ordered[member.Slot-1].Score;
            // Provisional policy: tied leaders draw with no XP; lower scores are completed defeats.
            bool draw=score==max&&leaders>1;
            var outcome=score==max?MatchOutcome.Victory:MatchOutcome.Defeat;
            XpReceipt? receipt=draw?null:await progression.SettleWithinAsync(connection,tx,matchId,member.Player,outcome,ct);
            if(receipt is not null&&receipt.PolicyVersion!=version)
                throw new InvalidOperationException("Award policy does not match pinned ranked policy.");
            var award=new RankedAward(member.Slot,member.Player,score,draw?"Draw":outcome.ToString(),
                receipt?.AwardedXp??0,receipt?.TotalXpAfter);
            await using(var insert=new NpgsqlCommand("""
                INSERT INTO maskyr_ranked_results(match_id,player_id,slot,score,outcome,awarded_xp,total_xp_after)
                VALUES(@match,@player,@slot,@score,@outcome,@award,@total)
                """,connection,tx))
            {
                insert.Parameters.AddWithValue("match",matchId);insert.Parameters.AddWithValue("player",member.Player);
                insert.Parameters.AddWithValue("slot",member.Slot);insert.Parameters.AddWithValue("score",score);
                insert.Parameters.AddWithValue("outcome",award.Outcome);insert.Parameters.AddWithValue("award",award.AwardedXp);
                insert.Parameters.Add("total",NpgsqlTypes.NpgsqlDbType.Bigint).Value=(object?)award.TotalXpAfter??DBNull.Value;
                await insert.ExecuteNonQueryAsync(ct);
            }
            awards.Add(award);
        }

        if(ratingVersion is not null)
        {
            if(ratingVersion!=RankedRatingRules.Version)throw new InvalidOperationException("Unknown pinned rating policy.");
            await PostgresRankedRatingStore.ApplyWithinAsync(connection,tx,matchId,awards,ct);
        }

        await using(var clear=new NpgsqlCommand("""
            UPDATE maskyr_match_members SET ranked_resume_until=NULL,ranked_resume_hash=NULL,ranked_resume_ticket_until=NULL
            WHERE match_id=@match
            """,connection,tx))
        {
            clear.Parameters.AddWithValue("match",matchId);
            await clear.ExecuteNonQueryAsync(ct);
        }
        await using(var finish=new NpgsqlCommand("""
            UPDATE maskyr_matches SET state='completed',closed_at=@now WHERE id=@match
            """,connection,tx))
        {
            finish.Parameters.AddWithValue("now",now);finish.Parameters.AddWithValue("match",matchId);
            await finish.ExecuteNonQueryAsync(ct);
        }
        await tx.CommitAsync(ct);
        return awards.OrderBy(a=>a.Slot).ToArray();
    }

    private static async Task<IReadOnlyList<RankedAward>> ReadAwards(NpgsqlConnection connection,NpgsqlTransaction tx,Guid matchId,CancellationToken ct)
    {
        await using var cmd=new NpgsqlCommand("""
            SELECT slot,player_id,score,outcome,awarded_xp,total_xp_after
            FROM maskyr_ranked_results WHERE match_id=@match ORDER BY slot
            """,connection,tx);
        cmd.Parameters.AddWithValue("match",matchId);
        await using var reader=await cmd.ExecuteReaderAsync(ct);
        var results=new List<RankedAward>();
        while(await reader.ReadAsync(ct))
            results.Add(new RankedAward(reader.GetInt32(0),reader.GetGuid(1),reader.GetInt32(2),
                reader.GetString(3),reader.GetInt32(4),reader.IsDBNull(5)?null:reader.GetInt64(5)));
        return results.AsReadOnly();
    }
}

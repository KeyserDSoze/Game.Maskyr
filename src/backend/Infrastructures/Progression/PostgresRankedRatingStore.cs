using Game.Maskyr.Business.Progression;
using Game.Maskyr.Domains.Progression;
using Game.Maskyr.Infrastructures.Persistence;
using Npgsql;
using static Game.Maskyr.Infrastructures.Matchmaking.PostgresMatchmakingStore;

namespace Game.Maskyr.Infrastructures.Progression;

public sealed class PostgresRankedRatingStore(PostgresConnection db):IRankedRatingReader
{
    internal static async Task<Dictionary<Guid,(int Rating,long Played)>> ReadWithinAsync(NpgsqlConnection c,NpgsqlTransaction tx,
        Guid[] players,CancellationToken ct)
    {
        var values=players.ToDictionary(p=>p,_=>(Rating:RankedRatingRules.Initial,Played:0L));
        await using var query=Cmd(c,tx,"""
            SELECT player_id,rating,played FROM maskyr_ranked_ratings
            WHERE player_id=ANY(@players) AND policy_version=@version
            """,("players",players),("version",RankedRatingRules.Version));
        await using var reader=await query.ExecuteReaderAsync(ct);
        while(await reader.ReadAsync(ct))values[reader.GetGuid(0)]=(reader.GetInt32(1),reader.GetInt64(2));
        return values;
    }

    // Shared matchmaking advisory lock is held by the authoritative settlement.
    // Result rows already exist in this transaction. No independent write path.
    internal static async Task ApplyWithinAsync(NpgsqlConnection c,NpgsqlTransaction tx,Guid match,
        IReadOnlyList<RankedAward> awards,CancellationToken ct)
    {
        var values=await ReadWithinAsync(c,tx,awards.Select(a=>a.PlayerId).ToArray(),ct);
        var adjustments=RankedRatingRules.Calculate(awards.Select(a=>new RankedRatingInput(a.Slot,values[a.PlayerId].Rating,a.Score)).ToArray());
        foreach(var award in awards.OrderBy(a=>a.PlayerId))
        {
            var change=adjustments[award.Slot-1];
            long played=checked(values[award.PlayerId].Played+1);
            await using(var insert=Cmd(c,tx,"""
                INSERT INTO maskyr_ranked_rating_changes(match_id,player_id,policy_version,rating_before,rating_after,played_after)
                VALUES(@match,@player,@version,@before,@after,@played)
                """,("match",match),("player",award.PlayerId),("version",RankedRatingRules.Version),
                ("before",change.Before),("after",change.After),("played",played)))
                await insert.ExecuteNonQueryAsync(ct);
            await using(var update=Cmd(c,tx,"""
                INSERT INTO maskyr_ranked_ratings(player_id,policy_version,rating,played)
                VALUES(@player,@version,@rating,@played)
                ON CONFLICT(player_id,policy_version) DO UPDATE SET rating=EXCLUDED.rating,played=EXCLUDED.played
                """,("player",award.PlayerId),("version",RankedRatingRules.Version),("rating",change.After),("played",played)))
                await update.ExecuteNonQueryAsync(ct);
        }
    }

    public async Task<RankedRatingView> GetAsync(Guid playerId,CancellationToken ct)
    {
        if(playerId==Guid.Empty)throw new ArgumentException("Expected player.",nameof(playerId));
        await using var c=await db.OpenAsync(ct);
        await using var query=new NpgsqlCommand("""
            SELECT rating,played FROM maskyr_ranked_ratings WHERE player_id=@player AND policy_version=@version
            """,c);
        query.Parameters.AddWithValue("player",playerId);
        query.Parameters.AddWithValue("version",RankedRatingRules.Version);
        await using var reader=await query.ExecuteReaderAsync(ct);
        int rating=RankedRatingRules.Initial;long played=0;
        if(await reader.ReadAsync(ct)){rating=reader.GetInt32(0);played=reader.GetInt64(1);}
        return new(RankedRatingRules.Version,rating,played,RankedRatingRules.Tier(rating,played));
    }

    // Keep exact receipt and archive visibility identical.
    private const string OwnCompletedChanges="""
        FROM maskyr_ranked_rating_changes change
        JOIN maskyr_matches m ON m.id=change.match_id AND m.kind='ranked' AND m.state='completed'
        JOIN maskyr_ranked_runs run ON run.match_id=m.id AND run.rating_version=change.policy_version
        JOIN maskyr_match_members p ON p.match_id=m.id AND p.player_id=change.player_id AND p.admitted_at IS NOT NULL
        WHERE change.player_id=@player
        """;

    public async Task<RankedRatingHistory> GetHistoryAsync(Guid playerId,int limit,long? beforePlayed,CancellationToken ct)
    {
        if(playerId==Guid.Empty)throw new ArgumentException("Expected player.",nameof(playerId));
        if(limit<1||limit>RankedRatingRules.HistoryLimit)throw new ArgumentOutOfRangeException(nameof(limit));
        if(beforePlayed.HasValue&&beforePlayed.Value<1)throw new ArgumentOutOfRangeException(nameof(beforePlayed));
        await using var c=await db.OpenAsync(ct);
        await using var query=new NpgsqlCommand("""
            SELECT change.match_id,change.policy_version,change.rating_before,change.rating_after,change.played_after,m.closed_at
            """+" "+OwnCompletedChanges+"""
             AND change.policy_version=@version
             AND (@before IS NULL OR change.played_after<@before)
             ORDER BY change.played_after DESC LIMIT @limit
            """,c);
        query.Parameters.AddWithValue("player",playerId);query.Parameters.AddWithValue("version",RankedRatingRules.Version);
        query.Parameters.Add("before",NpgsqlTypes.NpgsqlDbType.Bigint).Value=(object?)beforePlayed??DBNull.Value;
        query.Parameters.AddWithValue("limit",limit+1);
        var items=new List<RankedRatingHistoryItem>();
        await using var reader=await query.ExecuteReaderAsync(ct);
        while(await reader.ReadAsync(ct))
            items.Add(new(reader.GetGuid(0),reader.GetString(1),reader.GetInt32(2),reader.GetInt32(3),
                reader.GetInt64(4),reader.GetFieldValue<DateTimeOffset>(5)));
        bool more=items.Count>limit;
        if(more)items.RemoveAt(limit);
        return new(items.AsReadOnly(),more?items[^1].PlayedAfter:null);
    }

    public async Task<RankedRatingStanding> GetStandingAsync(Guid playerId,CancellationToken ct)
    {
        if(playerId==Guid.Empty)throw new ArgumentException("Expected player.",nameof(playerId));
        await using var c=await db.OpenAsync(ct);
        // A single statement gives the own projection and comparison population
        // one MVCC snapshot. Only counts, never another player's row, leave SQL.
        await using var query=new NpgsqlCommand("""
            WITH own AS (
                SELECT COALESCE(r.rating,@initial) AS rating,COALESCE(r.played,0) AS played
                FROM (SELECT @player AS player_id) subject
                LEFT JOIN maskyr_ranked_ratings r ON r.player_id=subject.player_id AND r.policy_version=@version
            ), peak AS (
                SELECT max(GREATEST(change.rating_before,change.rating_after)) AS value
            """+" "+OwnCompletedChanges+"""
                 AND change.policy_version=@version
            )
            SELECT own.rating,own.played,GREATEST(@initial,own.rating,COALESCE(peak.value,@initial)),
                counts.participants,
                CASE WHEN own.played>=@placement THEN counts.higher+1 ELSE NULL END
            FROM own CROSS JOIN peak
            CROSS JOIN LATERAL (
                SELECT count(*) AS participants,count(*) FILTER(WHERE r.rating>own.rating) AS higher
                FROM maskyr_ranked_ratings r WHERE r.policy_version=@version AND r.played>=@placement
            ) counts
            """,c);
        query.Parameters.AddWithValue("player",playerId);query.Parameters.AddWithValue("version",RankedRatingRules.Version);
        query.Parameters.AddWithValue("initial",RankedRatingRules.Initial);query.Parameters.AddWithValue("placement",RankedRatingRules.PlacementMatches);
        await using var reader=await query.ExecuteReaderAsync(ct);
        if(!await reader.ReadAsync(ct))throw new InvalidOperationException("Missing rating standing.");
        int rating=reader.GetInt32(0);long played=reader.GetInt64(1);
        return new(RankedRatingRules.Version,rating,played,RankedRatingRules.Tier(rating,played),reader.GetInt32(2),
            reader.IsDBNull(4)?null:reader.GetInt64(4),reader.GetInt64(3));
    }

    public async Task<RankedRatingChange?> GetChangeAsync(Guid playerId,Guid matchId,CancellationToken ct)
    {
        if(playerId==Guid.Empty||matchId==Guid.Empty)return null;
        await using var c=await db.OpenAsync(ct);
        await using var query=new NpgsqlCommand("""
            SELECT change.policy_version,change.rating_before,change.rating_after,change.played_after
            """+" "+OwnCompletedChanges+" AND change.match_id=@match",c);
        query.Parameters.AddWithValue("match",matchId);query.Parameters.AddWithValue("player",playerId);
        await using var reader=await query.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct)?new RankedRatingChange(matchId,reader.GetString(0),reader.GetInt32(1),reader.GetInt32(2),reader.GetInt64(3)):null;
    }
}

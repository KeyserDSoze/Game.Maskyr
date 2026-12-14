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

    public async Task<RankedRatingChange?> GetChangeAsync(Guid playerId,Guid matchId,CancellationToken ct)
    {
        if(playerId==Guid.Empty||matchId==Guid.Empty)return null;
        await using var c=await db.OpenAsync(ct);
        await using var query=new NpgsqlCommand("""
            SELECT change.policy_version,change.rating_before,change.rating_after,change.played_after
            FROM maskyr_ranked_rating_changes change
            JOIN maskyr_matches m ON m.id=change.match_id AND m.kind='ranked' AND m.state='completed'
            JOIN maskyr_ranked_runs run ON run.match_id=m.id AND run.rating_version=change.policy_version
            JOIN maskyr_match_members p ON p.match_id=m.id AND p.player_id=change.player_id AND p.admitted_at IS NOT NULL
            WHERE change.match_id=@match AND change.player_id=@player
            """,c);
        query.Parameters.AddWithValue("match",matchId);query.Parameters.AddWithValue("player",playerId);
        await using var reader=await query.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct)?new RankedRatingChange(matchId,reader.GetString(0),reader.GetInt32(1),reader.GetInt32(2),reader.GetInt64(3)):null;
    }
}

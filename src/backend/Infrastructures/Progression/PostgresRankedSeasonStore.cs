using Game.Maskyr.Business.Progression;
using Game.Maskyr.Domains.Progression;
using Game.Maskyr.Infrastructures.Persistence;
using Npgsql;
using static Game.Maskyr.Infrastructures.Matchmaking.PostgresMatchmakingStore;

namespace Game.Maskyr.Infrastructures.Progression;

public sealed class PostgresRankedSeasonStore(PostgresConnection db,TimeProvider clock):IRankedSeasonStore
{
    public async Task<bool> CreateAsync(string key,DateTimeOffset startsAt,DateTimeOffset endsAt,CancellationToken ct)
    {
        if(!RankedSeasonRules.ValidKey(key)||!RankedSeasonRules.ValidWindow(startsAt,endsAt))return false;
        startsAt=startsAt.ToUniversalTime();endsAt=endsAt.ToUniversalTime();
        await using var c=await db.OpenAsync(ct);
        await using var tx=await c.BeginTransactionAsync(ct);
        await using(var gate=Cmd(c,tx,"SELECT pg_advisory_xact_lock(128019,3)"))
            await gate.ExecuteNonQueryAsync(ct);
        await using(var lookup=Cmd(c,tx,"SELECT starts_at,ends_at FROM maskyr_ranked_seasons WHERE season_key=@key",("key",key)))
        await using(var reader=await lookup.ExecuteReaderAsync(ct))
            if(await reader.ReadAsync(ct))
            {
                bool same=reader.GetFieldValue<DateTimeOffset>(0)==startsAt&&reader.GetFieldValue<DateTimeOffset>(1)==endsAt;
                return same;
            }
        // Do not retroactively label already-issued runs.
        if(endsAt<=clock.GetUtcNow())return false;
        await using var insert=Cmd(c,tx,"""
            INSERT INTO maskyr_ranked_seasons(season_key,starts_at,ends_at)
            SELECT @key,@start,@end WHERE NOT EXISTS(
                SELECT 1 FROM maskyr_ranked_seasons WHERE starts_at<@end AND ends_at>@start)
            ON CONFLICT DO NOTHING
            """,("key",key),("start",startsAt),("end",endsAt));
        bool created=await insert.ExecuteNonQueryAsync(ct)==1;
        await tx.CommitAsync(ct);
        return created;
    }

    public async Task<RankedSeasonView> GetAsync(Guid playerId,string? seasonKey,CancellationToken ct)
    {
        if(playerId==Guid.Empty)throw new ArgumentException("Expected player.",nameof(playerId));
        if(seasonKey!=null&&!RankedSeasonRules.ValidKey(seasonKey))return new RankedSeasonView("inactive");
        await using var c=await db.OpenAsync(ct);
        await using var query=new NpgsqlCommand("""
            WITH selected AS (
                SELECT season_key,starts_at,ends_at FROM maskyr_ranked_seasons
                WHERE CASE WHEN @key IS NULL THEN starts_at<=@now AND ends_at>@now ELSE season_key=@key END
            ), totals AS (
                SELECT r.player_id,count(*) AS played,count(*) FILTER (WHERE r.outcome='Victory') AS wins,
                    count(*) FILTER (WHERE r.outcome='Defeat') AS losses,count(*) FILTER (WHERE r.outcome='Draw') AS draws,
                    sum(CASE r.outcome WHEN 'Victory' THEN 3 WHEN 'Draw' THEN 1 ELSE 0 END) AS points
                FROM selected s JOIN maskyr_ranked_runs run ON run.season_key=s.season_key
                JOIN maskyr_matches m ON m.id=run.match_id AND m.kind='ranked' AND m.state='completed'
                JOIN maskyr_ranked_results r ON r.match_id=m.id
                GROUP BY r.player_id
            ), standings AS (
                SELECT *,rank() OVER (ORDER BY points DESC,wins DESC) AS position FROM totals
            )
            SELECT s.season_key,s.starts_at,s.ends_at,COALESCE(a.played,0),COALESCE(a.wins,0),
                COALESCE(a.losses,0),COALESCE(a.draws,0),COALESCE(a.points,0),a.position,
                (SELECT count(*) FROM standings)
            FROM selected s LEFT JOIN standings a ON a.player_id=@player
            """,c);
        query.Parameters.Add("key",NpgsqlTypes.NpgsqlDbType.Text).Value=(object?)seasonKey??DBNull.Value;
        var now=clock.GetUtcNow();
        query.Parameters.AddWithValue("now",now);query.Parameters.AddWithValue("player",playerId);
        await using var reader=await query.ExecuteReaderAsync(ct);
        if(!await reader.ReadAsync(ct))return new RankedSeasonView("inactive");
        var start=reader.GetFieldValue<DateTimeOffset>(1);var end=reader.GetFieldValue<DateTimeOffset>(2);
        return new RankedSeasonView(now<start?"upcoming":now>=end?"closed":"active",reader.GetString(0),start,end,
            reader.GetInt64(3),reader.GetInt64(4),reader.GetInt64(5),reader.GetInt64(6),reader.GetInt64(7),
            reader.IsDBNull(8)?null:reader.GetInt64(8),reader.GetInt64(9));
    }
}

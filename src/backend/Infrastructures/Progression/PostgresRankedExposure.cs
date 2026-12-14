using Game.Maskyr.Domains.Progression;
using Npgsql;
using static Game.Maskyr.Infrastructures.Matchmaking.PostgresMatchmakingStore;

namespace Game.Maskyr.Infrastructures.Progression;

internal static class PostgresRankedExposure
{
    // One bounded aggregate projection, no individual match IDs leave the store.
    // Count grants regardless of eventual result or revocation; excludes legacy/practice.
    internal static async Task<IReadOnlyList<RankedExposure>> ReadAsync(NpgsqlConnection c,NpgsqlTransaction tx,
        Guid[] players,DateTimeOffset now,CancellationToken ct)
    {
        await using var query=Cmd(c,tx,"""
            WITH recent AS (
                SELECT member.match_id,member.player_id
                FROM maskyr_ranked_runs run
                JOIN maskyr_matches m ON m.id=run.match_id AND m.kind='ranked'
                JOIN maskyr_match_members member ON member.match_id=run.match_id
                WHERE run.issued_at>@cutoff AND run.issued_at<=@now
                  AND member.player_id=ANY(@players)
            )
            SELECT player_id,NULL::uuid AS opponent,count(*) AS encounters
            FROM recent GROUP BY player_id
            UNION ALL
            SELECT a.player_id,b.player_id,count(*)
            FROM recent a JOIN recent b ON a.match_id=b.match_id AND a.player_id<b.player_id
            GROUP BY a.player_id,b.player_id
            """,("cutoff",now-RankedRosterRules.Window),("now",now),("players",players));
        var exposure=new List<RankedExposure>();
        await using var reader=await query.ExecuteReaderAsync(ct);
        while(await reader.ReadAsync(ct))
            exposure.Add(new(reader.GetGuid(0),reader.IsDBNull(1)?null:reader.GetGuid(1),reader.GetInt64(2)));
        return exposure.AsReadOnly();
    }
}

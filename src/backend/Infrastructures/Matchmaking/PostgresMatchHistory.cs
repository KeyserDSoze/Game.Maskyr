using Game.Maskyr.Business.Matchmaking;
using Game.Maskyr.Domains.Matchmaking;
using Game.Maskyr.Infrastructures.Persistence;
using Npgsql;

namespace Game.Maskyr.Infrastructures.Matchmaking;

public sealed class PostgresMatchHistory(PostgresConnection db):IMatchHistory,IMatchReceiptReader
{
    // Online matches and matches against the computer, seen by one player.
    private const string OwnClosed="""
        SELECT id,mode,kind,state,closed_at,score,outcome,xp,total_after,
            difficulty,character_id,placement,targets,mistakes,falls
        FROM (
            SELECT m.id,m.mode,m.kind,m.state,m.closed_at,
                COALESCE(p.score,r.score) AS score,COALESCE(p.outcome,r.outcome) AS outcome,
                COALESCE(r.awarded_xp,0) AS xp,r.total_xp_after AS total_after,
                NULL::text AS difficulty,NULL::text AS character_id,NULL::smallint AS placement,
                0 AS targets,0 AS mistakes,0 AS falls
            FROM maskyr_match_members member
            JOIN maskyr_matches m ON m.id=member.match_id
            LEFT JOIN maskyr_practice_results p ON m.kind='practice' AND p.match_id=m.id AND p.player_id=member.player_id
            LEFT JOIN maskyr_ranked_results r ON m.kind='ranked' AND r.match_id=m.id AND r.player_id=member.player_id
            WHERE member.player_id=@player AND member.admitted_at IS NOT NULL AND m.state IN ('completed','aborted')
            UNION ALL
            SELECT t.match_id,t.mode,'training','completed',t.completed_at,t.score,t.outcome,0,NULL::bigint,
                t.difficulty,t.character_id,t.placement,t.targets,t.mistakes,t.falls
            FROM maskyr_training_matches t
            WHERE t.player_id=@player
        ) own
        """;

    private static MatchHistoryEntry Read(NpgsqlDataReader reader)=>new(reader.GetGuid(0),reader.GetString(1),reader.GetString(2),
        reader.GetString(3),reader.GetFieldValue<DateTimeOffset>(4),reader.IsDBNull(5)?null:reader.GetInt32(5),
        reader.IsDBNull(6)?null:reader.GetString(6),reader.GetInt32(7),reader.IsDBNull(8)?null:reader.GetInt64(8),
        reader.IsDBNull(9)?null:new TrainingDetail(reader.GetString(9),reader.GetString(10),reader.GetInt16(11),
            reader.GetInt32(12),reader.GetInt32(13),reader.GetInt32(14)));

    public async Task<MatchHistoryPage> GetAsync(Guid playerId,int limit,CancellationToken ct)
    {
        if(playerId==Guid.Empty)throw new ArgumentException("Expected player.",nameof(playerId));
        if(limit<1||limit>50)throw new ArgumentOutOfRangeException(nameof(limit));
        await using var connection=await db.OpenAsync(ct);
        await using var query=new NpgsqlCommand(OwnClosed+" ORDER BY closed_at DESC,id DESC LIMIT @limit",connection);
        query.Parameters.AddWithValue("player",playerId);query.Parameters.AddWithValue("limit",limit);
        var items=new List<MatchHistoryEntry>();
        await using var reader=await query.ExecuteReaderAsync(ct);
        while(await reader.ReadAsync(ct))items.Add(Read(reader));
        return new MatchHistoryPage(items.AsReadOnly());
    }

    public async Task<MatchHistoryEntry?> GetMatchAsync(Guid playerId,Guid matchId,CancellationToken ct)
    {
        if(playerId==Guid.Empty||matchId==Guid.Empty)return null;
        await using var connection=await db.OpenAsync(ct);
        await using var query=new NpgsqlCommand(OwnClosed+" WHERE id=@match",connection);
        query.Parameters.AddWithValue("player",playerId);query.Parameters.AddWithValue("match",matchId);
        await using var reader=await query.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct)?Read(reader):null;
    }

    public async Task<PlayerStatistics> GetStatisticsAsync(Guid playerId,CancellationToken ct)
    {
        if(playerId==Guid.Empty)throw new ArgumentException("Expected player.",nameof(playerId));
        await using var connection=await db.OpenAsync(ct);
        await using var query=new NpgsqlCommand("WITH history AS ("+OwnClosed+"""
            )
            SELECT mode,kind,count(*) FILTER (WHERE state='completed'),count(*) FILTER (WHERE state='aborted'),
                count(score),count(*) FILTER (WHERE outcome='Victory'),count(*) FILTER (WHERE outcome='Defeat'),
                count(*) FILTER (WHERE outcome='Draw'),COALESCE(sum(score),0),max(score),COALESCE(sum(xp),0),
                COALESCE(sum(targets),0),COALESCE(sum(mistakes),0),COALESCE(sum(falls),0)
            FROM history GROUP BY mode,kind ORDER BY mode,kind
            """,connection);
        query.Parameters.AddWithValue("player",playerId);
        var rows=new List<ModeStatistics>();
        await using var reader=await query.ExecuteReaderAsync(ct);
        while(await reader.ReadAsync(ct))
            rows.Add(new ModeStatistics(reader.GetString(0),reader.GetString(1),reader.GetInt64(2),
                reader.GetInt64(3),reader.GetInt64(4),reader.GetInt64(5),reader.GetInt64(6),reader.GetInt64(7),
                reader.GetInt64(8),reader.IsDBNull(9)?null:reader.GetInt32(9),reader.GetInt64(10),
                reader.GetInt64(11),reader.GetInt64(12),reader.GetInt64(13)));
        return new PlayerStatistics(rows.AsReadOnly());
    }
}

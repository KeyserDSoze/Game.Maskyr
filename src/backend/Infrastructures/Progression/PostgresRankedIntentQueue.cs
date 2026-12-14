using Game.Maskyr.Business.Progression;
using Game.Maskyr.Domains.Progression;
using Game.Maskyr.Infrastructures.Persistence;
using Npgsql;
using static Game.Maskyr.Infrastructures.Matchmaking.PostgresMatchmakingStore;

namespace Game.Maskyr.Infrastructures.Progression;

// Local intent queue, not admission authority. All state changes share the practice/allocator lock.
public sealed class PostgresRankedIntentQueue(PostgresConnection db,TimeProvider clock):IRankedIntentQueue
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

    private static async Task<bool> NoLobbyAndExistsAsync(NpgsqlConnection c,NpgsqlTransaction tx,Guid player,DateTimeOffset now,CancellationToken ct)
    {
        await using var query=Cmd(c,tx,"""
            SELECT EXISTS(SELECT 1 FROM maskyr_players WHERE id=@player)
            AND NOT EXISTS(SELECT 1 FROM maskyr_practice_lobby_members p
                JOIN maskyr_practice_lobbies l ON l.id=p.lobby_id WHERE p.player_id=@player AND l.expires_at>@now)
            """,("player",player),("now",now));
        return await query.ExecuteScalarAsync(ct) is true;
    }

    internal static async Task<bool> IsIdleAsync(NpgsqlConnection c,NpgsqlTransaction tx,Guid player,DateTimeOffset now,CancellationToken ct)=>
        (await View(c,tx,player,now,ct,ignoreRankedIntent:true)).State=="idle"&&
        await NoLobbyAndExistsAsync(c,tx,player,now,ct);

    internal static async Task PruneAsync(NpgsqlConnection c,NpgsqlTransaction tx,DateTimeOffset now,CancellationToken ct)
    {
        await using var prune=Cmd(c,tx,"DELETE FROM maskyr_ranked_queue WHERE expires_at<=@now",("now",now));
        await prune.ExecuteNonQueryAsync(ct);
    }

    private static async Task<RankedQueueStatus> StatusAsync(NpgsqlConnection c,NpgsqlTransaction tx,Guid player,DateTimeOffset now,CancellationToken ct)
    {
        var practice=await View(c,tx,player,now,ct,ignoreRankedIntent:true);
        if(practice.State=="busy")return new("reserved");
        if(practice.State!="idle"||!await NoLobbyAndExistsAsync(c,tx,player,now,ct))return new("busy");
        await using var own=Cmd(c,tx,"SELECT expires_at FROM maskyr_ranked_queue WHERE player_id=@player AND expires_at>@now",
            ("player",player),("now",now));
        await using var reader=await own.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct)?new("queued",reader.GetFieldValue<DateTimeOffset>(0)):new("idle");
    }

    public Task<RankedQueueStatus> GetAsync(Guid playerId,CancellationToken ct)=>
        Transaction((c,tx,now)=>StatusAsync(c,tx,playerId,now,ct),ct);

    public Task<RankedQueueStatus> JoinAsync(Guid playerId,CancellationToken ct)=>
        Transaction<RankedQueueStatus>(async(c,tx,now)=>
        {
            await PruneAsync(c,tx,now,ct);
            var status=await StatusAsync(c,tx,playerId,now,ct);
            if(status.State!="idle"&&status.State!="queued")return status;
            var exposure=await PostgresRankedExposure.ReadAsync(c,tx,[playerId],now,ct);
            if(exposure.Any(e=>e.Opponent is null&&e.Count>=RankedRosterRules.PlayerLimit))
            {
                await DeleteAsync(c,tx,playerId,ct);
                return new("limited");
            }
            if(status.State=="idle")
            {
                await using var count=Cmd(c,tx,"SELECT count(*) FROM maskyr_ranked_queue");
                if(await count.ExecuteScalarAsync(ct) is long live&&live>=RankedQueueRules.Capacity)return new("full");
            }
            var expiry=now.AddSeconds(RankedQueueRules.LeaseSeconds);
            await using(var join=Cmd(c,tx,"""
                INSERT INTO maskyr_ranked_queue(player_id,joined_at,expires_at) VALUES(@player,@now,@expiry)
                ON CONFLICT(player_id) DO UPDATE SET expires_at=EXCLUDED.expires_at,
                    joined_at=LEAST(maskyr_ranked_queue.joined_at,EXCLUDED.joined_at)
                """,("player",playerId),("now",now),("expiry",expiry)))
                await join.ExecuteNonQueryAsync(ct);
            return new("queued",expiry);
        },ct);

    private static async Task DeleteAsync(NpgsqlConnection c,NpgsqlTransaction tx,Guid player,CancellationToken ct)
    {
        await using var delete=Cmd(c,tx,"DELETE FROM maskyr_ranked_queue WHERE player_id=@player",("player",player));
        await delete.ExecuteNonQueryAsync(ct);
    }

    public Task LeaveAsync(Guid playerId,CancellationToken ct)=>
        Transaction(async(c,tx,now)=>{await DeleteAsync(c,tx,playerId,ct);return true;},ct);
}

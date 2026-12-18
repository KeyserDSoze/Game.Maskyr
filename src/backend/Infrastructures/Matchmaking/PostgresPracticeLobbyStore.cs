using System.Security.Cryptography;
using Game.Maskyr.Business.Matchmaking;
using Game.Maskyr.Domains.Matchmaking;
using Game.Maskyr.Infrastructures.Persistence;
using Npgsql;
using static Game.Maskyr.Infrastructures.Matchmaking.PostgresMatchmakingStore;

namespace Game.Maskyr.Infrastructures.Matchmaking;

// Same advisory lock as public queue and match lifecycle: membership and allocation cannot race.
public sealed class PostgresPracticeLobbyStore(PostgresConnection db,TimeProvider clock):IPracticeLobbyStore
{
    private async Task<T> Transaction<T>(Func<NpgsqlConnection,NpgsqlTransaction,DateTimeOffset,Task<T>> action,CancellationToken ct)
    {
        await using var c=await db.OpenAsync(ct);
        await using var tx=await c.BeginTransactionAsync(ct);
        await using(var gate=new NpgsqlCommand("SELECT pg_advisory_xact_lock(128019,3)",c,tx))
            await gate.ExecuteNonQueryAsync(ct);
        var now=clock.GetUtcNow();
        await using(var prune=Cmd(c,tx,"DELETE FROM maskyr_practice_lobbies WHERE expires_at<=@now",("now",now)))
            await prune.ExecuteNonQueryAsync(ct);
        var result=await action(c,tx,now);
        await tx.CommitAsync(ct);
        return result;
    }

    private static async Task<LobbyView?> Own(NpgsqlConnection c,NpgsqlTransaction tx,Guid player,CancellationToken ct)
    {
        await using var query=Cmd(c,tx,"""
            SELECT l.id,l.mode,(SELECT count(*) FROM maskyr_practice_lobby_members a WHERE a.lobby_id=l.id),
                l.owner_id=@player,l.expires_at
            FROM maskyr_practice_lobby_members member JOIN maskyr_practice_lobbies l ON l.id=member.lobby_id
            WHERE member.player_id=@player
            """,("player",player));
        await using var reader=await query.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct)?new LobbyView(reader.GetGuid(0),reader.GetString(1),checked((int)reader.GetInt64(2)),
            reader.GetBoolean(3),reader.GetFieldValue<DateTimeOffset>(4)):null;
    }

    public Task<LobbyView?> GetAsync(Guid playerId,CancellationToken ct)=>Transaction((c,tx,now)=>Own(c,tx,playerId,ct),ct);

    public Task<CreatedLobby?> CreateAsync(Guid playerId,string mode,CancellationToken ct)
    {
        if(playerId==Guid.Empty||!PracticeModes.Supports(mode))return Task.FromResult<CreatedLobby?>(null);
        return Transaction<CreatedLobby?>(async(c,tx,now)=>
        {
            if(await Own(c,tx,playerId,ct) is not null||(await View(c,tx,playerId,now,ct)).State!="idle")return null;
            var id=Guid.NewGuid();
            var token=RandomNumberGenerator.GetBytes(16);
            var code=Convert.ToHexString(token);
            var hash=SHA256.HashData(token);
            var expiry=now.AddMinutes(10);
            await using(var create=Cmd(c,tx,"""
                INSERT INTO maskyr_practice_lobbies(id,owner_id,mode,invite_hash,created_at,expires_at)
                VALUES(@id,@owner,@mode,@hash,@now,@expiry)
                """,("id",id),("owner",playerId),("mode",mode),("hash",hash),("now",now),("expiry",expiry)))
                await create.ExecuteNonQueryAsync(ct);
            await AddMember(c,tx,id,playerId,now,ct);
            return new CreatedLobby(new LobbyView(id,mode,1,true,expiry),code);
        },ct);
    }

    public Task<LobbyView?> JoinAsync(Guid playerId,string inviteCode,CancellationToken ct)
    {
        if(playerId==Guid.Empty||inviteCode is null||inviteCode.Length!=32||!inviteCode.All(Uri.IsHexDigit))
            return Task.FromResult<LobbyView?>(null);
        var hash=SHA256.HashData(Convert.FromHexString(inviteCode));
        return Transaction<LobbyView?>(async(c,tx,now)=>
        {
            Guid lobby;
            int count;
            await using(var query=Cmd(c,tx,"""
                SELECT l.id,(SELECT count(*) FROM maskyr_practice_lobby_members m WHERE m.lobby_id=l.id)
                FROM maskyr_practice_lobbies l WHERE l.invite_hash=@hash
                """,("hash",hash)))
            {
                await using var reader=await query.ExecuteReaderAsync(ct);
                if(!await reader.ReadAsync(ct))return null;
                lobby=reader.GetGuid(0);count=checked((int)reader.GetInt64(1));
            }
            var own=await Own(c,tx,playerId,ct);
            if(own is not null)return own.LobbyId==lobby?own:null;
            if(count>=4||(await View(c,tx,playerId,now,ct)).State!="idle")return null;
            await AddMember(c,tx,lobby,playerId,now,ct);
            return await Own(c,tx,playerId,ct);
        },ct);
    }

    private static async Task AddMember(NpgsqlConnection c,NpgsqlTransaction tx,Guid lobby,Guid player,DateTimeOffset now,CancellationToken ct)
    {
        await using var insert=Cmd(c,tx,"INSERT INTO maskyr_practice_lobby_members(lobby_id,player_id,joined_at) VALUES(@lobby,@player,@now)",
            ("lobby",lobby),("player",player),("now",now));
        await insert.ExecuteNonQueryAsync(ct);
    }

    public Task<bool> LeaveAsync(Guid playerId,CancellationToken ct)=>Transaction(async(c,tx,now)=>
    {
        var own=await Own(c,tx,playerId,ct);
        if(own is null)return false;
        await using var remove=own.IsOwner?Cmd(c,tx,"DELETE FROM maskyr_practice_lobbies WHERE id=@lobby",("lobby",own.LobbyId)):
            Cmd(c,tx,"DELETE FROM maskyr_practice_lobby_members WHERE player_id=@player",("player",playerId));
        return await remove.ExecuteNonQueryAsync(ct)==1;
    },ct);

    public Task<QueueView?> StartAsync(Guid playerId,CancellationToken ct)=>Transaction<QueueView?>(async(c,tx,now)=>
    {
        var own=await Own(c,tx,playerId,ct);
        if(own is null)
        {
            // Recover a lost start response without creating another match.
            var assigned=await View(c,tx,playerId,now,ct);
            return assigned.State=="assigned"?assigned:null;
        }
        if(!own.IsOwner||own.MemberCount!=4)return null;
        var roster=new List<Guid>();
        await using(var query=Cmd(c,tx,"""
            SELECT player_id FROM maskyr_practice_lobby_members WHERE lobby_id=@lobby
            ORDER BY (player_id=@owner) DESC,joined_at,player_id
            """,("lobby",own.LobbyId),("owner",playerId)))
        await using(var reader=await query.ExecuteReaderAsync(ct))
            while(await reader.ReadAsync(ct))roster.Add(reader.GetGuid(0));
        if(roster.Count!=4)return null;
        foreach(var member in roster)
            if((await View(c,tx,member,now,ct)).State!="idle")return null;
        await AllocateAsync(c,tx,roster,own.Mode,now,ct);
        await using(var remove=Cmd(c,tx,"DELETE FROM maskyr_practice_lobbies WHERE id=@lobby",("lobby",own.LobbyId)))
            await remove.ExecuteNonQueryAsync(ct);
        return await View(c,tx,playerId,now,ct);
    },ct);
}

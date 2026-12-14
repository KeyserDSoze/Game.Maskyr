using Game.Maskyr.Business.Progression;
using Game.Maskyr.Domains.Progression;
using Game.Maskyr.Infrastructures.Persistence;
using Npgsql;

namespace Game.Maskyr.Infrastructures.Progression;

public sealed class PostgresLoadoutStore(PostgresConnection db,ProgressionPolicy policy):ILoadoutStore
{
    private async Task<T> WithPlayer<T>(Guid playerId,Func<NpgsqlConnection,NpgsqlTransaction,ProgressionSnapshot,Task<T>> action,CancellationToken ct)
    {
        await using var connection=await db.OpenAsync(ct);
        await using var tx=await connection.BeginTransactionAsync(ct);
        var snapshot=await ReadSnapshotWithinAsync(connection,tx,policy,playerId,ct);
        var result=await action(connection,tx,snapshot);
        await tx.CommitAsync(ct);
        return result;
    }

    internal static async Task<ProgressionSnapshot> ReadSnapshotWithinAsync(NpgsqlConnection connection,NpgsqlTransaction tx,
        ProgressionPolicy policy,Guid playerId,CancellationToken ct)
    {
        long totalXp;
        // Serialize with XP settlement, then read the unlocked rows under the same lock.
        await using(var query=new NpgsqlCommand("SELECT total_xp FROM maskyr_players WHERE id=@player FOR UPDATE",connection,tx))
        {
            query.Parameters.AddWithValue("player",playerId);
            totalXp=await query.ExecuteScalarAsync(ct) is long xp?xp:throw new KeyNotFoundException("Unknown player.");
        }
        var snapshot=policy.Evaluate(totalXp);
        var characters=new HashSet<string>(snapshot.UnlockedCharacters,StringComparer.Ordinal);
        var skills=new HashSet<string>(snapshot.UnlockedSkills,StringComparer.Ordinal);
        await using(var query=new NpgsqlCommand("SELECT kind,content_id FROM maskyr_player_unlocks WHERE player_id=@player",connection,tx))
        {
            query.Parameters.AddWithValue("player",playerId);
            await using var reader=await query.ExecuteReaderAsync(ct);
            while(await reader.ReadAsync(ct))
            {
                if(reader.GetString(0)=="Character")characters.Add(reader.GetString(1));
                else if(reader.GetString(0)=="Skill")skills.Add(reader.GetString(1));
            }
        }
        return snapshot with {UnlockedCharacters=characters.ToArray(),UnlockedSkills=skills.ToArray()};
    }

    public Task<LoadoutSelection> GetAsync(Guid playerId,CancellationToken ct)=>WithPlayer(playerId,
        (c,tx,snapshot)=>ReadSelectionWithinAsync(c,tx,policy,playerId,snapshot,ct),ct);

    internal static async Task<LoadoutSelection> ReadSelectionWithinAsync(NpgsqlConnection c,NpgsqlTransaction tx,
        ProgressionPolicy policy,Guid playerId,ProgressionSnapshot snapshot,CancellationToken ct)
    {
        await using var query=new NpgsqlCommand("SELECT character_id,skill_ids FROM maskyr_player_loadouts WHERE player_id=@player",c,tx);
        query.Parameters.AddWithValue("player",playerId);
        await using var reader=await query.ExecuteReaderAsync(ct);
        if(await reader.ReadAsync(ct))
        {
            var choice=new LoadoutSelection(reader.GetString(0),reader.GetFieldValue<string[]>(1));
            if(LoadoutRules.IsAllowed(policy,snapshot,choice))return choice;
        }
        // Catalog retirement invalidates a stored choice; return a safe current starter without a hidden write.
        return LoadoutRules.Default(policy,snapshot);
    }

    public Task<bool> SaveAsync(Guid playerId,LoadoutSelection selection,CancellationToken ct)=>WithPlayer(playerId,async(c,tx,snapshot)=>
    {
        if(!LoadoutRules.IsAllowed(policy,snapshot,selection))return false;
        await using var update=new NpgsqlCommand("""
            INSERT INTO maskyr_player_loadouts(player_id,character_id,skill_ids,policy_version)
            VALUES(@player,@character,@skills,@version)
            ON CONFLICT(player_id) DO UPDATE SET character_id=EXCLUDED.character_id,
                skill_ids=EXCLUDED.skill_ids,policy_version=EXCLUDED.policy_version,updated_at=now()
            """,c,tx);
        update.Parameters.AddWithValue("player",playerId);
        update.Parameters.AddWithValue("character",selection.CharacterId);
        update.Parameters.AddWithValue("skills",selection.Skills);
        update.Parameters.AddWithValue("version",policy.Version);
        await update.ExecuteNonQueryAsync(ct);
        return true;
    },ct);
}

using Game.Maskyr.Business.Progression;
using Game.Maskyr.Domains.Progression;
using Game.Maskyr.Infrastructures.Persistence;
using Npgsql;

namespace Game.Maskyr.Infrastructures.Progression;

// No allocation, ticket issuance or settlement side effects. Pins existing trusted ranked roster only.
public sealed class PostgresRankedLoadoutPinning(PostgresConnection db,ProgressionPolicy policy,TimeProvider clock):IRankedLoadoutPinning
{
    public async Task<IReadOnlyList<RankedLoadout>> PinAsync(Guid matchId,CancellationToken ct)
    {
        if(matchId==Guid.Empty)throw new ArgumentException("Expected match.",nameof(matchId));
        await using var c=await db.OpenAsync(ct);
        await using var tx=await c.BeginTransactionAsync(ct);
        await using(var gate=new NpgsqlCommand("SELECT pg_advisory_xact_lock(128019,3)",c,tx))
            await gate.ExecuteNonQueryAsync(ct);
        var result=await PinWithinAsync(c,tx,policy,matchId,clock.GetUtcNow(),ct);
        await tx.CommitAsync(ct);
        return result;
    }

    internal static async Task<IReadOnlyList<RankedLoadout>> PinWithinAsync(NpgsqlConnection c,NpgsqlTransaction tx,
        ProgressionPolicy policy,Guid matchId,DateTimeOffset now,CancellationToken ct)
    {
        string version;
        DateTimeOffset admissionUntil;
        await using(var lookup=new NpgsqlCommand("""
            SELECT kind,state,mode,policy_version,admission_until FROM maskyr_matches WHERE id=@match FOR UPDATE
            """,c,tx))
        {
            lookup.Parameters.AddWithValue("match",matchId);
            await using var reader=await lookup.ExecuteReaderAsync(ct);
            if(!await reader.ReadAsync(ct)||reader.GetString(0)!="ranked"||reader.GetString(1)!="allocated"||reader.GetString(2)!="deathmatch")
                throw new InvalidOperationException("Unsupported ranked allocation.");
            version=reader.GetString(3);admissionUntil=reader.GetFieldValue<DateTimeOffset>(4);
        }
        var members=new List<(Guid Player,int Slot,bool Admitted)>();
        await using(var lookup=new NpgsqlCommand("""
            SELECT player_id,slot,admitted_at IS NOT NULL FROM maskyr_match_members WHERE match_id=@match ORDER BY player_id
            """,c,tx))
        {
            lookup.Parameters.AddWithValue("match",matchId);
            await using var reader=await lookup.ExecuteReaderAsync(ct);
            while(await reader.ReadAsync(ct))members.Add((reader.GetGuid(0),reader.GetInt32(1),reader.GetBoolean(2)));
        }
        if(members.Count!=4||!members.Select(m=>m.Slot).OrderBy(s=>s).SequenceEqual(new[]{1,2,3,4}))
            throw new InvalidOperationException("Incomplete ranked roster.");
        var existing=new List<RankedLoadout>();
        await using(var query=new NpgsqlCommand("""
            SELECT slot,player_id,policy_version,character_id,skill_ids FROM maskyr_ranked_loadouts WHERE match_id=@match ORDER BY slot
            """,c,tx))
        {
            query.Parameters.AddWithValue("match",matchId);
            await using var reader=await query.ExecuteReaderAsync(ct);
            while(await reader.ReadAsync(ct))existing.Add(new RankedLoadout(reader.GetInt32(0),reader.GetGuid(1),
                reader.GetString(2),reader.GetString(3),Array.AsReadOnly(reader.GetFieldValue<string[]>(4))));
        }
        if(existing.Count>0)
        {
            if(existing.Count!=4||existing.Any(p=>p.PolicyVersion!=version||!members.Any(m=>m.Slot==p.Slot&&m.Player==p.PlayerId)))
                throw new InvalidOperationException("Incomplete or inconsistent historical loadouts.");
            return existing.AsReadOnly();
        }
        if(version!=policy.Version||now>=admissionUntil||members.Any(m=>m.Admitted))
            throw new InvalidOperationException("Ranked loadouts must be pinned before admission with current policy.");
        var pins=new List<RankedLoadout>();
        // Members are in database UUID order, matching ranked settlement lock order.
        foreach(var member in members)
        {
            var snapshot=await PostgresLoadoutStore.ReadSnapshotWithinAsync(c,tx,policy,member.Player,ct);
            var selection=await PostgresLoadoutStore.ReadSelectionWithinAsync(c,tx,policy,member.Player,snapshot,ct);
            await using var insert=new NpgsqlCommand("""
                INSERT INTO maskyr_ranked_loadouts(match_id,player_id,slot,policy_version,character_id,skill_ids)
                VALUES(@match,@player,@slot,@version,@character,@skills)
                """,c,tx);
            insert.Parameters.AddWithValue("match",matchId);insert.Parameters.AddWithValue("player",member.Player);
            insert.Parameters.AddWithValue("slot",member.Slot);insert.Parameters.AddWithValue("version",version);
            insert.Parameters.AddWithValue("character",selection.CharacterId);insert.Parameters.AddWithValue("skills",selection.Skills);
            await insert.ExecuteNonQueryAsync(ct);
            pins.Add(new RankedLoadout(member.Slot,member.Player,version,selection.CharacterId,Array.AsReadOnly(selection.Skills)));
        }
        return pins.OrderBy(p=>p.Slot).ToArray();
    }
}

using Game.Maskyr.Business.Progression;
using Game.Maskyr.Domains.Players;
using Game.Maskyr.Domains.Progression;
using Game.Maskyr.Infrastructures.Persistence;
using Npgsql;

namespace Game.Maskyr.Infrastructures.Progression;

public sealed class PostgresProgressionStore(PostgresConnection database, ProgressionPolicy policy)
    : IProgressionReader, IMatchXpSettlement
{
    public async Task<ProgressionSnapshot?> GetAsync(ExternalIdentity identity, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand("""
            SELECT p.total_xp,
                ARRAY(SELECT u.content_id FROM maskyr_player_unlocks u
                      WHERE u.player_id = p.id AND u.kind = 'Character' ORDER BY u.content_id),
                ARRAY(SELECT u.content_id FROM maskyr_player_unlocks u
                      WHERE u.player_id = p.id AND u.kind = 'Skill' ORDER BY u.content_id)
            FROM maskyr_players p
            JOIN maskyr_external_identities e ON e.player_id = p.id
            WHERE e.issuer = @issuer AND e.subject = @subject
            """, connection);
        command.Parameters.AddWithValue("issuer", identity.Issuer);
        command.Parameters.AddWithValue("subject", identity.Subject);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
            return null;

        var snapshot = policy.Evaluate(reader.GetInt64(0));
        return snapshot with
        {
            UnlockedCharacters = Merge(snapshot.UnlockedCharacters, reader.GetFieldValue<string[]>(1)),
            UnlockedSkills = Merge(snapshot.UnlockedSkills, reader.GetFieldValue<string[]>(2))
        };
    }

    public async Task<XpReceipt> SettleAsync(Guid matchId, Guid playerId, MatchOutcome outcome,
        CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(
            System.Data.IsolationLevel.ReadCommitted, cancellationToken);
        // All managed matches belong to the whole-roster lifecycle. Lock in the
        // same order as allocation/settlement before checking the match identity.
        await using(var gate=new NpgsqlCommand("SELECT pg_advisory_xact_lock(128019,3)",connection,transaction))
            await gate.ExecuteNonQueryAsync(cancellationToken);
        await using(var managed=new NpgsqlCommand("SELECT EXISTS(SELECT 1 FROM maskyr_matches WHERE id=@match)",connection,transaction))
        {
            managed.Parameters.AddWithValue("match",matchId);
            if(await managed.ExecuteScalarAsync(cancellationToken) is true)
                throw new InvalidOperationException("Managed matches require whole-roster settlement.");
        }
        var receipt=await SettleWithinAsync(connection,transaction,matchId,playerId,outcome,cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return receipt;
    }

    internal async Task<XpReceipt> SettleWithinAsync(NpgsqlConnection connection,NpgsqlTransaction transaction,
        Guid matchId,Guid playerId,MatchOutcome outcome,CancellationToken cancellationToken)
    {
        if (matchId == Guid.Empty || playerId == Guid.Empty)
            throw new ArgumentException("Match and player IDs must not be empty.");
        _ = policy.GetReward(outcome);

        // A player row is the serialization boundary for all their settlements.
        // Lock before reading the ledger so concurrent retries and distinct matches are both safe.
        long totalXp;
        await using (var gate = new NpgsqlCommand(
            "SELECT total_xp FROM maskyr_players WHERE id = @player FOR UPDATE", connection, transaction))
        {
            gate.Parameters.AddWithValue("player", playerId);
            var value = await gate.ExecuteScalarAsync(cancellationToken);
            totalXp = value is long xp ? xp : throw new KeyNotFoundException("Player does not exist.");
        }

        XpReceipt? existing = null;
        await using (var lookup = new NpgsqlCommand("""
            SELECT outcome, policy_version, awarded_xp, total_xp_after
            FROM maskyr_xp_ledger WHERE match_id = @match AND player_id = @player
            """, connection, transaction))
        {
            AddKey(lookup, matchId, playerId);
            await using var reader = await lookup.ExecuteReaderAsync(cancellationToken);
            if (await reader.ReadAsync(cancellationToken))
                existing = new XpReceipt(matchId, playerId,
                    Enum.Parse<MatchOutcome>(reader.GetString(0)), reader.GetString(1),
                    reader.GetInt32(2), reader.GetInt64(3));
        }

        if (existing is not null)
        {
            if (existing.Outcome != outcome)
                throw new InvalidOperationException("The match result conflicts with an existing settlement.");

            return existing;
        }

        var change = policy.Award(totalXp, outcome);
        var receipt = new XpReceipt(matchId, playerId, outcome, policy.Version,
            change.AwardedXp, change.After.TotalXp);

        await using (var update = new NpgsqlCommand(
            "UPDATE maskyr_players SET total_xp = @xp WHERE id = @player", connection, transaction))
        {
            update.Parameters.AddWithValue("xp", receipt.TotalXpAfter);
            update.Parameters.AddWithValue("player", playerId);
            await update.ExecuteNonQueryAsync(cancellationToken);
        }

        await using (var insert = new NpgsqlCommand("""
            INSERT INTO maskyr_xp_ledger(match_id, player_id, outcome, policy_version, awarded_xp, total_xp_after)
            VALUES (@match, @player, @outcome, @version, @award, @total)
            """, connection, transaction))
        {
            AddKey(insert, matchId, playerId);
            insert.Parameters.AddWithValue("outcome", outcome.ToString());
            insert.Parameters.AddWithValue("version", receipt.PolicyVersion);
            insert.Parameters.AddWithValue("award", receipt.AwardedXp);
            insert.Parameters.AddWithValue("total", receipt.TotalXpAfter);
            await insert.ExecuteNonQueryAsync(cancellationToken);
        }

        await SaveUnlocksAsync(connection, transaction, playerId, UnlockKind.Character,
            change.After.UnlockedCharacters, receipt.PolicyVersion, cancellationToken);
        await SaveUnlocksAsync(connection, transaction, playerId, UnlockKind.Skill,
            change.After.UnlockedSkills, receipt.PolicyVersion, cancellationToken);

        return receipt;
    }

    private static IReadOnlyList<string> Merge(IReadOnlyList<string> current, string[] earned) =>
        Array.AsReadOnly(current.Concat(earned).Distinct(StringComparer.Ordinal).ToArray());

    private static void AddKey(NpgsqlCommand command, Guid match, Guid player)
    {
        command.Parameters.AddWithValue("match", match);
        command.Parameters.AddWithValue("player", player);
    }

    private static async Task SaveUnlocksAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        Guid playerId, UnlockKind kind, IReadOnlyList<string> ids, string version, CancellationToken cancellationToken)
    {
        if (ids.Count == 0)
            return;

        await using var command = new NpgsqlCommand("""
            INSERT INTO maskyr_player_unlocks(player_id, kind, content_id, policy_version)
            SELECT @player, @kind, item, @version FROM unnest(@ids) AS items(item)
            ON CONFLICT (player_id, kind, content_id) DO NOTHING
            """, connection, transaction);
        command.Parameters.AddWithValue("player", playerId);
        command.Parameters.AddWithValue("kind", kind.ToString());
        command.Parameters.AddWithValue("ids", ids.ToArray());
        command.Parameters.AddWithValue("version", version);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}

using Game.Maskyr.Business.Players;
using Game.Maskyr.Domains.Players;
using Game.Maskyr.Infrastructures.Persistence;
using Npgsql;

namespace Game.Maskyr.Infrastructures.Players;

public sealed class PostgresPlayerStore(PostgresConnection database) : IPlayerStore
{
    public async Task<PlayerProfile> FindOrCreateAsync(ExternalIdentity identity, CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, cancellationToken);

        // Serialize first sign-ins for the same exact issuer/subject across API instances.
        // Hash collisions can only serialize unrelated identities; the primary key remains authoritative.
        await using (var gate = new NpgsqlCommand(
            "SELECT pg_advisory_xact_lock(hashtextextended(@key, 0))", connection, transaction))
        {
            gate.Parameters.AddWithValue("key", $"{identity.Issuer.Length}:{identity.Issuer}{identity.Subject}");
            await gate.ExecuteNonQueryAsync(cancellationToken);
        }

        PlayerProfile? existing = null;
        await using (var lookup = new NpgsqlCommand("""
            SELECT p.id, p.created_at
            FROM maskyr_players p
            JOIN maskyr_external_identities e ON e.player_id = p.id
            WHERE e.issuer = @issuer AND e.subject = @subject
            """, connection, transaction))
        {
            AddIdentity(lookup, identity);
            await using var reader = await lookup.ExecuteReaderAsync(cancellationToken);
            if (await reader.ReadAsync(cancellationToken))
                existing = new PlayerProfile(reader.GetGuid(0), reader.GetFieldValue<DateTimeOffset>(1));
        }

        if (existing is not null)
        {
            await transaction.CommitAsync(cancellationToken);
            return existing;
        }

        var id = Guid.NewGuid();
        DateTimeOffset createdAt;
        await using (var insert = new NpgsqlCommand(
            "INSERT INTO maskyr_players(id) VALUES (@id) RETURNING created_at", connection, transaction))
        {
            insert.Parameters.AddWithValue("id", id);
            await using var reader = await insert.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
                throw new InvalidOperationException("Player insert returned no row.");
            createdAt = reader.GetFieldValue<DateTimeOffset>(0);
        }

        await using (var link = new NpgsqlCommand(
            "INSERT INTO maskyr_external_identities(issuer, subject, player_id) VALUES (@issuer, @subject, @id)",
            connection, transaction))
        {
            AddIdentity(link, identity);
            link.Parameters.AddWithValue("id", id);
            await link.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new PlayerProfile(id, createdAt);
    }

    private static void AddIdentity(NpgsqlCommand command, ExternalIdentity identity)
    {
        command.Parameters.AddWithValue("issuer", identity.Issuer);
        command.Parameters.AddWithValue("subject", identity.Subject);
    }
}

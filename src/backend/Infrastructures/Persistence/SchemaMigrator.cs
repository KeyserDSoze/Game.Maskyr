using Npgsql;

namespace Game.Maskyr.Infrastructures.Persistence;

public sealed class SchemaMigrator(PostgresConnection database)
{
    private static readonly (int Version, string Sql)[] Migrations =
    [
        (1, """
            CREATE TABLE maskyr_players (
                id uuid PRIMARY KEY,
                created_at timestamptz NOT NULL DEFAULT now()
            );
            CREATE TABLE maskyr_external_identities (
                issuer varchar(512) COLLATE "C" NOT NULL,
                subject varchar(255) COLLATE "C" NOT NULL,
                player_id uuid NOT NULL REFERENCES maskyr_players(id) ON DELETE CASCADE,
                PRIMARY KEY (issuer, subject)
            );
            CREATE INDEX maskyr_external_identities_player_idx ON maskyr_external_identities(player_id);
            """),
        (2, """
            ALTER TABLE maskyr_players ADD COLUMN total_xp bigint NOT NULL DEFAULT 0 CHECK (total_xp >= 0);
            CREATE TABLE maskyr_xp_ledger (
                match_id uuid NOT NULL,
                player_id uuid NOT NULL REFERENCES maskyr_players(id),
                outcome text NOT NULL CHECK (outcome IN ('Victory', 'Defeat')),
                policy_version text NOT NULL CHECK (length(policy_version) > 0),
                awarded_xp integer NOT NULL CHECK (awarded_xp > 0),
                total_xp_after bigint NOT NULL CHECK (total_xp_after >= awarded_xp),
                awarded_at timestamptz NOT NULL DEFAULT now(),
                PRIMARY KEY (match_id, player_id)
            );
            CREATE INDEX maskyr_xp_ledger_player_idx ON maskyr_xp_ledger(player_id);
            CREATE TABLE maskyr_player_unlocks (
                player_id uuid NOT NULL REFERENCES maskyr_players(id),
                kind text NOT NULL CHECK (kind IN ('Character', 'Skill')),
                content_id text COLLATE "C" NOT NULL CHECK (length(content_id) > 0),
                policy_version text NOT NULL CHECK (length(policy_version) > 0),
                earned_at timestamptz NOT NULL DEFAULT now(),
                PRIMARY KEY (player_id, kind, content_id)
            );
            """)
    ];

    public async Task MigrateAsync(CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        // Separate two-int advisory lock namespace from player identity locks.
        await ExecuteAsync(connection, transaction, "SELECT pg_advisory_xact_lock(128019, 1)", cancellationToken);
        await ExecuteAsync(connection, transaction, """
            CREATE TABLE IF NOT EXISTS maskyr_schema_migrations (
                version integer PRIMARY KEY,
                applied_at timestamptz NOT NULL DEFAULT now()
            )
            """, cancellationToken);

        foreach (var migration in Migrations)
        {
            await using var check = new NpgsqlCommand(
                "SELECT EXISTS(SELECT 1 FROM maskyr_schema_migrations WHERE version = @version)", connection, transaction);
            check.Parameters.AddWithValue("version", migration.Version);
            if (await check.ExecuteScalarAsync(cancellationToken) is true)
                continue;

            await ExecuteAsync(connection, transaction, migration.Sql, cancellationToken);
            await using var record = new NpgsqlCommand(
                "INSERT INTO maskyr_schema_migrations(version) VALUES (@version)", connection, transaction);
            record.Parameters.AddWithValue("version", migration.Version);
            await record.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task ExecuteAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, string sql,
        CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}

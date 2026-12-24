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
            """),
        (3, """
            CREATE TABLE maskyr_match_queue (
                player_id uuid PRIMARY KEY REFERENCES maskyr_players(id),
                joined_at timestamptz NOT NULL,
                expires_at timestamptz NOT NULL CHECK(expires_at>joined_at)
            );
            CREATE INDEX maskyr_match_queue_order_idx ON maskyr_match_queue(joined_at,player_id);
            CREATE TABLE maskyr_matches (
                id uuid PRIMARY KEY,
                mode text NOT NULL,
                policy_version text NOT NULL,
                created_at timestamptz NOT NULL,
                admission_until timestamptz NOT NULL,
                expires_at timestamptz NOT NULL,
                CHECK(created_at<admission_until AND admission_until<expires_at)
            );
            CREATE TABLE maskyr_match_members (
                match_id uuid NOT NULL REFERENCES maskyr_matches(id),
                player_id uuid NOT NULL REFERENCES maskyr_players(id),
                slot integer NOT NULL CHECK(slot BETWEEN 1 AND 4),
                ticket_hash bytea UNIQUE,
                ticket_until timestamptz,
                admitted_at timestamptz,
                PRIMARY KEY(match_id,player_id),
                UNIQUE(match_id,slot),
                CHECK((ticket_hash IS NULL)=(ticket_until IS NULL)),
                CHECK(ticket_hash IS NULL OR octet_length(ticket_hash)=32)
            );
            CREATE INDEX maskyr_match_members_player_idx ON maskyr_match_members(player_id);
            """),
        (4, """
            ALTER TABLE maskyr_matches
                ADD COLUMN kind text NOT NULL DEFAULT 'practice' CHECK(kind IN ('practice','ranked')),
                ADD COLUMN state text NOT NULL DEFAULT 'allocated' CHECK(state IN ('allocated','completed','aborted')),
                ADD COLUMN closed_at timestamptz,
                ADD CHECK((state='allocated')=(closed_at IS NULL));
            CREATE TABLE maskyr_ranked_results (
                match_id uuid NOT NULL,
                player_id uuid NOT NULL,
                slot integer NOT NULL CHECK(slot BETWEEN 1 AND 4),
                score integer NOT NULL CHECK(score BETWEEN -48000 AND 72000),
                outcome text NOT NULL CHECK(outcome IN ('Victory','Defeat','Draw')),
                awarded_xp integer NOT NULL CHECK(awarded_xp>=0),
                total_xp_after bigint,
                PRIMARY KEY(match_id,player_id),
                UNIQUE(match_id,slot),
                FOREIGN KEY(match_id,player_id) REFERENCES maskyr_match_members(match_id,player_id),
                CHECK((outcome='Draw' AND awarded_xp=0 AND total_xp_after IS NULL) OR
                    (outcome<>'Draw' AND awarded_xp>0 AND total_xp_after>=awarded_xp))
            );
            """),
        (5, """
            ALTER TABLE maskyr_match_members ADD CONSTRAINT maskyr_match_members_slot_identity_unique
                UNIQUE(match_id,player_id,slot);
            ALTER TABLE maskyr_ranked_results ADD CONSTRAINT maskyr_ranked_results_exact_roster_fk
                FOREIGN KEY(match_id,player_id,slot) REFERENCES maskyr_match_members(match_id,player_id,slot);
            ALTER TABLE maskyr_ranked_results ADD CONSTRAINT maskyr_ranked_results_total_required
                CHECK((outcome='Draw')=(total_xp_after IS NULL));
            """),
        (6, """
            CREATE TABLE maskyr_player_loadouts (
                player_id uuid PRIMARY KEY REFERENCES maskyr_players(id) ON DELETE CASCADE,
                character_id text COLLATE "C" NOT NULL CHECK(length(character_id) BETWEEN 1 AND 128),
                skill_ids text[] NOT NULL CHECK(cardinality(skill_ids) BETWEEN 1 AND 2),
                policy_version text NOT NULL CHECK(length(policy_version)>0),
                updated_at timestamptz NOT NULL DEFAULT now(),
                CHECK(array_position(skill_ids,NULL) IS NULL),
                CHECK(cardinality(skill_ids)=1 OR skill_ids[1]<>skill_ids[2])
            );
            """),
        (7, """
            ALTER TABLE maskyr_match_queue ADD COLUMN mode text NOT NULL DEFAULT 'deathmatch'
                CHECK(mode IN ('deathmatch','wanted','assassinate'));
            CREATE INDEX maskyr_match_queue_mode_order_idx ON maskyr_match_queue(mode,joined_at,player_id);
            """),
        (8, """
            CREATE TABLE maskyr_practice_results (
                match_id uuid NOT NULL,
                player_id uuid NOT NULL,
                slot integer NOT NULL CHECK(slot BETWEEN 1 AND 4),
                score integer NOT NULL CHECK(score BETWEEN -48000 AND 72000),
                outcome text NOT NULL CHECK(outcome IN ('Victory','Defeat','Draw')),
                PRIMARY KEY(match_id,player_id),
                UNIQUE(match_id,slot),
                FOREIGN KEY(match_id,player_id,slot) REFERENCES maskyr_match_members(match_id,player_id,slot)
            );
            """),
        (9, """
            CREATE TABLE maskyr_ranked_loadouts (
                match_id uuid NOT NULL,
                player_id uuid NOT NULL,
                slot integer NOT NULL CHECK(slot BETWEEN 1 AND 4),
                policy_version text NOT NULL CHECK(length(policy_version)>0),
                character_id text COLLATE "C" NOT NULL CHECK(length(character_id) BETWEEN 1 AND 128),
                skill_ids text[] NOT NULL CHECK(cardinality(skill_ids) BETWEEN 1 AND 2),
                PRIMARY KEY(match_id,player_id),
                UNIQUE(match_id,slot),
                FOREIGN KEY(match_id,player_id,slot) REFERENCES maskyr_match_members(match_id,player_id,slot),
                CHECK(array_position(skill_ids,NULL) IS NULL),
                CHECK(cardinality(skill_ids)=1 OR skill_ids[1]<>skill_ids[2])
            );
            """),
        (10, """
            ALTER TABLE maskyr_match_queue DROP CONSTRAINT maskyr_match_queue_mode_check;
            ALTER TABLE maskyr_match_queue ADD CONSTRAINT maskyr_match_queue_mode_check
                CHECK(mode IN ('deathmatch','wanted','assassinate','manhunt'));
            """),
        (11, """
            CREATE TABLE maskyr_practice_lobbies (
                id uuid PRIMARY KEY,
                owner_id uuid NOT NULL UNIQUE REFERENCES maskyr_players(id),
                mode text NOT NULL CHECK(mode IN ('deathmatch','wanted','assassinate','manhunt')),
                invite_hash bytea NOT NULL UNIQUE CHECK(octet_length(invite_hash)=32),
                created_at timestamptz NOT NULL,
                expires_at timestamptz NOT NULL CHECK(expires_at>created_at)
            );
            CREATE INDEX maskyr_practice_lobbies_expiry_idx ON maskyr_practice_lobbies(expires_at);
            CREATE TABLE maskyr_practice_lobby_members (
                player_id uuid PRIMARY KEY REFERENCES maskyr_players(id),
                lobby_id uuid NOT NULL REFERENCES maskyr_practice_lobbies(id) ON DELETE CASCADE,
                joined_at timestamptz NOT NULL
            );
            CREATE INDEX maskyr_practice_lobby_members_lobby_idx ON maskyr_practice_lobby_members(lobby_id);
            """),
        (12, """
            CREATE TABLE maskyr_ranked_runs (
                match_id uuid PRIMARY KEY REFERENCES maskyr_matches(id),
                token_hash bytea NOT NULL UNIQUE CHECK(octet_length(token_hash)=32),
                issued_at timestamptz NOT NULL,
                expires_at timestamptz NOT NULL CHECK(expires_at>issued_at),
                started_at timestamptz CHECK(started_at>=issued_at AND started_at<expires_at),
                revoked_at timestamptz CHECK(revoked_at>=issued_at)
            );
            """),
        (13, """
            CREATE TABLE maskyr_ranked_seasons (
                season_key text COLLATE "C" PRIMARY KEY CHECK(season_key ~ '^[a-z][a-z0-9-]{0,63}$'),
                starts_at timestamptz NOT NULL,
                ends_at timestamptz NOT NULL CHECK(ends_at>starts_at AND ends_at-starts_at<=interval '180 days'),
                EXCLUDE USING gist(tstzrange(starts_at,ends_at,'[)') WITH &&)
            );
            ALTER TABLE maskyr_ranked_runs ADD COLUMN season_key text REFERENCES maskyr_ranked_seasons(season_key);
            CREATE INDEX maskyr_ranked_runs_season_idx ON maskyr_ranked_runs(season_key) WHERE season_key IS NOT NULL;
            """),
        (14, """
            CREATE INDEX maskyr_ranked_runs_issued_idx ON maskyr_ranked_runs(issued_at,match_id);
            """),
        (15, """
            CREATE TABLE maskyr_ranked_queue (
                player_id uuid PRIMARY KEY REFERENCES maskyr_players(id) ON DELETE CASCADE,
                joined_at timestamptz NOT NULL,
                expires_at timestamptz NOT NULL CHECK(expires_at>joined_at)
            );
            CREATE INDEX maskyr_ranked_queue_order_idx ON maskyr_ranked_queue(joined_at,player_id);
            CREATE INDEX maskyr_ranked_queue_expiry_idx ON maskyr_ranked_queue(expires_at);
            """),
        (16, """
            ALTER TABLE maskyr_ranked_runs ADD COLUMN queue_origin boolean NOT NULL DEFAULT false,
                ADD COLUMN ready_at timestamptz;
            ALTER TABLE maskyr_ranked_runs ADD CONSTRAINT maskyr_ranked_runs_ready_scope
                CHECK(ready_at IS NULL OR (queue_origin AND ready_at>=issued_at AND ready_at<expires_at));
            """),
        (17, """
            ALTER TABLE maskyr_ranked_runs ADD COLUMN rating_version text CHECK(rating_version='elo-v1');
            CREATE TABLE maskyr_ranked_ratings (
                player_id uuid NOT NULL REFERENCES maskyr_players(id),
                policy_version text NOT NULL CHECK(policy_version='elo-v1'),
                rating integer NOT NULL CHECK(rating BETWEEN 100 AND 3000),
                played bigint NOT NULL CHECK(played>0),
                PRIMARY KEY(player_id,policy_version)
            );
            CREATE TABLE maskyr_ranked_rating_changes (
                match_id uuid NOT NULL,
                player_id uuid NOT NULL,
                policy_version text NOT NULL CHECK(policy_version='elo-v1'),
                rating_before integer NOT NULL CHECK(rating_before BETWEEN 100 AND 3000),
                rating_after integer NOT NULL CHECK(rating_after BETWEEN 100 AND 3000),
                played_after bigint NOT NULL CHECK(played_after>0),
                PRIMARY KEY(match_id,player_id),
                UNIQUE(player_id,policy_version,played_after),
                FOREIGN KEY(match_id,player_id) REFERENCES maskyr_ranked_results(match_id,player_id),
                CHECK(abs(rating_after-rating_before)<=32),
                CHECK(played_after<>1 OR rating_before=1000)
            );
            """),
        (18, """
            ALTER TABLE maskyr_match_members
                ADD COLUMN ranked_resume_until timestamptz,
                ADD COLUMN ranked_resume_used boolean NOT NULL DEFAULT false,
                ADD COLUMN ranked_resume_hash bytea UNIQUE,
                ADD COLUMN ranked_resume_ticket_until timestamptz,
                ADD CHECK((ranked_resume_hash IS NULL)=(ranked_resume_ticket_until IS NULL)),
                ADD CHECK(ranked_resume_hash IS NULL OR octet_length(ranked_resume_hash)=32),
                ADD CHECK(ranked_resume_ticket_until IS NULL OR
                    (ranked_resume_until IS NOT NULL AND ranked_resume_ticket_until<=ranked_resume_until)),
                ADD CHECK(NOT ranked_resume_used OR (ranked_resume_until IS NULL AND ranked_resume_hash IS NULL));
            """),
        (19, """
            CREATE TABLE maskyr_accounts (
                id uuid PRIMARY KEY,
                user_name varchar(20) NOT NULL,
                name_key varchar(20) COLLATE "C" NOT NULL UNIQUE,
                password_hash varchar(256) NOT NULL,
                failures integer NOT NULL DEFAULT 0 CHECK (failures >= 0),
                locked_until timestamptz,
                created_at timestamptz NOT NULL DEFAULT now()
            );
            CREATE TABLE maskyr_account_sessions (
                token_hash bytea PRIMARY KEY CHECK (octet_length(token_hash) = 32),
                account_id uuid NOT NULL REFERENCES maskyr_accounts(id) ON DELETE CASCADE,
                expires_at timestamptz NOT NULL
            );
            CREATE INDEX maskyr_account_sessions_account_idx ON maskyr_account_sessions(account_id);
            """),
        (20, """
            CREATE TABLE maskyr_training_grants (
                token_hash bytea PRIMARY KEY CHECK (octet_length(token_hash) = 32),
                player_id uuid NOT NULL REFERENCES maskyr_players(id) ON DELETE CASCADE,
                expires_at timestamptz NOT NULL
            );
            CREATE INDEX maskyr_training_grants_player_idx ON maskyr_training_grants(player_id);
            CREATE TABLE maskyr_training_matches (
                match_id uuid PRIMARY KEY,
                player_id uuid NOT NULL REFERENCES maskyr_players(id) ON DELETE CASCADE,
                mode text NOT NULL CHECK (mode IN ('deathmatch', 'contract')),
                difficulty text NOT NULL CHECK (difficulty IN ('beginner', 'standard', 'expert')),
                character_id text COLLATE "C" NOT NULL,
                score integer NOT NULL CHECK (score BETWEEN -48000 AND 72000),
                placement smallint NOT NULL CHECK (placement BETWEEN 1 AND 4),
                outcome text NOT NULL CHECK (outcome IN ('Victory', 'Defeat', 'Draw')),
                targets integer NOT NULL CHECK (targets >= 0),
                mistakes integer NOT NULL CHECK (mistakes >= 0),
                falls integer NOT NULL CHECK (falls >= 0),
                completed_at timestamptz NOT NULL
            );
            CREATE INDEX maskyr_training_matches_player_idx ON maskyr_training_matches(player_id, completed_at DESC);
            """),
        (21, """
            ALTER TABLE maskyr_training_matches DROP CONSTRAINT maskyr_training_matches_mode_check;
            ALTER TABLE maskyr_training_matches ADD CONSTRAINT maskyr_training_matches_mode_check
                CHECK (mode IN ('deathmatch', 'wanted', 'assassinate', 'manhunt', 'contract'));
            ALTER TABLE maskyr_training_matches DROP CONSTRAINT maskyr_training_matches_pkey;
            ALTER TABLE maskyr_training_matches ADD PRIMARY KEY (match_id, player_id);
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

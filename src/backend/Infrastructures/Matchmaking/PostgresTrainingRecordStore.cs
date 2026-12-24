using Game.Maskyr.Business.Matchmaking;
using Game.Maskyr.Domains.Matchmaking;
using Game.Maskyr.Infrastructures.Persistence;
using Npgsql;

namespace Game.Maskyr.Infrastructures.Matchmaking;

public sealed class PostgresTrainingRecordStore(PostgresConnection db) : ITrainingRecordStore
{
    public async Task AddGrantAsync(byte[] tokenHash, Guid playerId, DateTimeOffset expiresAt, DateTimeOffset now,
        CancellationToken ct)
    {
        await using var connection = await db.OpenAsync(ct);
        await using var command = new NpgsqlCommand("""
            DELETE FROM maskyr_training_grants WHERE player_id = @player AND expires_at <= @now;
            INSERT INTO maskyr_training_grants(token_hash, player_id, expires_at) VALUES (@hash, @player, @expires)
            """, connection);
        command.Parameters.AddWithValue("hash", tokenHash);
        command.Parameters.AddWithValue("player", playerId);
        command.Parameters.AddWithValue("expires", expiresAt);
        command.Parameters.AddWithValue("now", now);
        await command.ExecuteNonQueryAsync(ct);
    }

    public async Task<TrainingRecordOutcome> RecordAsync(byte[] grantHash, TrainingMatch match, DateTimeOffset now,
        CancellationToken ct)
    {
        await using var connection = await db.OpenAsync(ct);
        Guid player;
        await using (var find = new NpgsqlCommand(
            "SELECT player_id FROM maskyr_training_grants WHERE token_hash = @hash AND expires_at > @now", connection))
        {
            find.Parameters.AddWithValue("hash", grantHash);
            find.Parameters.AddWithValue("now", now);
            if (await find.ExecuteScalarAsync(ct) is not Guid found) return TrainingRecordOutcome.UnknownGrant;
            player = found;
        }
        // Friends share a match, so each keeps a row; the match itself has one mode and difficulty.
        await using var insert = new NpgsqlCommand("""
            INSERT INTO maskyr_training_matches(match_id, player_id, mode, difficulty, character_id, score, placement,
                outcome, targets, mistakes, falls, completed_at)
            SELECT @match, @player, @mode, @difficulty, @character, @score, @placement,
                @outcome, @targets, @mistakes, @falls, @now
            WHERE NOT EXISTS (SELECT 1 FROM maskyr_training_matches
                WHERE match_id = @match AND (mode <> @mode OR difficulty <> @difficulty))
            ON CONFLICT (match_id, player_id) DO NOTHING
            """, connection);
        Add(insert, player, match);
        insert.Parameters.AddWithValue("now", now);
        if (await insert.ExecuteNonQueryAsync(ct) == 1) return TrainingRecordOutcome.Recorded;
        // A repeated report is fine only when it says exactly the same thing.
        await using var same = new NpgsqlCommand("""
            SELECT EXISTS(SELECT 1 FROM maskyr_training_matches WHERE match_id = @match AND player_id = @player
                AND mode = @mode AND difficulty = @difficulty AND character_id = @character AND score = @score
                AND placement = @placement AND outcome = @outcome AND targets = @targets AND mistakes = @mistakes
                AND falls = @falls)
            """, connection);
        Add(same, player, match);
        return await same.ExecuteScalarAsync(ct) is true ? TrainingRecordOutcome.Recorded : TrainingRecordOutcome.Conflict;
    }

    public async Task RevokeGrantsAsync(Guid playerId, CancellationToken ct)
    {
        await using var connection = await db.OpenAsync(ct);
        await using var command = new NpgsqlCommand("DELETE FROM maskyr_training_grants WHERE player_id = @player", connection);
        command.Parameters.AddWithValue("player", playerId);
        await command.ExecuteNonQueryAsync(ct);
    }

    private static void Add(NpgsqlCommand command, Guid player, TrainingMatch match)
    {
        command.Parameters.AddWithValue("match", match.MatchId);
        command.Parameters.AddWithValue("player", player);
        command.Parameters.AddWithValue("mode", match.Mode);
        command.Parameters.AddWithValue("difficulty", match.Difficulty);
        command.Parameters.AddWithValue("character", match.Character);
        command.Parameters.AddWithValue("score", match.Score);
        command.Parameters.AddWithValue("placement", (short)match.Placement);
        command.Parameters.AddWithValue("outcome", match.Outcome);
        command.Parameters.AddWithValue("targets", match.Targets);
        command.Parameters.AddWithValue("mistakes", match.Mistakes);
        command.Parameters.AddWithValue("falls", match.Falls);
    }
}

using Game.Maskyr.Business.Players;
using Game.Maskyr.Infrastructures.Persistence;
using Npgsql;

namespace Game.Maskyr.Infrastructures.Players;

public sealed class PostgresAccountStore(PostgresConnection database) : IAccountStore
{
    public async Task<bool> CreateAsync(Guid id, string userName, string key, string passwordHash, CancellationToken ct)
    {
        await using var connection = await database.OpenAsync(ct);
        await using var command = new NpgsqlCommand("""
            INSERT INTO maskyr_accounts(id, user_name, name_key, password_hash)
            VALUES (@id, @name, @key, @hash) ON CONFLICT (name_key) DO NOTHING
            """, connection);
        command.Parameters.AddWithValue("id", id);
        command.Parameters.AddWithValue("name", userName);
        command.Parameters.AddWithValue("key", key);
        command.Parameters.AddWithValue("hash", passwordHash);
        return await command.ExecuteNonQueryAsync(ct) == 1;
    }

    public async Task<LocalAccount?> FindAsync(string key, CancellationToken ct)
    {
        await using var connection = await database.OpenAsync(ct);
        await using var command = new NpgsqlCommand(
            "SELECT id, user_name, password_hash, locked_until FROM maskyr_accounts WHERE name_key = @key", connection);
        command.Parameters.AddWithValue("key", key);
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct)
            ? new LocalAccount(reader.GetGuid(0), reader.GetString(1), reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetFieldValue<DateTimeOffset>(3))
            : null;
    }

    public Task RecordFailureAsync(Guid accountId, int maximum, DateTimeOffset lockedUntil, CancellationToken ct) =>
        ExecuteAsync("""
            UPDATE maskyr_accounts SET
                failures = CASE WHEN failures + 1 >= @maximum THEN 0 ELSE failures + 1 END,
                locked_until = CASE WHEN failures + 1 >= @maximum THEN @until ELSE locked_until END
            WHERE id = @id
            """, ct, ("id", accountId), ("maximum", maximum), ("until", lockedUntil));

    public Task ClearFailuresAsync(Guid accountId, CancellationToken ct) =>
        ExecuteAsync("UPDATE maskyr_accounts SET failures = 0, locked_until = NULL WHERE id = @id", ct, ("id", accountId));

    public Task AddSessionAsync(byte[] tokenHash, Guid accountId, DateTimeOffset expiresAt, DateTimeOffset now,
        CancellationToken ct) =>
        ExecuteAsync("""
            DELETE FROM maskyr_account_sessions WHERE account_id = @account AND expires_at <= @now;
            INSERT INTO maskyr_account_sessions(token_hash, account_id, expires_at) VALUES (@hash, @account, @expires)
            """, ct, ("hash", tokenHash), ("account", accountId), ("expires", expiresAt), ("now", now));

    public async Task<AccountSession?> FindSessionAsync(byte[] tokenHash, DateTimeOffset now, CancellationToken ct)
    {
        await using var connection = await database.OpenAsync(ct);
        await using var command = new NpgsqlCommand("""
            SELECT a.id, a.user_name FROM maskyr_account_sessions s
            JOIN maskyr_accounts a ON a.id = s.account_id
            WHERE s.token_hash = @hash AND s.expires_at > @now
            """, connection);
        command.Parameters.AddWithValue("hash", tokenHash);
        command.Parameters.AddWithValue("now", now);
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? new AccountSession(reader.GetGuid(0), reader.GetString(1)) : null;
    }

    public Task RemoveSessionAsync(byte[] tokenHash, CancellationToken ct) =>
        ExecuteAsync("DELETE FROM maskyr_account_sessions WHERE token_hash = @hash", ct, ("hash", tokenHash));

    private async Task ExecuteAsync(string sql, CancellationToken ct, params (string Name, object Value)[] values)
    {
        await using var connection = await database.OpenAsync(ct);
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in values) command.Parameters.AddWithValue(name, value);
        await command.ExecuteNonQueryAsync(ct);
    }
}

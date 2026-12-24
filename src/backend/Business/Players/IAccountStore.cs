namespace Game.Maskyr.Business.Players;

public sealed record LocalAccount(Guid Id, string UserName, string PasswordHash, DateTimeOffset? LockedUntil);

public sealed record AccountSession(Guid AccountId, string UserName);

public interface IAccountStore
{
    // False when the name is already taken.
    Task<bool> CreateAsync(Guid id, string userName, string key, string passwordHash, CancellationToken ct);
    Task<LocalAccount?> FindAsync(string key, CancellationToken ct);
    Task RecordFailureAsync(Guid accountId, int maximum, DateTimeOffset lockedUntil, CancellationToken ct);
    Task ClearFailuresAsync(Guid accountId, CancellationToken ct);
    Task AddSessionAsync(byte[] tokenHash, Guid accountId, DateTimeOffset expiresAt, DateTimeOffset now, CancellationToken ct);
    Task<AccountSession?> FindSessionAsync(byte[] tokenHash, DateTimeOffset now, CancellationToken ct);
    Task RemoveSessionAsync(byte[] tokenHash, CancellationToken ct);
}

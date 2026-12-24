using System.Security.Cryptography;
using System.Text;
using Game.Maskyr.Domains.Matchmaking;

namespace Game.Maskyr.Business.Matchmaking;

public enum TrainingRecordOutcome { Recorded, Invalid, UnknownGrant, Conflict }

public sealed record TrainingGrant(string Grant, DateTimeOffset ExpiresAt);

public interface ITrainingRecordStore
{
    Task AddGrantAsync(byte[] tokenHash, Guid playerId, DateTimeOffset expiresAt, DateTimeOffset now, CancellationToken ct);
    Task<TrainingRecordOutcome> RecordAsync(byte[] grantHash, TrainingMatch match, DateTimeOffset now, CancellationToken ct);
    Task RevokeGrantsAsync(Guid playerId, CancellationToken ct);
}

// A grant only names the player whose statistics a training match belongs to. It is handed to the
// training server with the session request; reporting also needs the machine key.
public sealed class TrainingRecords(ITrainingRecordStore store, TimeProvider clock)
{
    private static readonly TimeSpan GrantLifetime = TimeSpan.FromHours(12);

    public async Task<TrainingGrant> IssueAsync(Guid playerId, CancellationToken ct)
    {
        var grant = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        var now = clock.GetUtcNow();
        await store.AddGrantAsync(Digest(grant), playerId, now + GrantLifetime, now, ct);
        return new TrainingGrant(grant, now + GrantLifetime);
    }

    public Task<TrainingRecordOutcome> RecordAsync(string? grant, TrainingMatch match, CancellationToken ct) =>
        grant is { Length: 64 } && grant.All(char.IsAsciiHexDigitLower) && match.IsValid
            ? store.RecordAsync(Digest(grant), match, clock.GetUtcNow(), ct)
            : Task.FromResult(TrainingRecordOutcome.Invalid);

    public Task RevokeAsync(Guid playerId, CancellationToken ct) => store.RevokeGrantsAsync(playerId, ct);

    private static byte[] Digest(string grant) => SHA256.HashData(Encoding.ASCII.GetBytes(grant));
}

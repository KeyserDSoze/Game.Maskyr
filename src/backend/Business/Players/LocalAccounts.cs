using System.Security.Cryptography;
using System.Text;
using Game.Maskyr.Domains.Players;

namespace Game.Maskyr.Business.Players;

public enum AccountOutcome { SignedIn, InvalidUserName, WeakPassword, NameTaken, InvalidCredentials, Locked }

public sealed record AccountResult(AccountOutcome Outcome, string? UserName = null, string? Token = null,
    DateTimeOffset? ExpiresAt = null);

public sealed class LocalAccounts(IAccountStore store, IPlayerStore players, TimeProvider clock)
{
    // Local accounts are one more exact issuer for the player store; no OIDC authority can own this name.
    public const string Issuer = "https://local-accounts.maskyr.invalid";
    public const string TokenPrefix = "mk1_";
    private const string TestAccount = "user1";
    // Verified for unknown names so that they take as long as a wrong password.
    private static readonly Lazy<string> Decoy = new(() => PasswordHash.Create(Guid.NewGuid().ToString("N")));

    public async Task<AccountResult> RegisterAsync(string? userName, string? password, CancellationToken ct)
    {
        if (!LocalAccountRules.TryNormalize(userName, out var key)) return new(AccountOutcome.InvalidUserName);
        if (!LocalAccountRules.AcceptsPassword(password)) return new(AccountOutcome.WeakPassword);
        var id = Guid.NewGuid();
        if (!await store.CreateAsync(id, userName!, key, PasswordHash.Create(password!), ct))
            return new(AccountOutcome.NameTaken);
        return await OpenAsync(id, userName!, ct);
    }

    public async Task<AccountResult> SignInAsync(string? userName, string? password, CancellationToken ct)
    {
        if (password is null || password.Length > LocalAccountRules.MaximumPassword ||
            !LocalAccountRules.TryNormalize(userName, out var key))
            return new(AccountOutcome.InvalidCredentials);
        var account = await store.FindAsync(key, ct);
        if (account is null)
        {
            _ = PasswordHash.Verify(password, Decoy.Value);
            return new(AccountOutcome.InvalidCredentials);
        }
        var now = clock.GetUtcNow();
        if (account.LockedUntil > now) return new(AccountOutcome.Locked);
        if (!PasswordHash.Verify(password, account.PasswordHash))
        {
            await store.RecordFailureAsync(account.Id, LocalAccountRules.MaximumFailures, now + LocalAccountRules.Lock, ct);
            return new(AccountOutcome.InvalidCredentials);
        }
        await store.ClearFailuresAsync(account.Id, ct);
        return await OpenAsync(account.Id, account.UserName, ct);
    }

    public Task<AccountSession?> AuthenticateAsync(string token, CancellationToken ct) =>
        Wellformed(token) ? store.FindSessionAsync(Digest(token), clock.GetUtcNow(), ct) : Task.FromResult<AccountSession?>(null);

    public Task SignOutAsync(string token, CancellationToken ct) =>
        Wellformed(token) ? store.RemoveSessionAsync(Digest(token), ct) : Task.CompletedTask;

    // Development fixture only: its password is deliberately shorter than a player may choose.
    public async Task SeedTestAccountAsync(CancellationToken ct)
    {
        var id = Guid.NewGuid();
        if (await store.CreateAsync(id, TestAccount, TestAccount, PasswordHash.Create(TestAccount), ct))
            await PlayerAsync(id, ct);
    }

    private async Task<AccountResult> OpenAsync(Guid id, string userName, CancellationToken ct)
    {
        await PlayerAsync(id, ct);
        var token = TokenPrefix + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        var now = clock.GetUtcNow();
        var expires = now + LocalAccountRules.SessionLifetime;
        await store.AddSessionAsync(Digest(token), id, expires, now, ct);
        return new(AccountOutcome.SignedIn, userName, token, expires);
    }

    private async Task PlayerAsync(Guid accountId, CancellationToken ct)
    {
        if (!ExternalIdentity.TryCreate(Issuer, accountId.ToString("N"), out var identity))
            throw new InvalidOperationException("Invalid local identity.");
        await players.FindOrCreateAsync(identity, ct);
    }

    private static bool Wellformed(string token) =>
        token.Length == TokenPrefix.Length + 64 && token.StartsWith(TokenPrefix, StringComparison.Ordinal);

    private static byte[] Digest(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));
}

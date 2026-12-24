using System.Security.Cryptography;

namespace Game.Maskyr.Domains.Players;

// Local accounts exist for development play without a social provider; there is no email.
public static class LocalAccountRules
{
    public const int MinimumName = 3, MaximumName = 20, MinimumPassword = 8, MaximumPassword = 64;
    public const int MaximumFailures = 5;
    public static readonly TimeSpan Lock = TimeSpan.FromSeconds(60), SessionLifetime = TimeSpan.FromHours(12);

    public static bool TryNormalize(string? userName, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? key)
    {
        key = null;
        if (userName is null || userName.Length < MinimumName || userName.Length > MaximumName ||
            !userName.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '.' or '-'))
            return false;
        key = userName.ToLowerInvariant();
        return true;
    }

    public static bool AcceptsPassword(string? password) =>
        password is not null && password.Length is >= MinimumPassword and <= MaximumPassword &&
        !password.Any(char.IsControl);
}

// Stored as algorithm$iterations$salt$hash so the cost can be raised later.
public static class PasswordHash
{
    private const string Algorithm = "pbkdf2-sha256";
    private const int Iterations = 600_000, SaltBytes = 16, HashBytes = 32;

    public static string Create(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltBytes);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, HashBytes);
        return $"{Algorithm}${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    public static bool Verify(string password, string stored)
    {
        var parts = stored.Split('$');
        if (parts.Length != 4 || parts[0] != Algorithm ||
            !int.TryParse(parts[1], out var iterations) || iterations is < 1 or > 2_000_000)
            return false;
        Span<byte> salt = stackalloc byte[SaltBytes], expected = stackalloc byte[HashBytes];
        if (!Convert.TryFromBase64String(parts[2], salt, out var saltLength) || saltLength != SaltBytes ||
            !Convert.TryFromBase64String(parts[3], expected, out var hashLength) || hashLength != HashBytes)
            return false;
        var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, HashBytes);
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }
}

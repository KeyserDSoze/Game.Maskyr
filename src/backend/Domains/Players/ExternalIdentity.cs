using System.Diagnostics.CodeAnalysis;

namespace Game.Maskyr.Domains.Players;

public sealed record ExternalIdentity
{
    private ExternalIdentity(string issuer, string subject) => (Issuer, Subject) = (issuer, subject);

    public string Issuer { get; }
    public string Subject { get; }

    public static bool TryCreate(string? issuer, string? subject, [NotNullWhen(true)] out ExternalIdentity? identity)
    {
        identity = null;
        if (string.IsNullOrWhiteSpace(issuer) || issuer.Length > 512 ||
            issuer.Any(c => c < 33 || c > 126) ||
            !Uri.TryCreate(issuer, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp) ||
            string.IsNullOrEmpty(uri.Host) ||
            !string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment) ||
            string.IsNullOrWhiteSpace(subject) || subject.Length > 255 ||
            subject.Any(c => c < 32 || c > 126))
            return false;

        identity = new ExternalIdentity(issuer, subject);
        return true;
    }
}

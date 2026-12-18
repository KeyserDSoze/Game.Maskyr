namespace Game.Maskyr.Applications.Identity;

public sealed record IdentityConfiguration(string? Authority, string? Audience, bool RequireHttpsMetadata, string? MetadataAddress)
{
    public static IdentityConfiguration Resolve(string? authority, string? audience, bool local,
        bool development, string? localIssuer)
    {
        if (local)
        {
            if (!development || !string.IsNullOrWhiteSpace(authority) || !string.IsNullOrWhiteSpace(audience) ||
                !Uri.TryCreate(localIssuer, UriKind.Absolute, out var uri) ||
                uri.Scheme != Uri.UriSchemeHttp || uri.Host != "127.0.0.1" ||
                uri.AbsolutePath != "/realms/maskyr" || uri.Query.Length != 0 ||
                uri.Fragment.Length != 0 || uri.UserInfo.Length != 0 ||
                localIssuer != $"http://127.0.0.1:{uri.Port}/realms/maskyr")
                throw new InvalidOperationException("Local OIDC requires Development and the exact loopback Maskyr issuer.");

            return new IdentityConfiguration(localIssuer, "maskyr-api", false,
                "http://identity:8080/realms/maskyr/.well-known/openid-configuration");
        }

        if (string.IsNullOrWhiteSpace(authority) && string.IsNullOrWhiteSpace(audience))
            return new IdentityConfiguration(null, null, true, null);

        if (string.IsNullOrWhiteSpace(audience) || !Uri.TryCreate(authority, UriKind.Absolute, out var external) ||
            external.Scheme != Uri.UriSchemeHttps || external.Host.Length == 0 ||
            external.UserInfo.Length != 0 || external.Query.Length != 0 || external.Fragment.Length != 0)
            throw new InvalidOperationException("Identity requires an HTTPS authority and a dedicated API audience.");

        return new IdentityConfiguration(authority, audience, true, null);
    }
}

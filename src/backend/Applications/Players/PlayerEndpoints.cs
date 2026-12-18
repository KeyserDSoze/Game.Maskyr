using System.Security.Claims;
using Game.Maskyr.Business.Players;
using Game.Maskyr.Domains.Players;

namespace Game.Maskyr.Applications.Players;

internal static class PlayerEndpoints
{
    public static void MapPlayers(this WebApplication app)
    {
        app.MapPost("/api/players/me", async (ClaimsPrincipal principal, IPlayerStore store, CancellationToken cancellationToken) =>
        {
            if (!TryIdentity(principal, out var identity))
                return Results.Unauthorized();

            var player = await store.FindOrCreateAsync(identity, cancellationToken);
            return Results.Ok(player);
        }).RequireAuthorization();
    }

    internal static bool TryIdentity(ClaimsPrincipal? principal,
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out ExternalIdentity? identity)
    {
        identity = null;
        if (principal?.Identity?.IsAuthenticated != true)
            return false;

        var issuers = principal.FindAll("iss").ToArray();
        var subjects = principal.FindAll("sub").ToArray();
        return issuers.Length == 1 && subjects.Length == 1 &&
            ExternalIdentity.TryCreate(issuers[0].Value, subjects[0].Value, out identity);
    }
}

using System.Security.Claims;
using Game.Maskyr.Applications.Players;
using Game.Maskyr.Business.Progression;
using Game.Maskyr.Domains.Progression;

namespace Game.Maskyr.Applications.Progression;

internal static class ProgressionEndpoints
{
    public static void MapProgression(this WebApplication app)
    {
        // This endpoint is read-only and derives ownership exclusively from authenticated claims.
        app.MapGet("/api/players/me/progression", async (ClaimsPrincipal principal, IProgressionReader reader,
            ProgressionPolicy policy, CancellationToken cancellationToken) =>
        {
            if (!PlayerEndpoints.TryIdentity(principal, out var identity))
                return Results.Unauthorized();

            var snapshot = await reader.GetAsync(identity, cancellationToken);
            return snapshot is null ? Results.NotFound() : Results.Ok(new
            {
                snapshot.PolicyVersion, snapshot.TotalXp, snapshot.Level, snapshot.CurrentLevelXp, snapshot.NextLevelXp,
                snapshot.UnlockedCharacters, snapshot.UnlockedSkills, policy.CharacterLevels
            });
        }).RequireAuthorization();
    }
}

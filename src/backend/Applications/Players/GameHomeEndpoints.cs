using System.Globalization;
using System.Security.Claims;
using Game.Maskyr.Business.Matchmaking;
using Game.Maskyr.Business.Players;
using Game.Maskyr.Business.Progression;
using Game.Maskyr.Domains.Progression;

namespace Game.Maskyr.Applications.Players;

// Everything the game's home shows, in one answer and in the form its decoder reads.
internal static class GameHomeEndpoints
{
    private const int HistorySize = 8;

    public static void MapGameHome(this WebApplication app)
    {
        app.MapGet("/api/game/home", async (HttpContext context, ClaimsPrincipal principal, IPlayerStore players,
            IProgressionReader progression, ProgressionPolicy policy, ILoadoutStore loadouts, IMatchHistory history,
            TrainingRecords records, CancellationToken ct) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            if (!PlayerEndpoints.TryIdentity(principal, out var identity)) return Results.Unauthorized();
            if (principal.FindFirst("iss")?.Value != LocalAccounts.Issuer || principal.FindFirst("name") is not { } name)
                return Results.NotFound();
            var player = await players.FindOrCreateAsync(identity, ct);
            var snapshot = await progression.GetAsync(identity, ct);
            if (snapshot is null) return Results.NotFound();
            var loadout = await loadouts.GetAsync(player.Id, ct);
            var statistics = await history.GetStatisticsAsync(player.Id, ct);
            var matches = await history.GetAsync(player.Id, HistorySize, ct);
            var grant = await records.IssueAsync(player.Id, ct);
            return Results.Ok(new
            {
                state = "ready", busy = false, error = false, errorCode = "", rankedEnabled = false, resumeEnabled = false,
                user = name.Value,
                snapshot.Level, xp = snapshot.TotalXp, levelXp = snapshot.CurrentLevelXp, nextXp = snapshot.NextLevelXp,
                unlockLevels = policy.CharacterLevels,
                characters = snapshot.UnlockedCharacters, skills = snapshot.UnlockedSkills,
                character = loadout.CharacterId, equipped = loadout.Skills,
                grant = grant.Grant,
                statistics = statistics.Modes.Select(s => new
                {
                    s.Mode, s.Kind, s.Completed, s.Victories, s.Defeats, s.Draws, s.TotalScore, s.BestScore,
                    s.Targets, s.Mistakes, s.Falls
                }),
                history = matches.Items.Select(m => new
                {
                    m.MatchId, m.Mode, m.Kind, m.State,
                    // Whole seconds in UTC, the form the game's date parser takes without surprises.
                    closedAt = m.ClosedAt.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
                    m.Score, m.Outcome, xp = m.AwardedXp, m.TotalXpAfter,
                    m.Training?.Difficulty, m.Training?.Character, m.Training?.Placement, m.Training?.Targets,
                    m.Training?.Mistakes, m.Training?.Falls
                })
            });
        }).RequireAuthorization();
    }
}

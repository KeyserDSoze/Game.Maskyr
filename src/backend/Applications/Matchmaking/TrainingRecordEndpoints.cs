using System.Security.Claims;
using Game.Maskyr.Applications.Players;
using Game.Maskyr.Business.Matchmaking;
using Game.Maskyr.Business.Players;
using Game.Maskyr.Domains.Matchmaking;
using Game.Maskyr.Transport.Internal;

namespace Game.Maskyr.Applications.Matchmaking;

internal static class TrainingRecordEndpoints
{
    private sealed record Report(string? Grant, Guid MatchId, string? Mode, string? Difficulty, string? Character,
        int Score, int Placement, string? Outcome, int Targets, int Mistakes, int Falls);

    public static void MapTrainingRecords(this WebApplication app)
    {
        var credential = app.Services.GetRequiredService<ServerAdmissionCredential>();
        MachineRequestGuard.Use(app, "/internal/training", http => app.Environment.IsDevelopment() &&
            credential.Accepts(http.Request.Headers["X-Maskyr-Server-Key"].ToString()));
        app.MapPost("/internal/training/results", async (HttpContext context, Report report, TrainingRecords records,
            CancellationToken ct) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            var match = new TrainingMatch(report.MatchId, report.Mode ?? "", report.Difficulty ?? "",
                report.Character ?? "", report.Score, report.Placement, report.Outcome ?? "",
                report.Targets, report.Mistakes, report.Falls);
            return await records.RecordAsync(report.Grant, match, ct) switch
            {
                TrainingRecordOutcome.Recorded => Results.NoContent(),
                TrainingRecordOutcome.UnknownGrant => Results.NotFound(),
                TrainingRecordOutcome.Conflict => Results.Conflict(),
                _ => Results.BadRequest()
            };
        });
        app.MapPost("/api/players/me/training-grants", async (HttpContext context, ClaimsPrincipal principal,
            IPlayerStore players, TrainingRecords records, CancellationToken ct) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            if (!PlayerEndpoints.TryIdentity(principal, out var identity)) return Results.Unauthorized();
            var player = await players.FindOrCreateAsync(identity, ct);
            return Results.Ok(await records.IssueAsync(player.Id, ct));
        }).RequireAuthorization();
    }
}

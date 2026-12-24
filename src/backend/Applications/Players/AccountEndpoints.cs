using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Game.Maskyr.Business.Matchmaking;
using Game.Maskyr.Business.Players;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace Game.Maskyr.Applications.Players;

internal sealed class LocalSessionHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger,
    UrlEncoder encoder, LocalAccounts accounts) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "LocalSession";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var header = Request.Headers.Authorization.ToString();
        if (!header.StartsWith("Bearer " + LocalAccounts.TokenPrefix, StringComparison.Ordinal))
            return AuthenticateResult.NoResult();
        var session = await accounts.AuthenticateAsync(header["Bearer ".Length..], Context.RequestAborted);
        if (session is null)
            return AuthenticateResult.Fail("Unknown session.");
        var identity = new ClaimsIdentity(
        [
            new Claim("iss", LocalAccounts.Issuer),
            new Claim("sub", session.AccountId.ToString("N")),
            new Claim("name", session.UserName)
        ], Scheme.Name);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name));
    }
}

internal static class AccountEndpoints
{
    private const int MaximumBody = 1024;
    private sealed record Credentials(string? UserName, string? Password);

    public static void MapAccounts(this WebApplication app)
    {
        app.MapPost("/api/accounts", (HttpContext context, LocalAccounts accounts, CancellationToken ct) =>
            SubmitAsync(context, accounts.RegisterAsync, ct));
        app.MapPost("/api/sessions", (HttpContext context, LocalAccounts accounts, CancellationToken ct) =>
            SubmitAsync(context, accounts.SignInAsync, ct));
        app.MapDelete("/api/sessions/current", async (HttpContext context, ClaimsPrincipal principal, LocalAccounts accounts,
            IPlayerStore players, TrainingRecords records, CancellationToken ct) =>
        {
            if (PlayerEndpoints.TryIdentity(principal, out var identity))
                await records.RevokeAsync((await players.FindOrCreateAsync(identity, ct)).Id, ct);
            var header = context.Request.Headers.Authorization.ToString();
            if (header.StartsWith("Bearer ", StringComparison.Ordinal))
                await accounts.SignOutAsync(header["Bearer ".Length..], ct);
            return Results.NoContent();
        }).RequireAuthorization();
        app.MapGet("/api/players/me/account", (HttpContext context, ClaimsPrincipal principal) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            return principal.FindFirst("iss")?.Value == LocalAccounts.Issuer && principal.FindFirst("name") is { } name
                ? Results.Ok(new { userName = name.Value })
                : Results.NotFound();
        }).RequireAuthorization();
    }

    private static async Task<IResult> SubmitAsync(HttpContext context,
        Func<string?, string?, CancellationToken, Task<AccountResult>> submit, CancellationToken ct)
    {
        context.Response.Headers.CacheControl = "no-store";
        // A JSON content type keeps other web pages from posting here without a preflight.
        if (!context.Request.HasJsonContentType())
            return Error(StatusCodes.Status400BadRequest, "invalid-request");
        var buffer = new byte[MaximumBody + 1];
        int used = 0, read;
        while (used < buffer.Length && (read = await context.Request.Body.ReadAsync(buffer.AsMemory(used), ct)) > 0)
            used += read;
        Credentials? credentials = null;
        if (used is > 0 and <= MaximumBody)
        {
            try { credentials = JsonSerializer.Deserialize<Credentials>(buffer.AsSpan(0, used), JsonSerializerOptions.Web); }
            catch (JsonException) { }
        }
        if (credentials is null)
            return Error(StatusCodes.Status400BadRequest, "invalid-request");
        var result = await submit(credentials.UserName, credentials.Password, ct);
        return result.Outcome switch
        {
            AccountOutcome.SignedIn => Results.Ok(new { userName = result.UserName, accessToken = result.Token, expiresAt = result.ExpiresAt }),
            AccountOutcome.InvalidUserName => Error(StatusCodes.Status400BadRequest, "invalid-user-name"),
            AccountOutcome.WeakPassword => Error(StatusCodes.Status400BadRequest, "weak-password"),
            AccountOutcome.NameTaken => Error(StatusCodes.Status409Conflict, "name-taken"),
            AccountOutcome.Locked => Error(StatusCodes.Status429TooManyRequests, "locked"),
            _ => Error(StatusCodes.Status401Unauthorized, "invalid-credentials")
        };
    }

    private static IResult Error(int status, string code) => Results.Json(new { code }, statusCode: status);
}

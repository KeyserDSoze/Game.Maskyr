using System.Security.Claims;
using Game.Maskyr.Applications.Players;
using Game.Maskyr.Business.Players;
using Game.Maskyr.Business.Progression;

namespace Game.Maskyr.Applications.Progression;

internal static class SeasonEndpoints
{
    public static void MapSeason(this WebApplication app)
    {
        app.MapGet("/api/players/me/season",async(HttpContext context,ClaimsPrincipal principal,string? season,
            IPlayerStore players,IRankedSeasonStore store,CancellationToken ct)=>
        {
            context.Response.Headers.CacheControl="no-store";
            if(!PlayerEndpoints.TryIdentity(principal,out var identity))return Results.Unauthorized();
            var player=await players.FindOrCreateAsync(identity,ct);
            return Results.Ok(await store.GetAsync(player.Id,season,ct));
        }).RequireAuthorization();
    }
}

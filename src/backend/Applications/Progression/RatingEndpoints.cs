using System.Security.Claims;
using Game.Maskyr.Applications.Players;
using Game.Maskyr.Business.Players;
using Game.Maskyr.Business.Progression;

namespace Game.Maskyr.Applications.Progression;

internal static class RatingEndpoints
{
    public static void MapRating(this WebApplication app)
    {
        app.MapGet("/api/players/me/rating",async(HttpContext context,ClaimsPrincipal principal,
            IPlayerStore players,IRankedRatingReader ratings,CancellationToken ct)=>
        {
            context.Response.Headers.CacheControl="no-store";
            if(!PlayerEndpoints.TryIdentity(principal,out var identity))return Results.Unauthorized();
            var player=await players.FindOrCreateAsync(identity,ct);
            return Results.Ok(await ratings.GetAsync(player.Id,ct));
        }).RequireAuthorization();
        app.MapGet("/api/players/me/matches/{matchId:guid}/rating",async(HttpContext context,ClaimsPrincipal principal,
            Guid matchId,IPlayerStore players,IRankedRatingReader ratings,CancellationToken ct)=>
        {
            context.Response.Headers.CacheControl="no-store";
            if(!PlayerEndpoints.TryIdentity(principal,out var identity))return Results.Unauthorized();
            var player=await players.FindOrCreateAsync(identity,ct);
            var change=await ratings.GetChangeAsync(player.Id,matchId,ct);
            return change is null?Results.NotFound():Results.Ok(change);
        }).RequireAuthorization();
    }
}

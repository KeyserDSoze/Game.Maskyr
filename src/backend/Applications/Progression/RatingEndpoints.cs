using System.Security.Claims;
using Game.Maskyr.Applications.Players;
using Game.Maskyr.Business.Players;
using Game.Maskyr.Business.Progression;
using Game.Maskyr.Domains.Progression;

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
        app.MapGet("/api/players/me/rating/history",async(HttpContext context,ClaimsPrincipal principal,int? limit,long? beforePlayed,
            IPlayerStore players,IRankedRatingReader ratings,CancellationToken ct)=>
        {
            context.Response.Headers.CacheControl="no-store";
            if(!PlayerEndpoints.TryIdentity(principal,out var identity))return Results.Unauthorized();
            int size=limit??RankedRatingRules.HistoryDefault;
            if(size<1||size>RankedRatingRules.HistoryLimit||(beforePlayed.HasValue&&beforePlayed.Value<1))
                return Results.BadRequest(new{code="invalid-rating-history-page"});
            var player=await players.FindOrCreateAsync(identity,ct);
            return Results.Ok(await ratings.GetHistoryAsync(player.Id,size,beforePlayed,ct));
        }).RequireAuthorization();
        app.MapGet("/api/players/me/rating/standing",async(HttpContext context,ClaimsPrincipal principal,
            IPlayerStore players,IRankedRatingReader ratings,CancellationToken ct)=>
        {
            context.Response.Headers.CacheControl="no-store";
            if(!PlayerEndpoints.TryIdentity(principal,out var identity))return Results.Unauthorized();
            var player=await players.FindOrCreateAsync(identity,ct);
            return Results.Ok(await ratings.GetStandingAsync(player.Id,ct));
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

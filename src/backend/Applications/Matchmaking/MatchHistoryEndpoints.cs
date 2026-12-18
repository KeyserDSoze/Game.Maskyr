using System.Security.Claims;
using Game.Maskyr.Applications.Players;
using Game.Maskyr.Business.Matchmaking;
using Game.Maskyr.Business.Players;

namespace Game.Maskyr.Applications.Matchmaking;

internal static class MatchHistoryEndpoints
{
    public static void MapMatchHistory(this WebApplication app)
    {
        app.MapGet("/api/players/me/statistics",async(HttpContext context,ClaimsPrincipal principal,
            IPlayerStore players,IMatchHistory history,CancellationToken ct)=>
        {
            context.Response.Headers.CacheControl="no-store";
            if(!PlayerEndpoints.TryIdentity(principal,out var identity))return Results.Unauthorized();
            var player=await players.FindOrCreateAsync(identity,ct);
            return Results.Ok(await history.GetStatisticsAsync(player.Id,ct));
        }).RequireAuthorization();
        app.MapGet("/api/players/me/matches/{matchId:guid}",async(HttpContext context,ClaimsPrincipal principal,Guid matchId,
            IPlayerStore players,IMatchReceiptReader receipts,CancellationToken ct)=>
        {
            context.Response.Headers.CacheControl="no-store";
            if(!PlayerEndpoints.TryIdentity(principal,out var identity))return Results.Unauthorized();
            if(matchId==Guid.Empty)return Results.NotFound();
            var player=await players.FindOrCreateAsync(identity,ct);
            var receipt=await receipts.GetMatchAsync(player.Id,matchId,ct);
            return receipt is null?Results.NotFound():Results.Ok(receipt);
        }).RequireAuthorization();
        app.MapGet("/api/players/me/matches",async(HttpContext context,ClaimsPrincipal principal,int? limit,
            IPlayerStore players,IMatchHistory history,CancellationToken ct)=>
        {
            context.Response.Headers.CacheControl="no-store";
            if(!PlayerEndpoints.TryIdentity(principal,out var identity))return Results.Unauthorized();
            int size=limit??20;
            if(size<1||size>50)return Results.BadRequest(new {code="invalid-history-limit"});
            var player=await players.FindOrCreateAsync(identity,ct);
            return Results.Ok(await history.GetAsync(player.Id,size,ct));
        }).RequireAuthorization();
    }
}

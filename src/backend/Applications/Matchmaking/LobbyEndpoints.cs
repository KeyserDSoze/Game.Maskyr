using System.Security.Claims;
using Game.Maskyr.Applications.Players;
using Game.Maskyr.Business.Matchmaking;
using Game.Maskyr.Business.Players;
using Game.Maskyr.Domains.Matchmaking;

namespace Game.Maskyr.Applications.Matchmaking;

internal static class LobbyEndpoints
{
    private sealed record CreateRequest(string Mode);
    private sealed record JoinRequest(string InviteCode);

    public static void MapLobbies(this WebApplication app)
    {
        var group=app.MapGroup("/api/lobbies").RequireAuthorization();
        group.MapGet("/me",async(HttpContext context,ClaimsPrincipal principal,IPlayerStore players,IPracticeLobbyStore store,CancellationToken ct)=>
        {
            context.Response.Headers.CacheControl="no-store";
            if(!PlayerEndpoints.TryIdentity(principal,out var identity))return Results.Unauthorized();
            var player=await players.FindOrCreateAsync(identity,ct);
            var lobby=await store.GetAsync(player.Id,ct);
            return lobby is null?Results.Ok(new{state="idle"}):Results.Ok(new{state="lobby",lobby});
        });
        group.MapPost("",async(HttpContext context,CreateRequest request,ClaimsPrincipal principal,IPlayerStore players,IPracticeLobbyStore store,CancellationToken ct)=>
        {
            context.Response.Headers.CacheControl="no-store";
            if(!PlayerEndpoints.TryIdentity(principal,out var identity))return Results.Unauthorized();
            if(!PracticeModes.Supports(request.Mode))return Results.BadRequest(new{code="invalid-practice-mode"});
            var player=await players.FindOrCreateAsync(identity,ct);
            var result=await store.CreateAsync(player.Id,request.Mode,ct);
            return result is null?Results.Conflict(new{code="lobby-unavailable"}):Results.Ok(result);
        });
        group.MapPost("/join",async(HttpContext context,JoinRequest request,ClaimsPrincipal principal,IPlayerStore players,IPracticeLobbyStore store,CancellationToken ct)=>
        {
            context.Response.Headers.CacheControl="no-store";
            if(!PlayerEndpoints.TryIdentity(principal,out var identity))return Results.Unauthorized();
            var player=await players.FindOrCreateAsync(identity,ct);
            var lobby=await store.JoinAsync(player.Id,request.InviteCode,ct);
            return lobby is null?Results.Conflict(new{code="lobby-unavailable"}):Results.Ok(lobby);
        });
        group.MapPost("/start",async(HttpContext context,ClaimsPrincipal principal,IPlayerStore players,IPracticeLobbyStore store,CancellationToken ct)=>
        {
            context.Response.Headers.CacheControl="no-store";
            if(!PlayerEndpoints.TryIdentity(principal,out var identity))return Results.Unauthorized();
            var player=await players.FindOrCreateAsync(identity,ct);
            var result=await store.StartAsync(player.Id,ct);
            return result is null?Results.Conflict(new{code="lobby-not-ready"}):Results.Ok(result);
        });
        group.MapDelete("/me",async(ClaimsPrincipal principal,IPlayerStore players,IPracticeLobbyStore store,CancellationToken ct)=>
        {
            if(!PlayerEndpoints.TryIdentity(principal,out var identity))return Results.Unauthorized();
            var player=await players.FindOrCreateAsync(identity,ct);
            await store.LeaveAsync(player.Id,ct);
            return Results.NoContent();
        });
    }
}

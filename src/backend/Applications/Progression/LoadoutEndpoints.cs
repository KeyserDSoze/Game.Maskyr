using System.Security.Claims;
using Game.Maskyr.Applications.Players;
using Game.Maskyr.Business.Players;
using Game.Maskyr.Business.Progression;
using Game.Maskyr.Domains.Progression;

namespace Game.Maskyr.Applications.Progression;

internal static class LoadoutEndpoints
{
    public static void MapLoadout(this WebApplication app)
    {
        var group=app.MapGroup("/api/players/me/loadout").RequireAuthorization();
        group.MapGet("",async(ClaimsPrincipal principal,IPlayerStore players,ILoadoutStore store,CancellationToken ct)=>
        {
            if(!PlayerEndpoints.TryIdentity(principal,out var identity))return Results.Unauthorized();
            var player=await players.FindOrCreateAsync(identity,ct);
            return Results.Ok(await store.GetAsync(player.Id,ct));
        });
        group.MapPut("",async(ClaimsPrincipal principal,LoadoutSelection selection,IPlayerStore players,ILoadoutStore store,CancellationToken ct)=>
        {
            if(!PlayerEndpoints.TryIdentity(principal,out var identity))return Results.Unauthorized();
            var player=await players.FindOrCreateAsync(identity,ct);
            return await store.SaveAsync(player.Id,selection,ct)?Results.Ok(selection):
                Results.BadRequest(new {code="invalid-loadout"});
        });
    }
}

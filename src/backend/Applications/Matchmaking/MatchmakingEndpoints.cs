using System.Security.Claims;
using Game.Maskyr.Transport.Internal;
using Game.Maskyr.Applications.Players;
using Game.Maskyr.Business.Matchmaking;
using Game.Maskyr.Business.Players;
using Game.Maskyr.Business.Progression;
using Game.Maskyr.Domains.Matchmaking;

namespace Game.Maskyr.Applications.Matchmaking;

internal static class MatchmakingEndpoints
{
    private sealed record ResumeRequest(Guid MatchId);
    private sealed record AdmitRequest(Guid MatchId,string Ticket);
    private sealed record CloseRequest(Guid MatchId,string State,PracticeScore[]? Scores=null);

    public static void MapMatchmaking(this WebApplication app)
    {
        var group=app.MapGroup("/api/matchmaking").RequireAuthorization();
        group.MapPost("/join",async(string? mode,ClaimsPrincipal principal,IPlayerStore players,IMatchmakingStore store,CancellationToken ct)=>
        {
            if(!PlayerEndpoints.TryIdentity(principal,out var identity)) return Results.Unauthorized();
            mode??=PracticeModes.Default;
            if(!PracticeModes.Supports(mode))return Results.BadRequest(new {code="invalid-practice-mode"});
            var player=await players.FindOrCreateAsync(identity,ct);
            var view=await store.JoinAsync(player.Id,ct,mode);
            return view.State=="lobby"?Results.Conflict(new{code="active-private-lobby"}):Results.Ok(view);
        });
        group.MapGet("/me",async(ClaimsPrincipal principal,IPlayerStore players,IMatchmakingStore store,CancellationToken ct)=>
        {
            if(!PlayerEndpoints.TryIdentity(principal,out var identity)) return Results.Unauthorized();
            var player=await players.FindOrCreateAsync(identity,ct);
            return Results.Ok(await store.GetAsync(player.Id,ct));
        });
        group.MapDelete("/me",async(ClaimsPrincipal principal,IPlayerStore players,IMatchmakingStore store,CancellationToken ct)=>
        {
            if(!PlayerEndpoints.TryIdentity(principal,out var identity)) return Results.Unauthorized();
            var player=await players.FindOrCreateAsync(identity,ct);
            return await store.LeaveAsync(player.Id,ct) ? Results.NoContent() : Results.Conflict();
        });
        group.MapPost("/resume",async(HttpContext context,ResumeRequest request,ClaimsPrincipal principal,IPlayerStore players,IMatchmakingStore store,CancellationToken ct)=>
        {
            context.Response.Headers.CacheControl="no-store";
            if(!app.Environment.IsDevelopment()||!app.Configuration.GetValue<bool>("MatchServer:ReconnectEnabled"))
                return Results.NotFound();
            if(!PlayerEndpoints.TryIdentity(principal,out var identity))return Results.Unauthorized();
            var player=await players.FindOrCreateAsync(identity,ct);
            var ticket=await store.IssueResumeAsync(player.Id,request.MatchId,ct);
            return ticket is null?Results.Conflict():Results.Ok(ticket);
        });
        group.MapPost("/ticket",async(HttpContext context,ClaimsPrincipal principal,IPlayerStore players,IMatchmakingStore store,CancellationToken ct)=>
        {
            context.Response.Headers.CacheControl="no-store";
            if(!PlayerEndpoints.TryIdentity(principal,out var identity)) return Results.Unauthorized();
            var player=await players.FindOrCreateAsync(identity,ct);
            var ticket=await store.IssueAsync(player.Id,ct);
            return ticket is null ? Results.Conflict() : Results.Ok(ticket);
        });

        // A separate machine credential, disabled unless explicitly configured.
        // Practice admission is local Development only; never give this key to a game client.
        var machineCredential=app.Services.GetRequiredService<ServerAdmissionCredential>();
        MachineRequestGuard.Use(app,"/internal/matches",http=>app.Environment.IsDevelopment()&&
            machineCredential.Accepts(http.Request.Headers["X-Maskyr-Server-Key"].ToString()));
        app.MapPost("/internal/matches/admit",async(HttpContext context,AdmitRequest request,
            ServerAdmissionCredential credential,IMatchmakingStore store,CancellationToken ct)=>
        {
            context.Response.Headers.CacheControl="no-store";
            if(!app.Environment.IsDevelopment() ||
                !credential.Accepts(context.Request.Headers["X-Maskyr-Server-Key"].ToString()))
                return Results.Unauthorized();
            var result=await store.ConsumeAsync(request.MatchId,request.Ticket,ct);
            if(result is null)return Results.Unauthorized();
            if(context.Request.Headers["X-Maskyr-Vertical"].ToString()=="1"&&result.Kind=="practice"&&!result.Resumed)
            {
                var loadouts=context.RequestServices.GetRequiredService<ILoadoutStore>();
                var selection=await loadouts.GetAsync(result.PlayerId,ct);
                return Results.Ok(new{result.MatchId,result.PlayerId,result.Slot,result.Population,result.Mode,result.PolicyVersion,result.MatchExpiresAt,result.Kind,result.Resumed,selection.CharacterId});
            }
            return Results.Ok(result);
        });
        app.MapPost("/internal/matches/practice-close",async(HttpContext context,CloseRequest request,
            ServerAdmissionCredential credential,IMatchmakingStore store,CancellationToken ct)=>
        {
            if(!app.Environment.IsDevelopment()||!credential.Accepts(context.Request.Headers["X-Maskyr-Server-Key"].ToString()))
                return Results.Unauthorized();
            return await store.ClosePracticeAsync(request.MatchId,request.State,ct,request.Scores)?Results.NoContent():Results.Conflict();
        });
    }
}

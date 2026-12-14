using System.Security.Claims;
using Game.Maskyr.Applications.Players;
using Game.Maskyr.Business.Players;
using Game.Maskyr.Applications.Matchmaking;
using Game.Maskyr.Business.Progression;
using Game.Maskyr.Domains.Progression;

namespace Game.Maskyr.Applications.Progression;

// Explicitly local, machine-only bridge. Never map under the authenticated player API.
internal static class RankedWorkerEndpoints
{
    private sealed record AllocateRequest(Guid[]? Players);
    private sealed record CandidateRequest(Guid[]? Candidates);
    private sealed record InvitationRequest(Guid MatchId,string? Ticket);
    private sealed record ResumeRequest(Guid MatchId);
    private sealed record TicketRequest(Guid MatchId,Guid PlayerId,string? RunToken);
    private sealed record AdmitRequest(Guid MatchId,string? Ticket,string? RunToken);
    private sealed record RunRequest(Guid MatchId,string? RunToken);
    private sealed record SettleRequest(Guid MatchId,string? RunToken,int TerminalTick,RankedScore[]? Scores);

    private static bool ValidToken(string? value)=>value is {Length:64}&&value.All(Uri.IsHexDigit);
    private static bool ValidRun(Guid matchId,string? token)=>matchId!=Guid.Empty&&ValidToken(token);

    public static void MapRankedWorker(this WebApplication app)
    {
        if(!app.Environment.IsDevelopment()||!app.Configuration.GetValue<bool>("RankedWorker:Enabled"))return;
        var key=app.Configuration["RankedWorker:Key"];
        if(!ValidToken(key)||string.Equals(key,app.Configuration["MatchServer:Key"],StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Configure a distinct ranked worker key.");
        var credential=new ServerAdmissionCredential(key);
        // Ownership check only, no ticket issuance/rotation or roster information.
        app.MapPost("/api/players/me/ranked-invitation",async(HttpContext context,ClaimsPrincipal principal,
            InvitationRequest request,IPlayerStore players,IRankedInvitationCheck invitations,CancellationToken ct)=>
        {
            context.Response.Headers.CacheControl="no-store";
            if(!PlayerEndpoints.TryIdentity(principal,out var identity))return Results.Unauthorized();
            if(request.MatchId==Guid.Empty||!ValidToken(request.Ticket))return Results.BadRequest();
            var player=await players.FindOrCreateAsync(identity,ct);
            return await invitations.CheckInvitationAsync(request.MatchId,player.Id,request.Ticket!,ct)
                ?Results.NoContent():Results.Conflict();
        }).RequireAuthorization();
        app.MapGet("/api/players/me/ranked-queue",async(HttpContext context,ClaimsPrincipal principal,
            IPlayerStore players,IRankedIntentQueue queue,CancellationToken ct)=>
        {
            context.Response.Headers.CacheControl="no-store";
            if(!PlayerEndpoints.TryIdentity(principal,out var identity))return Results.Unauthorized();
            var player=await players.FindOrCreateAsync(identity,ct);
            return Results.Ok(await queue.GetAsync(player.Id,ct));
        }).RequireAuthorization();
        app.MapPost("/api/players/me/ranked-queue",async(HttpContext context,ClaimsPrincipal principal,
            IPlayerStore players,IRankedIntentQueue queue,CancellationToken ct)=>
        {
            context.Response.Headers.CacheControl="no-store";
            if(!PlayerEndpoints.TryIdentity(principal,out var identity))return Results.Unauthorized();
            var player=await players.FindOrCreateAsync(identity,ct);
            return Results.Ok(await queue.JoinAsync(player.Id,ct));
        }).RequireAuthorization();
        app.MapDelete("/api/players/me/ranked-queue",async(HttpContext context,ClaimsPrincipal principal,
            IPlayerStore players,IRankedIntentQueue queue,CancellationToken ct)=>
        {
            context.Response.Headers.CacheControl="no-store";
            if(!PlayerEndpoints.TryIdentity(principal,out var identity))return Results.Unauthorized();
            var player=await players.FindOrCreateAsync(identity,ct);
            await queue.LeaveAsync(player.Id,ct);
            return Results.NoContent();
        }).RequireAuthorization();
        app.MapPost("/api/players/me/ranked-ticket",async(HttpContext context,ClaimsPrincipal principal,
            IPlayerStore players,IRankedTicketDelivery delivery,CancellationToken ct)=>
        {
            context.Response.Headers.CacheControl="no-store";
            if(!PlayerEndpoints.TryIdentity(principal,out var identity))return Results.Unauthorized();
            var player=await players.FindOrCreateAsync(identity,ct);
            var ticket=await delivery.ClaimOwnTicketAsync(player.Id,ct);
            return ticket is null?Results.Conflict():Results.Ok(ticket);
        }).RequireAuthorization();
        var group=app.MapGroup("/internal/ranked");
        group.AddEndpointFilter(async(context,next)=>
        {
            var http=context.HttpContext;
            http.Response.Headers.CacheControl="no-store";
            if(!credential.Accepts(http.Request.Headers["X-Maskyr-Ranked-Key"].ToString()))
                return Results.Unauthorized();
            return await next(context);
        });

        if(app.Configuration.GetValue<bool>("RankedWorker:ReconnectEnabled"))
        {
            app.MapPost("/api/players/me/ranked-resume",async(HttpContext context,ClaimsPrincipal principal,
                ResumeRequest request,IPlayerStore players,IRankedResumeStore resume,CancellationToken ct)=>
            {
                context.Response.Headers.CacheControl="no-store";
                if(!PlayerEndpoints.TryIdentity(principal,out var identity))return Results.Unauthorized();
                if(request.MatchId==Guid.Empty)return Results.BadRequest();
                var player=await players.FindOrCreateAsync(identity,ct);
                var ticket=await resume.ClaimAsync(player.Id,request.MatchId,ct);
                return ticket is null?Results.Conflict():Results.Ok(ticket);
            }).RequireAuthorization();
            group.MapPost("/resume-open",async(TicketRequest request,IRankedResumeStore resume,CancellationToken ct)=>
            {
                if(!ValidRun(request.MatchId,request.RunToken)||request.PlayerId==Guid.Empty)return Results.BadRequest();
                return await resume.OpenAsync(request.MatchId,request.PlayerId,request.RunToken!,ct)?Results.NoContent():Results.Conflict();
            });
            group.MapPost("/resume",async(AdmitRequest request,IRankedResumeStore resume,CancellationToken ct)=>
            {
                if(!ValidRun(request.MatchId,request.RunToken)||!ValidToken(request.Ticket))return Results.BadRequest();
                var pin=await resume.ConsumeAsync(request.MatchId,request.Ticket!,request.RunToken!,ct);
                return pin is null?Results.Conflict():Results.Ok(pin);
            });
        }
        group.MapPost("/allocate",async(AllocateRequest request,IRankedAllocator allocator,CancellationToken ct)=>
        {
            if(request.Players is not {Length:4}||request.Players.Any(p=>p==Guid.Empty)||request.Players.Distinct().Count()!=4)
                return Results.BadRequest();
            var allocation=await allocator.AllocateAsync(request.Players,ct);
            return allocation is null?Results.Conflict():Results.Ok(allocation);
        });
        group.MapPost("/allocate-next",async(CandidateRequest request,IRankedCandidateAllocator allocator,CancellationToken ct)=>
        {
            if(request.Candidates is null||!RankedRosterRules.ValidPool(request.Candidates))return Results.BadRequest();
            var allocation=await allocator.AllocateNextAsync(request.Candidates,ct);
            return allocation is null?Results.Conflict():Results.Ok(allocation);
        });
        group.MapPost("/allocate-queued",async(IRankedCandidateAllocator allocator,CancellationToken ct)=>
        {
            var allocation=await allocator.AllocateQueuedAsync(ct);
            return allocation is null?Results.Conflict():Results.Ok(allocation);
        });
        group.MapPost("/ready",async(RunRequest request,IRankedTicketDelivery delivery,CancellationToken ct)=>
        {
            if(!ValidRun(request.MatchId,request.RunToken))return Results.BadRequest();
            return await delivery.MarkReadyAsync(request.MatchId,request.RunToken!,ct)?Results.NoContent():Results.Conflict();
        });
        group.MapPost("/ticket",async(TicketRequest request,IRankedAllocator allocator,CancellationToken ct)=>
        {
            if(!ValidRun(request.MatchId,request.RunToken)||request.PlayerId==Guid.Empty)return Results.BadRequest();
            var ticket=await allocator.IssueTicketAsync(request.MatchId,request.PlayerId,request.RunToken!,ct);
            return ticket is null?Results.Conflict():Results.Ok(ticket);
        });
        group.MapPost("/admit",async(AdmitRequest request,IRankedAllocator allocator,CancellationToken ct)=>
        {
            if(!ValidRun(request.MatchId,request.RunToken)||!ValidToken(request.Ticket))return Results.BadRequest();
            var pin=await allocator.AdmitAsync(request.MatchId,request.Ticket!,request.RunToken!,ct);
            return pin is null?Results.Conflict():Results.Ok(pin);
        });
        group.MapPost("/start",async(RunRequest request,IRankedRunStore runs,CancellationToken ct)=>
        {
            if(!ValidRun(request.MatchId,request.RunToken))return Results.BadRequest();
            return await runs.StartAsync(request.MatchId,request.RunToken!,ct)?Results.NoContent():Results.Conflict();
        });
        group.MapPost("/abort",async(RunRequest request,IRankedRunStore runs,CancellationToken ct)=>
        {
            if(!ValidRun(request.MatchId,request.RunToken))return Results.BadRequest();
            return await runs.AbortAsync(request.MatchId,request.RunToken!,ct)?Results.NoContent():Results.Conflict();
        });
        group.MapPost("/settle",async(SettleRequest request,IRankedRunSettlement settlement,CancellationToken ct)=>
        {
            if(!ValidRun(request.MatchId,request.RunToken)||request.TerminalTick!=RankedRunRules.TerminalTick||
                request.Scores is not {Length:4}||request.Scores.Any(s=>s is null||s.Slot<1||s.Slot>4||s.Score< -48000||s.Score>72000)||
                request.Scores.Select(s=>s.Slot).Distinct().Count()!=4)return Results.BadRequest();
            try
            {
                await settlement.SettleRunAsync(request.MatchId,request.RunToken!,request.TerminalTick,request.Scores,ct);
                return Results.NoContent();
            }
            catch(InvalidOperationException){return Results.Conflict();}
            catch(ArgumentException){return Results.BadRequest();}
        });
    }
}

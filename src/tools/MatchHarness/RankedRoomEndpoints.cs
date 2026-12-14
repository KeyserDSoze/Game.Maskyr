using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace Game.Maskyr.MatchHarness;

internal sealed class RankedOperatorCredential
{
    private readonly byte[] digest;
    public RankedOperatorCredential(IConfiguration configuration)
    {
        var key=configuration["RankedWorker:Key"];
        if(key is not {Length:64}||!key.All(Uri.IsHexDigit)||
            string.Equals(key,configuration["MatchServer:Key"],StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Configure a distinct ranked operator key.");
        digest=SHA256.HashData(Encoding.UTF8.GetBytes(key));
    }
    public bool Accepts(string value)=>value.Length==64&&CryptographicOperations.FixedTimeEquals(digest,SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}

internal static class RankedRoomEndpoints
{
    private sealed record CreateRequest(Guid[]? Players);
    private sealed record CandidateRequest(Guid[]? Candidates);
    private sealed record TicketRequest(Guid MatchId,Guid PlayerId);
    private sealed record AbortRequest(Guid MatchId);
    private static bool Local(HttpContext context)=>
        (context.Connection.RemoteIpAddress is not { } address||IPAddress.IsLoopback(address))&&
        !context.Request.Headers.ContainsKey("Origin");

    public static void MapRankedRooms(this WebApplication app)
    {
        var credential=app.Services.GetRequiredService<RankedOperatorCredential>();
        var group=app.MapGroup("/internal/ranked/rooms");
        group.AddEndpointFilter(async(context,next)=>
        {
            var http=context.HttpContext;http.Response.Headers.CacheControl="no-store";
            if(!Local(http)||!credential.Accepts(http.Request.Headers["X-Maskyr-Ranked-Key"].ToString()))
                return Results.Unauthorized();
            return await next(context);
        });
        group.MapPost("",async(CreateRequest request,RankedMatchDirectory directory,CancellationToken ct)=>
        {
            if(request.Players is not {Length:4}||request.Players.Any(p=>p==Guid.Empty)||request.Players.Distinct().Count()!=4)
                return Results.BadRequest();
            var room=await directory.AllocateAsync(request.Players,ct);
            return room is { } value?Results.Ok(new{value.MatchId,value.ExpiresAt}):Results.Conflict();
        });
        group.MapPost("/next",async(CandidateRequest request,RankedMatchDirectory directory,CancellationToken ct)=>
        {
            if(request.Candidates is not {Length:>=4 and <=16}||request.Candidates.Any(p=>p==Guid.Empty)||
                request.Candidates.Distinct().Count()!=request.Candidates.Length)return Results.BadRequest();
            var room=await directory.AllocateNextAsync(request.Candidates,ct);
            return room is { } value?Results.Ok(new{value.MatchId,value.ExpiresAt,value.Players}):Results.Conflict();
        });
        group.MapPost("/queue",async(RankedMatchDirectory directory,CancellationToken ct)=>
        {
            var room=await directory.AllocateQueuedAsync(ct);
            return room is { } value?Results.Ok(new{value.MatchId,value.ExpiresAt,value.Players}):Results.Conflict();
        });
        group.MapPost("/ticket",async(TicketRequest request,RankedMatchDirectory directory,CancellationToken ct)=>
        {
            if(request.MatchId==Guid.Empty||request.PlayerId==Guid.Empty)return Results.BadRequest();
            var ticket=await directory.IssueAsync(request.MatchId,request.PlayerId,ct);
            return ticket is null?Results.Conflict():Results.Ok(ticket);
        });
        group.MapGet("/{matchId:guid}",(Guid matchId,RankedMatchDirectory directory)=>
        {
            var status=directory.GetStatus(matchId);
            return status is null?Results.NotFound():Results.Ok(status);
        });
        group.MapPost("/abort",(AbortRequest request,RankedMatchDirectory directory)=>
        {
            if(request.MatchId==Guid.Empty)return Results.BadRequest();
            return directory.Abort(request.MatchId) switch
            {
                true=>Results.NoContent(),
                false=>Results.Conflict(),
                null=>Results.NotFound()
            };
        });
        app.MapGet("/ranked/match/{matchId:guid}",async(HttpContext context,Guid matchId,SocketGateway gateway,RankedMatchDirectory directory)=>
        {
            if(!Local(context)||!context.WebSockets.IsWebSocketRequest)
            {context.Response.StatusCode=400;return;}
            await gateway.RunRankedAsync(context,matchId,directory);
        });
    }
}

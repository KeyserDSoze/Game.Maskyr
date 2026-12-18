using System.Net;
using System.Net.Http.Json;
using Maskyr.Rules;

namespace Game.Maskyr.MatchHarness;

// Trusted machine DTOs. Never include these envelopes in public socket projections.
public sealed record WorkerLoadout(int Slot,Guid PlayerId,string PolicyVersion,string CharacterId,string[] Skills);
public sealed record WorkerRunGrant(Guid MatchId,string Token,DateTimeOffset ExpiresAt)
{
    public override string ToString()=>$"WorkerRunGrant {{ MatchId = {MatchId}, ExpiresAt = {ExpiresAt} }}";
}
public sealed record WorkerAllocation(WorkerRunGrant Grant,WorkerLoadout[] Loadouts);
public sealed record WorkerTicket(Guid MatchId,string Token,DateTimeOffset ExpiresAt)
{
    public override string ToString()=>$"WorkerTicket {{ MatchId = {MatchId}, ExpiresAt = {ExpiresAt} }}";
}

public static class RankedWorkerFrames
{
    public const int TerminalTick=480*AuthoritativeArena.TickRate;
    public static ArenaLoadout[] Loadouts(IReadOnlyList<WorkerLoadout> pins)
    {
        if(pins is null||pins.Count!=4||pins.Any(p=>p is null||p.PlayerId==Guid.Empty||p.PolicyVersion!="alpha-v1"||p.Skills is null)||
            pins.Select(p=>p.PlayerId).Distinct().Count()!=4)
            throw new ArgumentException("Expected four immutable ranked player pins.",nameof(pins));
        return ArenaLoadout.Validate(pins.Select(p=>ArenaLoadout.FromIds(p.Slot,p.CharacterId,p.Skills)),PracticeModeCatalog.Deathmatch);
    }

    public static HarnessScore[] TerminalScores(SceneBridgeFrame frame,IReadOnlyList<ArenaLoadout> pins)
    {
        if(pins is null||pins.Count!=4)throw new InvalidDataException("Expected restricted ranked roster.");
        var ordered=ArenaLoadout.Validate(pins,PracticeModeCatalog.Deathmatch);
        if(frame is null||frame.Tick!=TerminalTick||frame.RemainingMs!=0||frame.Private is not {Length:4}||
            frame.Winners is null||frame.Entities is null||frame.Entities.Length<4||frame.Entities.Length>SceneBridgeCodec.MaxCrowd+8||
            frame.Private.Select(p=>p.EntityId).Distinct().Count()!=4)
            throw new InvalidDataException("Invalid ranked terminal frame.");
        var entities=frame.Entities.Select(e=>e.EntityId).ToHashSet();
        if(entities.Count!=frame.Entities.Length)throw new InvalidDataException("Duplicate ranked entity.");
        for(int i=0;i<4;i++)
        {
            var own=frame.Private[i];
            if(own.EntityId<=0||!entities.Contains(own.EntityId)||own.EquippedMask!=ordered[i].EquippedMask||own.Score< -48000||own.Score>72000||
                own.Team!=0||own.Round!=0||own.Hunter||own.TeamScore!=0||own.RoundRemainingMs!=0)
                throw new InvalidDataException("Ranked terminal roster mismatch.");
        }
        var scores=frame.Private.Select((view,i)=>new HarnessScore(i+1,view.Score)).ToArray();
        int max=scores.Max(s=>s.Score);
        if(!scores.Where(s=>s.Score==max).Select(s=>s.Slot).SequenceEqual(frame.Winners.OrderBy(s=>s)))
            throw new InvalidDataException("Ranked terminal winners mismatch.");
        return scores;
    }
}

// Separate from IMatchAdmissionClient; never used by the practice admission route.
public interface IRankedWorkerClient
{
    Task<WorkerAllocation?> AllocateAsync(IReadOnlyList<Guid> players,CancellationToken ct);
    Task<WorkerAllocation?> AllocateNextAsync(IReadOnlyList<Guid> candidates,CancellationToken ct);
    Task<WorkerAllocation?> AllocateQueuedAsync(CancellationToken ct);
    Task<bool> MarkReadyAsync(WorkerRunGrant grant,CancellationToken ct);
    Task<WorkerTicket?> IssueTicketAsync(WorkerRunGrant grant,Guid playerId,CancellationToken ct);
    Task<WorkerLoadout?> AdmitAsync(WorkerAllocation allocation,string ticket,CancellationToken ct);
    Task<bool> OpenResumeAsync(WorkerRunGrant grant,Guid player,CancellationToken ct);
    Task<WorkerLoadout?> ResumeAsync(WorkerAllocation allocation,string ticket,CancellationToken ct);
    Task<bool> StartAsync(WorkerRunGrant grant,CancellationToken ct);
    Task<bool> AbortAsync(WorkerRunGrant grant,CancellationToken ct);
    Task<bool> SettleFrameAsync(WorkerAllocation allocation,SceneBridgeFrame frame,CancellationToken ct);
}

public sealed class RankedWorkerClient:IRankedWorkerClient,IDisposable
{
    private const string Prefix="/internal/ranked/";
    private readonly HttpClient http;
    private readonly string key;

    public RankedWorkerClient(IConfiguration configuration)
    {
        key=configuration["RankedWorker:Key"]??"";
        if(key.Length!=64||!key.All(Uri.IsHexDigit)||
            string.Equals(key,configuration["MatchServer:Key"],StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Configure a distinct local ranked worker key.");
        var address=configuration["Harness:Api"]??"http://127.0.0.1:8080";
        if(!Uri.TryCreate(address,UriKind.Absolute,out var uri)||uri.Host!="127.0.0.1"||
            (uri.Scheme!="http"&&uri.Scheme!="https")||uri.AbsolutePath!="/"||
            uri.UserInfo.Length!=0||uri.Query.Length!=0||uri.Fragment.Length!=0)
            throw new InvalidOperationException("Ranked worker API must be a loopback origin.");
        http=new HttpClient(new SocketsHttpHandler{AllowAutoRedirect=false,UseProxy=false})
        {BaseAddress=uri,Timeout=TimeSpan.FromSeconds(5)};
    }

    private async Task<HttpResponseMessage> SendAsync(string route,object body,CancellationToken ct)
    {
        using var request=new HttpRequestMessage(HttpMethod.Post,Prefix+route);
        request.Headers.Add("X-Maskyr-Ranked-Key",key);
        request.Content=JsonContent.Create(body);
        return await http.SendAsync(request,ct);
    }
    private async Task<T?> ReadAsync<T>(string route,object body,CancellationToken ct) where T:class
    {
        using var response=await SendAsync(route,body,ct);
        if(response.StatusCode==HttpStatusCode.Conflict)return null;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(cancellationToken:ct)
            ??throw new InvalidDataException("Empty ranked worker response.");
    }
    private async Task<bool> AckAsync(string route,object body,CancellationToken ct)
    {
        using var response=await SendAsync(route,body,ct);
        if(response.StatusCode==HttpStatusCode.Conflict)return false;
        response.EnsureSuccessStatusCode();
        if(response.StatusCode!=HttpStatusCode.NoContent)throw new InvalidDataException("Unexpected ranked acknowledgement.");
        return true;
    }

    public Task<WorkerAllocation?> AllocateAsync(IReadOnlyList<Guid> players,CancellationToken ct)=>
        AllocatePoolAsync(players,true,ct);

    public Task<WorkerAllocation?> AllocateNextAsync(IReadOnlyList<Guid> candidates,CancellationToken ct)=>
        AllocatePoolAsync(candidates,false,ct);

    public async Task<WorkerAllocation?> AllocateQueuedAsync(CancellationToken ct)
    {
        var allocation=await ReadAsync<WorkerAllocation>("allocate-queued",new{},ct);
        if(allocation is not null)ValidateAllocation(allocation);
        return allocation;
    }

    private static void ValidateAllocation(WorkerAllocation allocation)
    {
        if(allocation.Grant is null||allocation.Grant.MatchId==Guid.Empty||allocation.Grant.Token is not {Length:64}||
            !allocation.Grant.Token.All(Uri.IsHexDigit)||allocation.Grant.ExpiresAt<=DateTimeOffset.UtcNow)
            throw new InvalidDataException("Invalid ranked grant.");
        _=RankedWorkerFrames.Loadouts(allocation.Loadouts);
    }

    private async Task<WorkerAllocation?> AllocatePoolAsync(IReadOnlyList<Guid> players,bool exact,CancellationToken ct)
    {
        if(players is null||players.Count<4||players.Count>16||(exact&&players.Count!=4)||
            players.Any(p=>p==Guid.Empty)||players.Distinct().Count()!=players.Count)
            throw new ArgumentException("Expected a bounded distinct candidate pool.",nameof(players));
        var roster=players.ToArray();
        var allocation=exact?await ReadAsync<WorkerAllocation>("allocate",new{players=roster},ct):
            await ReadAsync<WorkerAllocation>("allocate-next",new{candidates=roster},ct);
        if(allocation is null)return null;
        ValidateAllocation(allocation);
        var selected=allocation.Loadouts.OrderBy(p=>p.Slot).Select(p=>p.PlayerId).ToArray();
        // Candidate selection must preserve supplied priority and never introduce an outside identity.
        var positions=selected.Select(p=>Array.IndexOf(roster,p)).ToArray();
        if(positions.Any(p=>p<0)||!positions.SequenceEqual(positions.OrderBy(p=>p))||
            (exact&&!selected.SequenceEqual(roster)))
            throw new InvalidDataException("Ranked allocation roster mismatch.");
        return allocation;
    }

    public async Task<WorkerTicket?> IssueTicketAsync(WorkerRunGrant grant,Guid playerId,CancellationToken ct)
    {
        var ticket=await ReadAsync<WorkerTicket>("ticket",new{matchId=grant.MatchId,playerId,runToken=grant.Token},ct);
        if(ticket is not null&&(ticket.MatchId!=grant.MatchId||ticket.Token is not {Length:64}||
            !ticket.Token.All(Uri.IsHexDigit)||ticket.ExpiresAt>grant.ExpiresAt||ticket.ExpiresAt<=DateTimeOffset.UtcNow))
            throw new InvalidDataException("Invalid ranked ticket.");
        return ticket;
    }
    public async Task<WorkerLoadout?> AdmitAsync(WorkerAllocation allocation,string ticket,CancellationToken ct)
    {
        return await ReadPinAsync("admit",allocation,ticket,ct);
    }
    public Task<WorkerLoadout?> ResumeAsync(WorkerAllocation allocation,string ticket,CancellationToken ct)=>
        ReadPinAsync("resume",allocation,ticket,ct);

    public Task<bool> OpenResumeAsync(WorkerRunGrant grant,Guid player,CancellationToken ct)=>
        AckAsync("resume-open",new{matchId=grant.MatchId,playerId=player,runToken=grant.Token},ct);

    private async Task<WorkerLoadout?> ReadPinAsync(string route,WorkerAllocation allocation,string ticket,CancellationToken ct)
    {
        var grant=allocation.Grant;
        var pin=await ReadAsync<WorkerLoadout>(route,new{matchId=grant.MatchId,ticket,runToken=grant.Token},ct);
        if(pin is null)return null;
        var original=allocation.Loadouts.SingleOrDefault(p=>p.Slot==pin.Slot);
        if(original is null||original.PlayerId!=pin.PlayerId||original.PolicyVersion!=pin.PolicyVersion||
            original.CharacterId!=pin.CharacterId||pin.Skills is null||!original.Skills.SequenceEqual(pin.Skills))
            throw new InvalidDataException("Ranked admission pin differs from allocation.");
        return pin;
    }
    public Task<bool> MarkReadyAsync(WorkerRunGrant grant,CancellationToken ct)=>
        AckAsync("ready",new{matchId=grant.MatchId,runToken=grant.Token},ct);
    public Task<bool> StartAsync(WorkerRunGrant grant,CancellationToken ct)=>
        AckAsync("start",new{matchId=grant.MatchId,runToken=grant.Token},ct);
    public Task<bool> AbortAsync(WorkerRunGrant grant,CancellationToken ct)=>
        AckAsync("abort",new{matchId=grant.MatchId,runToken=grant.Token},ct);
    public Task<bool> SettleFrameAsync(WorkerAllocation allocation,SceneBridgeFrame frame,CancellationToken ct)
    {
        var scores=RankedWorkerFrames.TerminalScores(frame,RankedWorkerFrames.Loadouts(allocation.Loadouts));
        return AckAsync("settle",new{matchId=allocation.Grant.MatchId,runToken=allocation.Grant.Token,terminalTick=frame.Tick,scores},ct);
    }
    public void Dispose()=>http.Dispose();
}

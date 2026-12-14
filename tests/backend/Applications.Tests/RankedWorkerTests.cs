using System.Net;
using System.Net.Http.Json;
using Game.Maskyr.Business.Progression;
using Game.Maskyr.Domains.Matchmaking;
using Game.Maskyr.Domains.Progression;
using Game.Maskyr.MatchHarness;
using Maskyr.Rules;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Game.Maskyr.Applications.Tests;

public sealed class RankedWorkerTests
{
    private static readonly string Key=new('A',64),PracticeKey=new('B',64),RunToken=new('C',64),Ticket=new('D',64);
    private const string Prefix="/internal/ranked/";
    private static WebApplicationFactory<Program> Factory(Ports ports,string environment="Development",bool enabled=true)=>
        new WebApplicationFactory<Program>().WithWebHostBuilder(b=>
        {
            b.UseEnvironment(environment);
            b.UseSetting("RankedWorker:Enabled",enabled?"true":"false");
            b.UseSetting("RankedWorker:Key",Key);
            b.UseSetting("MatchServer:Key",PracticeKey);
            b.ConfigureTestServices(s=>
            {
                s.RemoveAll<IRankedAllocator>();s.AddSingleton<IRankedAllocator>(ports);
                s.RemoveAll<IRankedCandidateAllocator>();s.AddSingleton<IRankedCandidateAllocator>(ports);
                s.RemoveAll<IRankedTicketDelivery>();s.AddSingleton<IRankedTicketDelivery>(ports);
                s.RemoveAll<IRankedRunStore>();s.AddSingleton<IRankedRunStore>(ports);
                s.RemoveAll<IRankedRunSettlement>();s.AddSingleton<IRankedRunSettlement>(ports);
            });
        });

    [Theory]
    [InlineData("Development",false)]
    [InlineData("Production",true)]
    public async Task RankedRoutesAreAbsentUnlessExplicitLocalOptIn(string environment,bool enabled)
    {
        var ports=new Ports();
        using var factory=Factory(ports,environment,enabled);
        using var client=factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Maskyr-Ranked-Key",Key);
        using var response=await client.PostAsJsonAsync(Prefix+"start",new{matchId=ports.Match,runToken=RunToken});
        Assert.Equal(HttpStatusCode.NotFound,response.StatusCode);
        Assert.Equal(0,ports.Calls);
    }

    [Theory]
    [InlineData("allocate")]
    [InlineData("allocate-next")]
    [InlineData("allocate-queued")]
    [InlineData("ready")]
    [InlineData("ticket")]
    [InlineData("admit")]
    [InlineData("start")]
    [InlineData("settle")]
    [InlineData("abort")]
    public async Task PracticeCredentialCannotReachRankedPorts(string route)
    {
        var ports=new Ports();
        using var factory=Factory(ports);
        using var client=factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Maskyr-Server-Key",PracticeKey);
        client.DefaultRequestHeaders.Add("X-Maskyr-Ranked-Key",PracticeKey);
        using var response=await client.PostAsJsonAsync(Prefix+route,new{matchId=ports.Match,playerId=ports.Players[0],
            players=ports.Players,candidates=ports.Players,runToken=RunToken,ticket=Ticket,terminalTick=14400,scores=Scores()});
        Assert.Equal(HttpStatusCode.Unauthorized,response.StatusCode);
        Assert.Equal(0,ports.Calls);
        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    [Fact]
    public async Task TrustedWorkerContractUsesScopedProofAndNoPublicRoute()
    {
        var ports=new Ports();
        using var factory=Factory(ports);
        using var client=factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Maskyr-Ranked-Key",Key);
        using var allocation=await client.PostAsJsonAsync(Prefix+"allocate",new{players=ports.Players});
        allocation.EnsureSuccessStatusCode();
        Assert.True(allocation.Headers.CacheControl?.NoStore);
        var grant=Assert.IsType<RankedAllocation>(await allocation.Content.ReadFromJsonAsync<RankedAllocation>());
        Assert.Equal(ports.Match,grant.Grant.MatchId);
        using var ticket=await client.PostAsJsonAsync(Prefix+"ticket",new{matchId=ports.Match,playerId=ports.Players[0],runToken=RunToken});
        ticket.EnsureSuccessStatusCode();
        Assert.Equal(Ticket,(await ticket.Content.ReadFromJsonAsync<AdmissionTicket>())!.Token);
        using var admission=await client.PostAsJsonAsync(Prefix+"admit",new{matchId=ports.Match,ticket=Ticket,runToken=RunToken});
        admission.EnsureSuccessStatusCode();
        Assert.Equal(1,(await admission.Content.ReadFromJsonAsync<RankedLoadout>())!.Slot);
        using var wrong=await client.PostAsJsonAsync(Prefix+"start",new{matchId=ports.Match,runToken=Key});
        Assert.Equal(HttpStatusCode.Conflict,wrong.StatusCode);
        using var start=await client.PostAsJsonAsync(Prefix+"start",new{matchId=ports.Match,runToken=RunToken});
        Assert.Equal(HttpStatusCode.NoContent,start.StatusCode);
        using var bad=await client.PostAsJsonAsync(Prefix+"settle",new{matchId=ports.Match,runToken=RunToken,terminalTick=14399,scores=Scores()});
        Assert.Equal(HttpStatusCode.BadRequest,bad.StatusCode);
        using var settled=await client.PostAsJsonAsync(Prefix+"settle",new{matchId=ports.Match,runToken=RunToken,terminalTick=14400,scores=Scores()});
        Assert.Equal(HttpStatusCode.NoContent,settled.StatusCode);
        using var abort=await client.PostAsJsonAsync(Prefix+"abort",new{matchId=ports.Match,runToken=RunToken});
        Assert.Equal(HttpStatusCode.NoContent,abort.StatusCode);
        using var publicRoute=await client.PostAsJsonAsync("/api/matchmaking/ranked",new{});
        Assert.Equal(HttpStatusCode.NotFound,publicRoute.StatusCode);
        Assert.Equal(7,ports.Calls);
    }

    [Fact]
    public async Task CandidateAllocatorUsesMachineBoundaryAndRejectsMalformedPools()
    {
        var ports=new Ports();
        using var factory=Factory(ports);
        using var client=factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Maskyr-Ranked-Key",Key);
        using var invalid=await client.PostAsJsonAsync(Prefix+"allocate-next",new{candidates=Enumerable.Repeat(ports.Players[0],4)});
        Assert.Equal(HttpStatusCode.BadRequest,invalid.StatusCode);
        Assert.Equal(0,ports.Calls);
        var candidates=new[]{Guid.NewGuid()}.Concat(ports.Players).ToArray();
        using var next=await client.PostAsJsonAsync(Prefix+"allocate-next",new{candidates});
        next.EnsureSuccessStatusCode();
        Assert.True(next.Headers.CacheControl?.NoStore);
        var allocation=Assert.IsType<RankedAllocation>(await next.Content.ReadFromJsonAsync<RankedAllocation>());
        Assert.Equal(ports.Players,allocation.Loadouts.Select(p=>p.PlayerId));
        Assert.Equal(1,ports.Calls);
    }

    [Fact]
    public void RestrictedFrameAdapterRejectsPracticeAndNonterminalFrames()
    {
        var players=Enumerable.Range(1,4).Select(_=>Guid.NewGuid()).ToArray();
        var pins=players.Select((p,i)=>new WorkerLoadout(i+1,p,"alpha-v1","noble",new[]{"smoke"})).Reverse().ToArray();
        var loadouts=RankedWorkerFrames.Loadouts(pins);
        Assert.Equal(new[]{1,2,3,4},loadouts.Select(p=>p.Slot));
        Assert.All(loadouts,p=>Assert.Equal(2,p.EquippedMask));
        Assert.Throws<ArgumentException>(()=>RankedWorkerFrames.Loadouts(pins.Take(3).ToArray()));
        Assert.Throws<ArgumentException>(()=>RankedWorkerFrames.Loadouts(pins.Select(p=>p with {PlayerId=players[0]}).ToArray()));
        var own=Enumerable.Range(1,4).Select(i=>new ArenaPrivate(i,0,i*10,0,0,0,true,equippedMask:2)).ToArray();
        var entities=own.Select(p=>new ArenaEntity(p.EntityId,0,0,0,0,1,0,true)).ToArray();
        var frame=new SceneBridgeFrame(14400,0,entities,own,[],[4]);
        Assert.Equal(new[]{10,20,30,40},RankedWorkerFrames.TerminalScores(frame,loadouts).Select(x=>x.Score));
        Assert.Throws<InvalidDataException>(()=>RankedWorkerFrames.TerminalScores(new SceneBridgeFrame(14399,0,entities,own,[],[4]),loadouts));
        Assert.Throws<InvalidDataException>(()=>RankedWorkerFrames.TerminalScores(new SceneBridgeFrame(14400,0,entities,own,[],[1]),loadouts));
        Assert.Throws<InvalidDataException>(()=>RankedWorkerFrames.TerminalScores(new SceneBridgeFrame(14400,0,[],own,[],[4]),loadouts));
        own[0]=new ArenaPrivate(1,0,10,0,0,0,true);
        Assert.Throws<InvalidDataException>(()=>RankedWorkerFrames.TerminalScores(frame,loadouts));
    }

    [Fact]
    public void ActualPortableArenaTerminalFrameCanBeProjectedWithoutFabricatingScores()
    {
        var pins=Enumerable.Range(1,4).Select(i=>ArenaLoadout.FromIds(i,"noble",new[]{"smoke"})).ToArray();
        var arena=new AuthoritativeArena(new[]{1,2,3,4},0,123,480,new FlatArenaWorld(),PracticeModeCatalog.Deathmatch,pins);
        while(!arena.Finished&&arena.Tick<RankedWorkerFrames.TerminalTick)arena.Step();
        Assert.True(arena.Finished);
        var frame=SceneBridgeFrame.Capture(arena);
        var scores=RankedWorkerFrames.TerminalScores(frame,pins);
        Assert.Equal(new[]{1,2,3,4},scores.Select(x=>x.Slot));
        Assert.Equal(frame.Private.Select(x=>x.Score),scores.Select(x=>x.Score));
        Assert.All(scores,x=>Assert.Equal(0,x.Score));
    }

    [Fact]
    public async Task ReadyRequiresScopedProofAndOwnTicketRequiresPlayerAuthentication()
    {
        var ports=new Ports();
        using var factory=Factory(ports);
        using var client=factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Maskyr-Ranked-Key",Key);
        using var wrong=await client.PostAsJsonAsync(Prefix+"ready",new{matchId=ports.Match,runToken=Key});
        Assert.Equal(HttpStatusCode.Conflict,wrong.StatusCode);
        using var ready=await client.PostAsJsonAsync(Prefix+"ready",new{matchId=ports.Match,runToken=RunToken});
        Assert.Equal(HttpStatusCode.NoContent,ready.StatusCode);
        using var anonymous=await client.PostAsync("/api/players/me/ranked-ticket",null);
        Assert.Equal(HttpStatusCode.Unauthorized,anonymous.StatusCode);
        Assert.Equal(2,ports.Calls);
    }

    private static RankedScore[] Scores()=>[new(1,100),new(2,50),new(3,0),new(4,-100)];
    private sealed class Ports:IRankedAllocator,IRankedCandidateAllocator,IRankedRunStore,IRankedRunSettlement,IRankedTicketDelivery
    {
        public readonly Guid Match=Guid.NewGuid();
        public readonly Guid[] Players=Enumerable.Range(1,4).Select(_=>Guid.NewGuid()).ToArray();
        public int Calls;
        private RankedLoadout Pin(int i)=>new(i+1,Players[i],"alpha-v1","noble",["smoke"]);
        public Task<RankedAllocation?> AllocateAsync(IReadOnlyList<Guid> players,CancellationToken ct)
        {Calls++;return Task.FromResult<RankedAllocation?>(new(new(Match,RunToken,DateTimeOffset.UtcNow.AddMinutes(15)),Enumerable.Range(0,4).Select(Pin).ToArray()));}
        public Task<RankedAllocation?> AllocateNextAsync(IReadOnlyList<Guid> candidates,CancellationToken ct)=>
            AllocateAsync(candidates,ct);
        public Task<RankedAllocation?> AllocateQueuedAsync(CancellationToken ct)=>AllocateAsync(Players,ct);
        public Task<bool> MarkReadyAsync(Guid matchId,string token,CancellationToken ct)
        {Calls++;return Task.FromResult(matchId==Match&&token==RunToken);}
        public Task<AdmissionTicket?> ClaimOwnTicketAsync(Guid playerId,CancellationToken ct)=>throw new NotSupportedException();
        public Task<AdmissionTicket?> IssueTicketAsync(Guid matchId,Guid playerId,string runToken,CancellationToken ct)
        {Calls++;return Task.FromResult<AdmissionTicket?>(matchId==Match&&runToken==RunToken?new(Match,Ticket,DateTimeOffset.UtcNow.AddSeconds(45)):null);}
        public Task<RankedLoadout?> AdmitAsync(Guid matchId,string ticket,string runToken,CancellationToken ct)
        {Calls++;return Task.FromResult<RankedLoadout?>(matchId==Match&&ticket==Ticket&&runToken==RunToken?Pin(0):null);}
        public Task<RankedRunGrant?> IssueAsync(Guid matchId,CancellationToken ct)=>throw new NotSupportedException();
        public Task<bool> StartAsync(Guid matchId,string token,CancellationToken ct){Calls++;return Task.FromResult(matchId==Match&&token==RunToken);}
        public Task<bool> AbortAsync(Guid matchId,string token,CancellationToken ct){Calls++;return Task.FromResult(matchId==Match&&token==RunToken);}
        public Task<int> ReconcileExpiredAsync(int limit,CancellationToken ct)=>throw new NotSupportedException();
        public Task<IReadOnlyList<RankedAward>> SettleRunAsync(Guid matchId,string token,int terminalTick,IReadOnlyList<RankedScore> scores,CancellationToken ct)
        {
            Calls++;
            if(matchId!=Match||token!=RunToken||terminalTick!=14400)throw new InvalidOperationException();
            Assert.Equal(Scores(),scores.ToArray());
            return Task.FromResult<IReadOnlyList<RankedAward>>([]);
        }
    }

    [Theory]
    [InlineData(false,false,HttpStatusCode.Unauthorized)]
    [InlineData(false,true,HttpStatusCode.Unauthorized)]
    [InlineData(true,false,HttpStatusCode.BadRequest)]
    [InlineData(true,true,HttpStatusCode.RequestEntityTooLarge)]
    public async Task MachineAuthenticationPrecedesBodyBindingAndSizeChecks(bool authorized,bool oversized,HttpStatusCode expected)
    {
        var ports=new Ports();
        using var factory=Factory(ports);
        using var client=factory.CreateClient();
        if(authorized)client.DefaultRequestHeaders.Add("X-Maskyr-Ranked-Key",Key);
        using var content=new StringContent(oversized?new string('x',4097):"{",System.Text.Encoding.UTF8,"application/json");
        using var response=await client.PostAsync(Prefix+"start",content);
        Assert.Equal(expected,response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal(0,ports.Calls);
    }

    [Fact]
    public async Task AuthorizedUnknownLengthOversizedBodyIsRejectedBeforePortInvocation()
    {
        var ports=new Ports();
        using var factory=Factory(ports);
        using var client=factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Maskyr-Ranked-Key",Key);
        using var request=new HttpRequestMessage(HttpMethod.Post,Prefix+"allocate-queued");
        request.Content=new StreamingBody(4097);
        using var response=await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge,response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal(0,ports.Calls);
    }

    [Fact]
    public async Task BrowserOriginIsRejectedEvenWithMachineKey()
    {
        var ports=new Ports();
        using var factory=Factory(ports);
        using var client=factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Maskyr-Ranked-Key",Key);
        client.DefaultRequestHeaders.Add("Origin","https://example.invalid");
        using var response=await client.PostAsync(Prefix+"allocate-queued",null);
        Assert.Equal(HttpStatusCode.Unauthorized,response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal(0,ports.Calls);
    }

    private sealed class StreamingBody:HttpContent
    {
        private readonly int size;
        public StreamingBody(int size){this.size=size;Headers.ContentType=new("application/json");}
        protected override bool TryComputeLength(out long length){length=0;return false;}
        protected override Task SerializeToStreamAsync(Stream stream,TransportContext? context)=>
            stream.WriteAsync(new byte[size],0,size);
    }

}

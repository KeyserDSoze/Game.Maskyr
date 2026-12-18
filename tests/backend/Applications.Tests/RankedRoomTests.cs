using System.Net;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text.Json;
using Game.Maskyr.MatchHarness;
using Maskyr.Rules;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Game.Maskyr.Applications.Tests;

public sealed class RankedRoomTests
{
    [Fact]
    public void StartAcknowledgementGatesTicksAndSettlementAcknowledgementGatesFinish()
    {
        var clock=new Clock();
        var client=new Worker(clock);
        var simulation=new Simulation(client.Allocation);
        using var room=new RankedMatchRoom(client.Allocation,client,()=>simulation,clock);
        var peers=client.Allocation.Loadouts.Select(pin=>Assert.IsType<MatchPeer>(room.Attach(pin))).ToArray();
        room.Step();
        Assert.Equal(0,simulation.Steps);
        Assert.Equal(1,client.Starts);
        room.Step();
        Assert.Equal(0,simulation.Steps);
        client.Start.SetResult(true);
        room.Step();
        Assert.Equal(0,simulation.Steps);
        room.Step();
        Assert.Equal(1,simulation.Steps);
        // Fake simulation jumps to a terminal frame; the real-time gate still prevents settlement.
        Assert.Equal(0,client.Settles);
        clock.Advance(TimeSpan.FromSeconds(479));
        room.Step();
        Assert.Equal(0,client.Settles);
        clock.Advance(TimeSpan.FromSeconds(1));
        room.Step();
        Assert.Equal(1,client.Settles);
        room.Detach(peers[0]);
        Assert.False(room.TryAbort());
        Assert.Equal("settling",room.Status.State);
        Assert.Equal(4,room.Status.Admitted);
        Assert.Equal(3,room.Status.Connected);
        Assert.Equal(0,client.Aborts);
        Assert.False(peers[1].Frames.Reader.Completion.IsCompleted);
        client.Settle.SetResult(true);
        room.Step();
        Assert.Equal("finished",room.State);
        Assert.False(room.TryAbort());
        Assert.Equal(1,client.Settles);
        Assert.Equal(0,client.Aborts);
        Assert.True(simulation.Disposed);
        Assert.Contains(Drain(peers[1]),f=>f.State=="finished"&&f.Outcome=="draw");
    }

    [Fact]
    public void DisconnectBeforeTerminalAbortsAndCannotRestart()
    {
        var clock=new Clock();
        var client=new Worker(clock);
        var simulation=new Simulation(client.Allocation);
        using var room=new RankedMatchRoom(client.Allocation,client,()=>simulation,clock);
        var first=Assert.IsType<MatchPeer>(room.Attach(client.Allocation.Loadouts[0]));
        Assert.Null(room.Attach(client.Allocation.Loadouts[0]));
        Assert.Null(room.Attach(client.Allocation.Loadouts[1] with {CharacterId="phantom"}));
        Assert.Equal(1,room.Status.Admitted);
        Assert.Equal(1,room.Status.Connected);
        Assert.True(room.TryAbort());
        room.Detach(first);
        Assert.True(room.TryAbort());
        Assert.Equal("aborted",room.State);
        Assert.Equal(1,client.Aborts);
        Assert.Null(room.Attach(client.Allocation.Loadouts[1]));
        Assert.Equal(0,client.Settles);
    }

    [Fact]
    public async Task RankedReconnectRetainsSlotAndRejectsOldPeerAndSecondDisconnect()
    {
        var clock=new Clock();var worker=new Worker(clock);worker.Start.SetResult(true);
        var simulation=new Simulation(worker.Allocation){TerminalAfter=100};
        using var room=new RankedMatchRoom(worker.Allocation,worker,()=>simulation,clock,true);
        var peers=worker.Allocation.Loadouts.Select(pin=>Assert.IsType<MatchPeer>(room.Attach(pin))).ToArray();
        room.Step();room.Step();
        room.Detach(peers[0]);
        Assert.Equal("running",room.State);Assert.Equal(3,room.Status.Connected);
        Assert.Equal(1,worker.ResumeOpens);
        Assert.Equal(new[]{1},simulation.DiscardedSlots);
        room.Step();Assert.Equal(1,simulation.Steps);
        var resumed=Assert.IsType<MatchPeer>(await room.AdmitAsync(new string('D',64),CancellationToken.None));
        Assert.Equal(1,resumed.Slot);Assert.NotSame(peers[0],resumed);
        Assert.Equal(4,room.Status.Connected);Assert.Equal(4,room.Status.Admitted);
        room.Submit(peers[0],new ArenaInput(1,1,0,true));
        Assert.Equal(0,simulation.Submissions);
        room.Submit(resumed,new ArenaInput(2,1,0,false));
        Assert.Equal(1,simulation.Submissions);
        Assert.Null(await room.AdmitAsync(new string('D',64),CancellationToken.None));
        room.Detach(peers[0]);Assert.Equal(4,room.Status.Connected);
        Assert.Equal(new[]{1},simulation.DiscardedSlots);
        room.Detach(resumed);Assert.Equal("aborted",room.State);Assert.Equal(1,worker.Aborts);
    }

    [Fact]
    public void RankedReconnectExpiresAtMonotonicDeadlineAndTerminalCanSettle()
    {
        var clock=new Clock();var worker=new Worker(clock);worker.Start.SetResult(true);
        var simulation=new Simulation(worker.Allocation){TerminalAfter=100};
        using(var room=new RankedMatchRoom(worker.Allocation,worker,()=>simulation,clock,true))
        {
            var peers=worker.Allocation.Loadouts.Select(pin=>Assert.IsType<MatchPeer>(room.Attach(pin))).ToArray();
            room.Step();room.Step();room.Detach(peers[0]);
            clock.Advance(TimeSpan.FromSeconds(15));room.Step();
            Assert.Equal("aborted",room.State);Assert.Equal(1,worker.Aborts);
        }
        var second=new Worker(clock);second.Start.SetResult(true);
        var final=new Simulation(second.Allocation);
        using var terminal=new RankedMatchRoom(second.Allocation,second,()=>final,clock,true);
        var attached=second.Allocation.Loadouts.Select(pin=>Assert.IsType<MatchPeer>(terminal.Attach(pin))).ToArray();
        terminal.Step();terminal.Step();terminal.Detach(attached[0]);terminal.Step();
        Assert.Equal("settling",terminal.State);
        clock.Advance(TimeSpan.FromSeconds(480));terminal.Step();
        Assert.Equal(1,second.Settles);Assert.Equal(0,second.Aborts);
    }

    [Fact]
    public void RejectedSettlementIsUnconfirmedAndNeverSendsAbort()
    {
        var clock=new Clock();
        var client=new Worker(clock);
        client.Start.SetResult(true);
        client.Settle.SetResult(false);
        var simulation=new Simulation(client.Allocation);
        using var room=new RankedMatchRoom(client.Allocation,client,()=>simulation,clock);
        foreach(var pin in client.Allocation.Loadouts)Assert.NotNull(room.Attach(pin));
        room.Step();room.Step();room.Step();
        clock.Advance(TimeSpan.FromSeconds(480));
        room.Step();room.Step();
        Assert.Equal("unconfirmed",room.State);
        Assert.Equal(1,client.Settles);
        Assert.Equal(0,client.Aborts);
    }

    [Fact]
    public void TransientSettlementFailureRetriesSameFrameAndLateAcknowledgementWins()
    {
        var clock=new Clock();
        var client=new Worker(clock);
        client.Start.SetResult(true);
        client.SettlementReplies.Enqueue(Task.FromException<bool>(new HttpRequestException("test transport interruption")));
        var simulation=new Simulation(client.Allocation);
        using var room=new RankedMatchRoom(client.Allocation,client,()=>simulation,clock);
        foreach(var pin in client.Allocation.Loadouts)Assert.NotNull(room.Attach(pin));
        room.Step();room.Step();room.Step();
        clock.Advance(TimeSpan.FromSeconds(480));
        room.Step();room.Step();
        Assert.Equal(1,client.Settles);
        clock.Advance(TimeSpan.FromMilliseconds(499));room.Step();
        Assert.Equal(1,client.Settles);
        clock.Advance(TimeSpan.FromMilliseconds(1));room.Step();
        Assert.Equal(2,client.Settles);
        var submitted=client.SubmittedFrames.ToArray();
        Assert.Same(submitted[0],submitted[1]);
        clock.Advance(room.ExpiresAt-clock.GetUtcNow());
        client.Settle.SetResult(true);
        room.Step();
        Assert.Equal("finished",room.State);
        Assert.Equal(0,client.Aborts);
    }

    [Fact]
    public void InvalidInitialAppearanceAndAdmissionExpiryNeverStartSimulation()
    {
        var clock=new Clock();
        var client=new Worker(clock);
        var simulation=new Simulation(client.Allocation){InitialAppearance=1};
        using(var room=new RankedMatchRoom(client.Allocation,client,()=>simulation,clock))
        {
            foreach(var pin in client.Allocation.Loadouts)Assert.NotNull(room.Attach(pin));
            room.Step();
            Assert.Equal("aborted",room.State);
            Assert.Equal(0,client.Starts);
            Assert.Equal(0,simulation.Steps);
        }
        var second=new Worker(clock);
        using var expired=new RankedMatchRoom(second.Allocation,second,()=>new Simulation(second.Allocation),clock);
        Assert.NotNull(expired.Attach(second.Allocation.Loadouts[0]));
        clock.Advance(TimeSpan.FromMinutes(2));expired.Step();
        Assert.Equal("aborted",expired.State);
        Assert.Equal(1,second.Aborts);
        Assert.Equal(0,second.Starts);
    }

    [Theory]
    [InlineData("Development",false)]
    [InlineData("Testing",true)]
    public async Task RankedOperatorRoutesAreAbsentWithoutDevelopmentOptIn(string environment,bool enabled)
    {
        using var factory=new WebApplicationFactory<HarnessProgram>().WithWebHostBuilder(b=>
        {
            b.UseEnvironment(environment);
            b.UseSetting("RankedWorker:Enabled",enabled?"true":"false");
            b.UseSetting("RankedWorker:Key",new string('A',64));
            b.ConfigureTestServices(s=>
            {
                s.RemoveAll<IMatchAdmissionClient>();s.AddSingleton<IMatchAdmissionClient>(new Practice());
            });
        });
        using var client=factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Maskyr-Ranked-Key",new string('A',64));
        using var response=await client.PostAsJsonAsync("/internal/ranked/rooms",new{players=Array.Empty<Guid>()});
        Assert.Equal(HttpStatusCode.NotFound,response.StatusCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OptInSocketUsesTicketOnlyAndNeverPracticeAdmission(bool reconnect)
    {
        var clock=new Clock();
        var worker=new Worker(clock);
        var practice=new Practice();
        using var factory=new WebApplicationFactory<HarnessProgram>().WithWebHostBuilder(b=>
        {
            b.UseEnvironment("Development");
            b.UseSetting("RankedWorker:Enabled","true");
            b.UseSetting("RankedWorker:ReconnectEnabled",reconnect?"true":"false");
            b.UseSetting("RankedWorker:Key",new string('A',64));
            b.UseSetting("MatchServer:Key",new string('B',64));
            b.ConfigureTestServices(s=>
            {
                s.RemoveAll<IRankedWorkerClient>();s.AddSingleton<IRankedWorkerClient>(worker);
                s.RemoveAll<IMatchAdmissionClient>();s.AddSingleton<IMatchAdmissionClient>(practice);
            });
        });
        using var client=factory.CreateClient();
        using var denied=await client.PostAsJsonAsync("/internal/ranked/rooms",new{players=worker.Allocation.Loadouts.Select(p=>p.PlayerId)});
        Assert.Equal(HttpStatusCode.Unauthorized,denied.StatusCode);
        client.DefaultRequestHeaders.Add("X-Maskyr-Ranked-Key",new string('A',64));
        using var created=await client.PostAsJsonAsync("/internal/ranked/rooms",new{players=worker.Allocation.Loadouts.Select(p=>p.PlayerId)});
        created.EnsureSuccessStatusCode();
        var payload=await created.Content.ReadAsStringAsync();
        Assert.DoesNotContain(worker.Allocation.Grant.Token,payload);
        Assert.DoesNotContain("loadouts",payload);
        using var status=await client.GetAsync($"/internal/ranked/rooms/{worker.Allocation.Grant.MatchId}");
        status.EnsureSuccessStatusCode();
        var statusJson=await status.Content.ReadAsStringAsync();
        Assert.DoesNotContain(worker.Allocation.Grant.Token,statusJson);
        Assert.DoesNotContain("loadouts",statusJson);
        using(var json=JsonDocument.Parse(statusJson))
        {
            Assert.Equal("waiting",json.RootElement.GetProperty("state").GetString());
            Assert.Equal(0,json.RootElement.GetProperty("admitted").GetInt32());
        }
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var ct=timeout.Token;
        var sockets=new List<WebSocket>();
        string? originalTicket=null;
        try
        {
            foreach(var pin in worker.Allocation.Loadouts)
            {
                using var ticketResponse=await client.PostAsJsonAsync("/internal/ranked/rooms/ticket",new{matchId=worker.Allocation.Grant.MatchId,playerId=pin.PlayerId},ct);
                ticketResponse.EnsureSuccessStatusCode();
                var ticket=Assert.IsType<WorkerTicket>(await ticketResponse.Content.ReadFromJsonAsync<WorkerTicket>(cancellationToken:ct));
                if(pin.Slot==1)originalTicket=ticket.Token;
                var socket=await factory.Server.CreateWebSocketClient().ConnectAsync(new Uri($"ws://localhost/ranked/match/{ticket.MatchId}"),ct);
                sockets.Add(socket);
                await socket.SendAsync(new ArraySegment<byte>(JsonSerializer.SerializeToUtf8Bytes(new{version=1,ticket=ticket.Token})),WebSocketMessageType.Text,true,ct);
            }
            worker.Start.TrySetResult(true);
            var frame=await Until(sockets[0],"running",ct);
            Assert.Equal(2,frame.GetProperty("self").GetProperty("equippedMask").GetInt32());
            Assert.DoesNotContain(worker.Allocation.Grant.Token,frame.GetRawText());
            Assert.Equal(0,practice.Admissions);
            int originalEntity=frame.GetProperty("self").GetProperty("entityId").GetInt32();
            await sockets[0].CloseOutputAsync(WebSocketCloseStatus.NormalClosure,"test",ct);
            if(reconnect)
            {
                while(Volatile.Read(ref worker.ResumeOpens)==0)await Task.Delay(20,ct);
                // The original ticket cannot enter a running room.
                using(var replay=await factory.Server.CreateWebSocketClient().ConnectAsync(new Uri($"ws://localhost/ranked/match/{worker.Allocation.Grant.MatchId}"),ct))
                {
                    await replay.SendAsync(new ArraySegment<byte>(JsonSerializer.SerializeToUtf8Bytes(new{version=1,ticket=originalTicket})),WebSocketMessageType.Text,true,ct);
                    var close=await replay.ReceiveAsync(new ArraySegment<byte>(new byte[2048]),ct);
                    Assert.Equal(WebSocketMessageType.Close,close.MessageType);
                    Assert.Equal(WebSocketCloseStatus.PolicyViolation,close.CloseStatus);
                }
                var recovered=await factory.Server.CreateWebSocketClient().ConnectAsync(new Uri($"ws://localhost/ranked/match/{worker.Allocation.Grant.MatchId}"),ct);
                sockets.Add(recovered);
                await recovered.SendAsync(new ArraySegment<byte>(JsonSerializer.SerializeToUtf8Bytes(new{version=1,ticket=new string('D',64)})),WebSocketMessageType.Text,true,ct);
                var resumed=await Until(recovered,"running",ct);
                Assert.Equal(originalEntity,resumed.GetProperty("self").GetProperty("entityId").GetInt32());
                Assert.Equal(2,resumed.GetProperty("self").GetProperty("equippedMask").GetInt32());
                Assert.DoesNotContain(worker.Allocation.Grant.Token,resumed.GetRawText());
                Assert.Equal(0,worker.Aborts);
                await recovered.CloseOutputAsync(WebSocketCloseStatus.NormalClosure,"test",ct);
            }
            await Until(sockets[1],"aborted",ct);
            Assert.Equal(1,worker.Aborts);
            Assert.Equal(0,worker.Settles);
            using var cancel=await client.PostAsJsonAsync("/internal/ranked/rooms/abort",new{matchId=worker.Allocation.Grant.MatchId},ct);
            Assert.Equal(HttpStatusCode.NoContent,cancel.StatusCode);
            Assert.Equal(1,worker.Aborts);
        }
        finally{foreach(var socket in sockets){socket.Abort();socket.Dispose();}}
    }

    [Theory]
    [InlineData("next")]
    [InlineData("queue")]
    public async Task OperatorCandidateRoomReturnsSelectedIdsWithoutRunProof(string route)
    {
        var clock=new Clock();
        var worker=new Worker(clock);
        using var factory=new WebApplicationFactory<HarnessProgram>().WithWebHostBuilder(b=>
        {
            b.UseEnvironment("Development");
            b.UseSetting("RankedWorker:Enabled","true");
            b.UseSetting("RankedWorker:Key",new string('A',64));
            b.UseSetting("MatchServer:Key",new string('B',64));
            b.ConfigureTestServices(s=>
            {
                s.RemoveAll<IRankedWorkerClient>();s.AddSingleton<IRankedWorkerClient>(worker);
                s.RemoveAll<IMatchAdmissionClient>();s.AddSingleton<IMatchAdmissionClient>(new Practice());
            });
        });
        using var client=factory.CreateClient();
        var candidates=new[]{Guid.NewGuid()}.Concat(worker.Allocation.Loadouts.Select(p=>p.PlayerId)).ToArray();
        using var denied=await client.PostAsJsonAsync("/internal/ranked/rooms/"+route,new{candidates});
        Assert.Equal(HttpStatusCode.Unauthorized,denied.StatusCode);
        client.DefaultRequestHeaders.Add("X-Maskyr-Ranked-Key",new string('A',64));
        using var response=await client.PostAsJsonAsync("/internal/ranked/rooms/"+route,new{candidates});
        response.EnsureSuccessStatusCode();
        Assert.True(response.Headers.CacheControl?.NoStore);
        string payload=await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain(worker.Allocation.Grant.Token,payload);
        Assert.DoesNotContain("loadouts",payload);
        Assert.Equal(route=="queue"?1:0,worker.ReadyCalls);
        using var json=JsonDocument.Parse(payload);
        Assert.Equal(worker.Allocation.Loadouts.Select(p=>p.PlayerId),
            json.RootElement.GetProperty("players").EnumerateArray().Select(p=>p.GetGuid()));
    }

    [Fact]
    public async Task FailedReadyAcknowledgementAbortsQueuedRoom()
    {
        var clock=new Clock();var worker=new Worker(clock){AcceptReady=false};
        using var factory=new WebApplicationFactory<HarnessProgram>().WithWebHostBuilder(b=>
        {
            b.UseEnvironment("Development");b.UseSetting("RankedWorker:Enabled","true");
            b.UseSetting("RankedWorker:Key",new string('A',64));b.UseSetting("MatchServer:Key",new string('B',64));
            b.ConfigureTestServices(s=>
            {
                s.RemoveAll<IRankedWorkerClient>();s.AddSingleton<IRankedWorkerClient>(worker);
                s.RemoveAll<IMatchAdmissionClient>();s.AddSingleton<IMatchAdmissionClient>(new Practice());
            });
        });
        using var client=factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Maskyr-Ranked-Key",new string('A',64));
        using var response=await client.PostAsync("/internal/ranked/rooms/queue",null);
        Assert.Equal(HttpStatusCode.Conflict,response.StatusCode);
        Assert.Equal(1,worker.ReadyCalls);Assert.Equal(1,worker.Aborts);
        using var status=await client.GetAsync($"/internal/ranked/rooms/{worker.Allocation.Grant.MatchId}");
        status.EnsureSuccessStatusCode();
        Assert.Contains("aborted",await status.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DispatcherIsExplicitAndRetainsRoomBeforeReadiness(bool enabled)
    {
        var clock=new Clock();var worker=new Worker(clock);
        using var factory=new WebApplicationFactory<HarnessProgram>().WithWebHostBuilder(b=>
        {
            b.UseEnvironment("Development");b.UseSetting("RankedWorker:Enabled","true");
            b.UseSetting("RankedWorker:AutoDispatch",enabled?"true":"false");
            b.UseSetting("RankedWorker:Key",new string('A',64));b.UseSetting("MatchServer:Key",new string('B',64));
            b.ConfigureTestServices(s=>
            {
                s.RemoveAll<IRankedWorkerClient>();s.AddSingleton<IRankedWorkerClient>(worker);
                s.RemoveAll<IMatchAdmissionClient>();s.AddSingleton<IMatchAdmissionClient>(new Practice());
            });
        });
        using var client=factory.CreateClient();
        var directory=factory.Services.GetRequiredService<RankedMatchDirectory>();
        worker.ReadyObserver=()=>directory.GetStatus(worker.Allocation.Grant.MatchId)?.State=="waiting";
        Assert.Equal(enabled,factory.Services.GetServices<Microsoft.Extensions.Hosting.IHostedService>().Any(s=>s is RankedQueueDispatcher));
        if(!enabled)
        {
            Assert.Equal(0,worker.ReadyCalls);
            return;
        }
        Assert.True(await worker.ReadyObserved.Task.WaitAsync(TimeSpan.FromSeconds(8)));
        client.DefaultRequestHeaders.Add("X-Maskyr-Ranked-Key",new string('A',64));
        using var status=await client.GetAsync($"/internal/ranked/rooms/{worker.Allocation.Grant.MatchId}");
        status.EnsureSuccessStatusCode();
        Assert.Equal(1,worker.ReadyCalls);
        Assert.Equal(0,worker.Aborts);
    }

    private static List<SnapshotFrame> Drain(MatchPeer peer)
    {
        var frames=new List<SnapshotFrame>();
        while(peer.Frames.Reader.TryRead(out var frame))frames.Add(frame);
        return frames;
    }

    private static async Task<JsonElement> Until(WebSocket socket,string state,CancellationToken ct)
    {
        var buffer=new byte[4096];
        while(true)
        {
            using var memory=new MemoryStream();
            WebSocketReceiveResult result;
            do
            {
                result=await socket.ReceiveAsync(new ArraySegment<byte>(buffer),ct);
                if(result.MessageType==WebSocketMessageType.Close)throw new InvalidOperationException("Unexpected socket closure.");
                memory.Write(buffer,0,result.Count);
            }while(!result.EndOfMessage);
            using var document=JsonDocument.Parse(memory.ToArray());
            if(document.RootElement.GetProperty("state").GetString()==state)return document.RootElement.Clone();
        }
    }

    private sealed class Clock:TimeProvider
    {
        private DateTimeOffset now=DateTimeOffset.UtcNow;
        private long ticks;
        public override DateTimeOffset GetUtcNow()=>now;
        public override long GetTimestamp()=>ticks;
        public override long TimestampFrequency=>TimeSpan.TicksPerSecond;
        public void Advance(TimeSpan by){now+=by;ticks+=by.Ticks;}
    }
    private sealed class Worker(Clock clock):IRankedWorkerClient
    {
        public WorkerAllocation Allocation{get;}=new(new(Guid.NewGuid(),new string('C',64),clock.GetUtcNow().AddMinutes(15)),
            Enumerable.Range(1,4).Select(i=>new WorkerLoadout(i,Guid.NewGuid(),"alpha-v1","noble",["smoke"])).ToArray());
        public readonly TaskCompletionSource<bool> Start=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public readonly TaskCompletionSource<bool> Settle=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public int Starts,Settles,Aborts,ReadyCalls,ResumeOpens;
        public Task<bool> OpenResumeAsync(WorkerRunGrant grant,Guid player,CancellationToken ct)
        {Interlocked.Increment(ref ResumeOpens);return Task.FromResult(true);}
        public Task<WorkerLoadout?> ResumeAsync(WorkerAllocation allocation,string ticket,CancellationToken ct)=>
            Task.FromResult<WorkerLoadout?>(ticket==new string('D',64)?allocation.Loadouts[0]:null);
        public bool AcceptReady=true;
        public Func<bool>? ReadyObserver;
        public readonly TaskCompletionSource<bool> ReadyObserved=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task<bool> MarkReadyAsync(WorkerRunGrant grant,CancellationToken ct)
        {
            Interlocked.Increment(ref ReadyCalls);
            ReadyObserved.TrySetResult(ReadyObserver?.Invoke()??true);
            return Task.FromResult(AcceptReady);
        }
        public readonly System.Collections.Concurrent.ConcurrentQueue<Task<bool>> SettlementReplies=new();
        public readonly System.Collections.Concurrent.ConcurrentQueue<SceneBridgeFrame> SubmittedFrames=new();
        private readonly System.Collections.Concurrent.ConcurrentDictionary<string,WorkerLoadout> tickets=new();
        public Task<WorkerAllocation?> AllocateAsync(IReadOnlyList<Guid> players,CancellationToken ct)=>Task.FromResult<WorkerAllocation?>(Allocation);
        public Task<WorkerAllocation?> AllocateNextAsync(IReadOnlyList<Guid> candidates,CancellationToken ct)=>
            AllocateAsync(candidates,ct);
        public Task<WorkerAllocation?> AllocateQueuedAsync(CancellationToken ct)=>AllocateAsync([],ct);
        public Task<WorkerTicket?> IssueTicketAsync(WorkerRunGrant grant,Guid playerId,CancellationToken ct)
        {
            var pin=Allocation.Loadouts.Single(p=>p.PlayerId==playerId);
            string token=pin.Slot.ToString("X64");tickets[token]=pin;
            return Task.FromResult<WorkerTicket?>(new(grant.MatchId,token,clock.GetUtcNow().AddSeconds(45)));
        }
        public Task<WorkerLoadout?> AdmitAsync(WorkerAllocation allocation,string ticket,CancellationToken ct)=>
            Task.FromResult(tickets.TryRemove(ticket,out var pin)?pin:null);
        public Task<bool> StartAsync(WorkerRunGrant grant,CancellationToken ct){Interlocked.Increment(ref Starts);return Start.Task;}
        public Task<bool> AbortAsync(WorkerRunGrant grant,CancellationToken ct){Interlocked.Increment(ref Aborts);return Task.FromResult(true);}
        public Task<bool> SettleFrameAsync(WorkerAllocation allocation,SceneBridgeFrame frame,CancellationToken ct)
        {Interlocked.Increment(ref Settles);SubmittedFrames.Enqueue(frame);return SettlementReplies.TryDequeue(out var reply)?reply:Settle.Task;}
    }
    private sealed class Simulation(WorkerAllocation allocation):IRoomSimulation
    {
        public string Map=>ArenaLayout.Flat;
        public bool Ready=>true;
        public bool Failed=>false;
        public int Steps,InitialAppearance,Submissions;
        public List<int> DiscardedSlots{get;}=new();
        public int TerminalAfter=1;
        public bool Disposed;
        public SceneBridgeFrame Frame
        {
            get
            {
                var own=allocation.Loadouts.Select(p=>new ArenaPrivate(p.Slot,0,0,0,0,0,true,equippedMask:2)).ToArray();
                var entities=own.Select(p=>new ArenaEntity(p.EntityId,InitialAppearance,0,0,0,1,0,true)).ToArray();
                return new(Steps>=TerminalAfter?14400:Steps,Steps>=TerminalAfter?0:480000-Steps*1000/30,entities,own,[],Steps>=TerminalAfter?[1,2,3,4]:[]);
            }
        }
        public void PollReady(){}
        public void Submit(int slot,ArenaInput input)=>Submissions++;
        public void DiscardInput(int slot)=>DiscardedSlots.Add(slot);
        public void Step()=>Steps++;
        public void Dispose()=>Disposed=true;
    }
    private sealed class Practice:IMatchAdmissionClient
    {
        public int Admissions;
        public Task<HarnessAdmission?> AdmitAsync(Guid matchId,string ticket,CancellationToken ct)
        {Interlocked.Increment(ref Admissions);return Task.FromResult<HarnessAdmission?>(null);}
        public Task<bool> ClosePracticeAsync(Guid matchId,string state,CancellationToken ct,IReadOnlyList<HarnessScore>? scores=null)=>Task.FromResult(false);
    }

    [Theory]
    [InlineData(false,false,HttpStatusCode.Unauthorized)]
    [InlineData(true,true,HttpStatusCode.Unauthorized)]
    [InlineData(true,false,HttpStatusCode.BadRequest)]
    public async Task OperatorGuardRejectsBeforeMalformedJsonBinding(bool authorized,bool origin,HttpStatusCode expected)
    {
        var worker=new Worker(new Clock());
        using var factory=new WebApplicationFactory<HarnessProgram>().WithWebHostBuilder(b=>
        {
            b.UseEnvironment("Development");b.UseSetting("RankedWorker:Enabled","true");
            b.UseSetting("RankedWorker:Key",new string('A',64));b.UseSetting("MatchServer:Key",new string('B',64));
            b.ConfigureTestServices(s=>
            {
                s.RemoveAll<IRankedWorkerClient>();s.AddSingleton<IRankedWorkerClient>(worker);
                s.RemoveAll<IMatchAdmissionClient>();s.AddSingleton<IMatchAdmissionClient>(new Practice());
            });
        });
        using var client=factory.CreateClient();
        if(authorized)client.DefaultRequestHeaders.Add("X-Maskyr-Ranked-Key",new string('A',64));
        if(origin)client.DefaultRequestHeaders.Add("Origin","https://example.invalid");
        using var response=await client.PostAsync("/internal/ranked/rooms",new StringContent("{",System.Text.Encoding.UTF8,"application/json"));
        Assert.Equal(expected,response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal(0,worker.Starts);
    }

}

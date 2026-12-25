using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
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

public sealed class MatchTransportTests
{
    [Theory]
    [InlineData("deathmatch")]
    [InlineData("wanted")]
    [InlineData("assassinate")]
    [InlineData("manhunt")]
    public async Task FourSocketsStartOneMatchAndReceivePrivateState(string mode)
    {
        var match=Guid.NewGuid();
        var admission=new FixtureAdmission(match,mode);
        using var factory=Factory(admission);
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var ct=timeout.Token;
        var sockets=new List<WebSocket>();
        try
        {
            for(int i=1;i<=4;i++)
            {
                var socket=await factory.Server.CreateWebSocketClient().ConnectAsync(new Uri($"ws://localhost/match/{match}"),ct);
                sockets.Add(socket);
                await Send(socket,new {version=1,ticket=FixtureAdmission.Token(i)},ct);
            }
            var frames=await Task.WhenAll(sockets.Select(s=>Until(s,e=>e.GetProperty("state").GetString()=="running",ct)));
            var own=frames.Select(f=>f.GetProperty("self").GetProperty("entityId").GetInt32()).ToArray();
            Assert.Equal(4,own.Distinct().Count());
            foreach(var frame in frames)
            {
                Assert.Equal(mode,frame.GetProperty("mode").GetString());
                var self=frame.GetProperty("self");
                if(mode=="assassinate"||mode=="manhunt")Assert.Equal(-1,self.GetProperty("targetAppearance").GetInt32());
                else Assert.InRange(self.GetProperty("targetAppearance").GetInt32(),0,3);
                if(mode=="wanted")Assert.InRange(self.GetProperty("contractRemainingMs").GetInt64(),1,30000);
                else Assert.Equal(0,self.GetProperty("contractRemainingMs").GetInt64());
                if(mode=="manhunt")
                {
                    Assert.InRange(self.GetProperty("team").GetInt32(),1,2);
                    Assert.Equal(1,self.GetProperty("round").GetInt32());
                    Assert.Equal(self.GetProperty("team").GetInt32()==1,self.GetProperty("hunter").GetBoolean());
                    Assert.InRange(self.GetProperty("roundRemainingMs").GetInt64(),1,240000);
                }
                else Assert.Equal(0,self.GetProperty("team").GetInt32());
                var entities=frame.GetProperty("entities");
                Assert.Equal(28,entities.GetArrayLength());
                Assert.Contains(entities.EnumerateArray(),e=>e.GetProperty("entityId").GetInt32()==own[0]);
                foreach(var e in entities.EnumerateArray())
                {
                    Assert.False(e.TryGetProperty("slot",out _));
                    Assert.False(e.TryGetProperty("playerId",out _));
                    Assert.False(e.TryGetProperty("targetAppearance",out _));
                    Assert.False(e.TryGetProperty("role",out _));
                    Assert.False(e.TryGetProperty("team",out _));
                    Assert.False(e.TryGetProperty("hunter",out _));
                }
            }

            var x=frames[0].GetProperty("self").GetProperty("x").GetSingle();
            await Send(sockets[0],new {version=1,sequence=1,x=1,z=0,strike=false},ct);
            var moved=await Until(sockets[0],e=>e.TryGetProperty("self",out var self)&&self.ValueKind==JsonValueKind.Object&&
                self.GetProperty("acknowledgedSequence").GetInt32()==1&&self.GetProperty("x").GetSingle()>x,ct);
            Assert.Equal(own[0],moved.GetProperty("self").GetProperty("entityId").GetInt32());

            // Disconnect aborts this dev match; it never submits a result or XP.
            await sockets[0].CloseOutputAsync(WebSocketCloseStatus.NormalClosure,"test",ct);
            var aborted=await Until(sockets[1],e=>e.GetProperty("state").GetString()=="aborted",ct);
            Assert.Equal("aborted",aborted.GetProperty("state").GetString());
            Assert.Equal("aborted",await admission.Closed.Task.WaitAsync(ct));
            var terminalClose=await sockets[1].ReceiveAsync(new ArraySegment<byte>(new byte[4096]),ct);
            Assert.Equal(WebSocketMessageType.Close,terminalClose.MessageType);
            await sockets[1].CloseOutputAsync(WebSocketCloseStatus.NormalClosure,"ack",ct);
        }
        finally { foreach(var socket in sockets){socket.Abort();socket.Dispose();} }
    }

    [Fact]
    public async Task ResumeKeepsSameEntityAndRejectsDuplicatePeerAndExpiredGrace()
    {
        var match=Guid.NewGuid();
        var admission=new FixtureAdmission(match);
        using var factory=Factory(admission,3);
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var ct=timeout.Token;
        var sockets=new List<WebSocket>();
        async Task<WebSocket> Connect(string ticket)
        {
            var socket=await factory.Server.CreateWebSocketClient().ConnectAsync(new Uri($"ws://localhost/match/{match}"),ct);
            sockets.Add(socket);
            await Send(socket,new{version=1,ticket},ct);
            return socket;
        }
        try
        {
            for(int i=1;i<=4;i++)await Connect(FixtureAdmission.Token(i));
            var frame=await Until(sockets[0],e=>e.GetProperty("state").GetString()=="running",ct);
            int actor=frame.GetProperty("self").GetProperty("entityId").GetInt32();
            await Send(sockets[0],new{version=1,sequence=1,x=1,z=0,strike=false},ct);
            var moved=await Until(sockets[0],e=>e.GetProperty("self").GetProperty("acknowledgedSequence").GetInt32()==1,ct);
            var duplicate=await Connect(FixtureAdmission.Token(11));
            Assert.Equal(WebSocketMessageType.Close,(await duplicate.ReceiveAsync(new ArraySegment<byte>(new byte[4096]),ct)).MessageType);
            await sockets[0].CloseOutputAsync(WebSocketCloseStatus.NormalClosure,"test",ct);
            while((await sockets[0].ReceiveAsync(new ArraySegment<byte>(new byte[65536]),ct)).MessageType!=WebSocketMessageType.Close){}
            var resumed=await Connect(FixtureAdmission.Token(12));
            var recovered=await Until(resumed,e=>e.GetProperty("state").GetString()=="running",ct);
            Assert.Equal(actor,recovered.GetProperty("self").GetProperty("entityId").GetInt32());
            Assert.Equal(1,recovered.GetProperty("self").GetProperty("acknowledgedSequence").GetInt32());
            Assert.True(recovered.GetProperty("tick").GetInt32()>=moved.GetProperty("tick").GetInt32());
            await Send(resumed,new{version=1,sequence=2,x=0,z=0,strike=false},ct);
            await Until(resumed,e=>e.GetProperty("self").GetProperty("acknowledgedSequence").GetInt32()==2,ct);
            Assert.False(admission.Closed.Task.IsCompleted);
            await resumed.CloseOutputAsync(WebSocketCloseStatus.NormalClosure,"test",ct);
            Assert.Equal("aborted",(await Until(sockets[1],e=>e.GetProperty("state").GetString()=="aborted",ct)).GetProperty("state").GetString());
            Assert.Equal("aborted",await admission.Closed.Task.WaitAsync(ct));
            var late=await Connect(FixtureAdmission.Token(13));
            Assert.Equal(WebSocketMessageType.Close,(await late.ReceiveAsync(new ArraySegment<byte>(new byte[4096]),ct)).MessageType);
        }
        finally{foreach(var socket in sockets){socket.Abort();socket.Dispose();}}
    }

    [Fact]
    public async Task InvalidTicketOrProtocolCannotEnterRoom()
    {
        var match=Guid.NewGuid();
        using var factory=Factory(new FixtureAdmission(match));
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var ct=timeout.Token;
        using var socket=await factory.Server.CreateWebSocketClient().ConnectAsync(new Uri($"ws://localhost/match/{match}"),ct);
        await Send(socket,new {version=99,ticket=FixtureAdmission.Token(1)},ct);
        var result=await socket.ReceiveAsync(new ArraySegment<byte>(new byte[4096]),ct);
        Assert.Equal(WebSocketMessageType.Close,result.MessageType);
    }

    [Theory]
    [InlineData("deathmatch")]
    [InlineData("manhunt")]
    public async Task VerticalReferenceFourSocketsUseExplicitV2AndAbortWithoutScores(string mode)
    {
        var match=Guid.NewGuid();var admission=new FixtureAdmission(match,mode);
        using var factory=Factory(admission,vertical:true);
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var ct=timeout.Token;var sockets=new List<WebSocket>();
        try
        {
            for(int i=1;i<=4;i++)
            {
                var socket=await factory.Server.CreateWebSocketClient().ConnectAsync(new Uri($"ws://localhost/vertical/match/{match}"),ct);
                sockets.Add(socket);await Send(socket,new{version=2,ticket=FixtureAdmission.Token(i)},ct);
            }
            var frames=await Task.WhenAll(sockets.Select(s=>Until(s,e=>e.GetProperty("state").GetString()=="running",ct)));
            Assert.Equal(4,frames.Select(f=>f.GetProperty("self").GetProperty("entityId").GetInt32()).Distinct().Count());
            foreach(var frame in frames)
            {
                Assert.Equal(2,frame.GetProperty("version").GetInt32());
                Assert.Equal(151,frame.GetProperty("entities").GetArrayLength());
                Assert.False(frame.TryGetProperty("own",out _));
                foreach(var e in frame.GetProperty("entities").EnumerateArray())
                {
                    Assert.True(e.TryGetProperty("height",out _));
                    Assert.False(e.TryGetProperty("hunter",out _));
                    Assert.False(e.TryGetProperty("slot",out _));
                    Assert.False(e.TryGetProperty("incomingUntilTick",out _));
                }
            }
            await Send(sockets[0],new{version=2,sequence=1,x=0,z=1,run=true,action="jump",target=0,link=0},ct);
            await Until(sockets[0],e=>e.GetProperty("self").GetProperty("ack").GetInt32()==1&&e.GetProperty("self").GetProperty("height").GetSingle()>0,ct);
            await sockets[0].CloseOutputAsync(WebSocketCloseStatus.NormalClosure,"test",ct);
            var aborted=await Until(sockets[1],e=>e.GetProperty("state").GetString()=="aborted",ct);
            Assert.Equal(JsonValueKind.Null,aborted.GetProperty("self").ValueKind);
            Assert.Equal(0,aborted.GetProperty("entities").GetArrayLength());
            Assert.Equal("aborted",await admission.Closed.Task.WaitAsync(ct));
        }
        finally{foreach(var socket in sockets){socket.Abort();socket.Dispose();}}
    }

    private static WebApplicationFactory<HarnessProgram> Factory(FixtureAdmission admission,int reconnectSeconds=0,bool vertical=false)=>
        new WebApplicationFactory<HarnessProgram>().WithWebHostBuilder(b=>
        {
            b.UseEnvironment("Testing");
            if(vertical)b.UseSetting("Harness:VerticalProvider","Reference");
            b.UseSetting("Harness:ReconnectSeconds",reconnectSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture));
            b.ConfigureTestServices(s=>{s.RemoveAll<IMatchAdmissionClient>();s.AddSingleton<IMatchAdmissionClient>(admission);});
        });

    private static Task Send(WebSocket socket,object message,CancellationToken ct)=>
        socket.SendAsync(new ArraySegment<byte>(JsonSerializer.SerializeToUtf8Bytes(message)),WebSocketMessageType.Text,true,ct);

    private static async Task<JsonElement> Until(WebSocket socket,Func<JsonElement,bool> predicate,CancellationToken ct)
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
            if(predicate(document.RootElement))return document.RootElement.Clone();
        }
    }

    private sealed class FixtureAdmission(Guid match,string mode="deathmatch"):IMatchAdmissionClient
    {
        private readonly ConcurrentDictionary<int,byte> consumed=new();
        private readonly Guid[] players=Enumerable.Range(0,4).Select(_=>Guid.NewGuid()).ToArray();
        private readonly DateTimeOffset expiry=DateTimeOffset.UtcNow.AddMinutes(15);
        public TaskCompletionSource<string> Closed {get;}=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task<bool> ClosePracticeAsync(Guid matchId,string state,CancellationToken ct,IReadOnlyList<HarnessScore>? scores=null)
        {
            if(matchId!=match)return Task.FromResult(false);
            Closed.TrySetResult(state);return Task.FromResult(true);
        }
        public static string Token(int slot)=>slot.ToString("X64");
        public async Task<HarnessAdmission?> AdmitVerticalAsync(Guid matchId,string ticket,CancellationToken ct)
        {
            var admission=await AdmitAsync(matchId,ticket,ct);
            return admission is null?null:admission with {CharacterId=AvatarCatalog.At(admission.Slot-1).Id};
        }
        public Task<HarnessAdmission?> AdmitAsync(Guid matchId,string ticket,CancellationToken ct)
        {
            if(matchId!=match)return Task.FromResult<HarnessAdmission?>(null);
            for(int i=1;i<=4;i++)
                if(ticket==Token(i)&&consumed.TryAdd(i,0))
                    return Task.FromResult<HarnessAdmission?>(new(match,players[i-1],i,4,mode,"alpha-v1",expiry));
            for(int i=11;i<=13;i++)
                if(ticket==Token(i)&&consumed.TryAdd(i,0))
                    return Task.FromResult<HarnessAdmission?>(new(match,players[0],1,4,mode,"alpha-v1",expiry,Resumed:true));
            return Task.FromResult<HarnessAdmission?>(null);
        }
    }

    [Theory]
    [InlineData("{\"version\":1,\"version\":1,\"ticket\":\"TOKEN\"}")]
    [InlineData("{\"version\":1,\"ticket\":\"TOKEN\",\"ticket\":\"TOKEN\"}")]
    [InlineData("{\"ticket\":\"TOKEN\"}")]
    [InlineData("{\"version\":1,\"ticket\":\"TOKEN\",\"role\":\"player\"}")]
    public async Task AmbiguousHelloCannotConsumeAdmissionTicket(string json)
    {
        var match=Guid.NewGuid();var admission=new FixtureAdmission(match);
        using var factory=Factory(admission);
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var ct=timeout.Token;var uri=new Uri($"ws://localhost/match/{match}");
        using(var invalid=await factory.Server.CreateWebSocketClient().ConnectAsync(uri,ct))
        {
            await invalid.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(json.Replace("TOKEN",FixtureAdmission.Token(1)))),WebSocketMessageType.Text,true,ct);
            Assert.Equal(WebSocketMessageType.Close,(await invalid.ReceiveAsync(new ArraySegment<byte>(new byte[4096]),ct)).MessageType);
        }
        using var valid=await factory.Server.CreateWebSocketClient().ConnectAsync(uri,ct);
        var bytes=JsonSerializer.SerializeToUtf8Bytes(new{version=1,ticket=FixtureAdmission.Token(1)});
        await valid.SendAsync(new ArraySegment<byte>(bytes,0,10),WebSocketMessageType.Text,false,ct);
        await valid.SendAsync(new ArraySegment<byte>(bytes,10,bytes.Length-10),WebSocketMessageType.Text,true,ct);
        await Until(valid,e=>e.GetProperty("state").GetString()=="waiting",ct);
        valid.Abort();
    }

    [Theory]
    [InlineData("{\"version\":1,\"sequence\":1,\"z\":0,\"strike\":false}")]
    [InlineData("{\"version\":1,\"sequence\":1,\"sequence\":2,\"x\":0,\"z\":0,\"strike\":false}")]
    [InlineData("{\"version\":1,\"sequence\":1,\"x\":0,\"z\":0}")]
    public async Task AmbiguousInputClosesConnectionWithoutExecutingCommand(string json)
    {
        var match=Guid.NewGuid();var admission=new FixtureAdmission(match);
        using var factory=Factory(admission);
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var ct=timeout.Token;var sockets=new List<WebSocket>();
        try
        {
            for(int i=1;i<=4;i++)
            {
                var socket=await factory.Server.CreateWebSocketClient().ConnectAsync(new Uri($"ws://localhost/match/{match}"),ct);
                sockets.Add(socket);await Send(socket,new{version=1,ticket=FixtureAdmission.Token(i)},ct);
            }
            await Until(sockets[0],e=>e.GetProperty("state").GetString()=="running",ct);
            await sockets[0].SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(json)),WebSocketMessageType.Text,true,ct);
            await Until(sockets[1],e=>e.GetProperty("state").GetString()=="aborted",ct);
            Assert.Equal("aborted",await admission.Closed.Task.WaitAsync(ct));
        }
        finally{foreach(var socket in sockets){socket.Abort();socket.Dispose();}}
    }


    [Fact]
    public void NativeMailboxCoalescesOnlyWithinActualAcknowledgementWindow()
    {
        var mailbox=new NativeInputMailbox();
        var frame=SceneBridgeFrame.Capture(new AuthoritativeArena(new[]{1,2,3,4},0,7,480));
        Assert.False(mailbox.Offer(frame,1,new ArenaInput(1025,0,0,false)));
        Assert.True(mailbox.Offer(frame,1,new ArenaInput(1,1,0,true,2)));
        Assert.True(mailbox.Offer(frame,1,new ArenaInput(1024,0,1,false,3)));
        Assert.False(mailbox.Offer(frame,1,new ArenaInput(1025,0,0,false)));
        Assert.False(mailbox.Offer(frame,1,new ArenaInput(1024,0,0,false)));
        var merged=Assert.Single(mailbox.TakeBatch());
        Assert.Equal(1,merged.Slot);
        Assert.Equal(1024,merged.Input.Sequence);Assert.Equal(0f,merged.Input.X);Assert.Equal(1f,merged.Input.Z);
        Assert.True(merged.Input.Strike);Assert.Equal(2,merged.Input.Ability);
        Assert.Equal(1024,mailbox.HighestSent[0]);Assert.Empty(mailbox.TakeBatch());
        Assert.False(mailbox.Offer(frame,1,new ArenaInput(1025,0,0,false)));
        var next=WithOwnState(frame,1024,true);
        mailbox.Observe(next);
        Assert.True(mailbox.Offer(next,1,new ArenaInput(1025,0,0,false)));
    }

    [Fact]
    public void NativeMailboxDiscardsUnsentActionsOnDeathAndAllowsLaterLiveInput()
    {
        var mailbox=new NativeInputMailbox();
        var frame=SceneBridgeFrame.Capture(new AuthoritativeArena(new[]{1,2,3,4},0,7,480));
        Assert.True(mailbox.Offer(frame,1,new ArenaInput(1,1,0,true,2)));
        Assert.Single(mailbox.TakeBatch());
        Assert.True(mailbox.Offer(frame,1,new ArenaInput(2,1,0,true,3)));
        Assert.True(mailbox.Offer(frame,2,new ArenaInput(1,0,0,false)));
        var dead=WithOwnState(frame,1,false);
        mailbox.Observe(dead);
        var remaining=Assert.Single(mailbox.TakeBatch());
        Assert.Equal(2,remaining.Slot);
        Assert.False(mailbox.Offer(dead,1,new ArenaInput(3,1,0,true,2)));
        var live=WithOwnState(dead,1,true);
        mailbox.Observe(live);
        Assert.False(mailbox.Offer(live,1,new ArenaInput(1,0,0,false)));
        Assert.True(mailbox.Offer(live,1,new ArenaInput(3,0,0,false)));
        var recovered=Assert.Single(mailbox.TakeBatch());
        Assert.False(recovered.Input.Strike);Assert.Equal(0,recovered.Input.Ability);
        Assert.Equal(3,mailbox.HighestSent[0]);
    }

    [Fact]
    public void DetachDiscardsNativeUnsentSlotOnlyWithoutInventingAcknowledgement()
    {
        var mailbox=new NativeInputMailbox();
        var frame=SceneBridgeFrame.Capture(new AuthoritativeArena(new[]{1,2,3,4},0,7,480));
        Assert.True(mailbox.Offer(frame,1,new ArenaInput(1,1,0,true,2)));
        Assert.True(mailbox.Offer(frame,2,new ArenaInput(1,0,1,false)));
        mailbox.DiscardInput(1);
        mailbox.DiscardInput(1);
        mailbox.DiscardInput(0);
        var other=Assert.Single(mailbox.TakeBatch());
        Assert.Equal(2,other.Slot);
        Assert.Equal(0,mailbox.HighestSent[0]);
        Assert.True(mailbox.Offer(frame,1,new ArenaInput(2,0,0,false)));
        var fresh=Assert.Single(mailbox.TakeBatch());
        Assert.Equal(2,fresh.Input.Sequence);
        Assert.False(fresh.Input.Strike);
        Assert.Equal(0,fresh.Input.Ability);
    }

    [Fact]
    public void DetachClearsFlatMovementAndActionsButKeepsAcknowledgedSequence()
    {
        using var sim=new FlatRoomSimulation(7,0);
        var initial=sim.Frame;
        sim.Submit(1,new ArenaInput(1,1,0,true,2));
        sim.Submit(2,new ArenaInput(1,0,1,false));
        sim.DiscardInput(1);
        sim.DiscardInput(1);
        sim.DiscardInput(0);
        sim.Step();
        var next=sim.Frame;
        Assert.Equal(1,next.Private[0].AcknowledgedSequence);
        Assert.Equal(initial.Private[0].X,next.Private[0].X);
        Assert.Equal(initial.Private[0].Z,next.Private[0].Z);
        Assert.Equal(initial.Private[0].Score,next.Private[0].Score);
        Assert.Empty(next.Smoke);
        Assert.NotEqual(initial.Private[1].Z,next.Private[1].Z);
        sim.Submit(1,new ArenaInput(1,1,0,true,2));
        sim.Step();
        Assert.Empty(sim.Frame.Smoke);
        sim.Submit(1,new ArenaInput(2,0,0,false,2));
        sim.Step();
        Assert.Single(sim.Frame.Smoke);
        Assert.Equal(2,sim.Frame.Private[0].AcknowledgedSequence);
    }

    [Fact]
    public void PracticeDetachCancelsPendingActionsBeforeNextStepAndResume()
    {
        var configuration=new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build();
        var factory=new RoomSimulationFactory(configuration);
        var room=new MatchRoom(DateTimeOffset.UtcNow.AddMinutes(10),(_,_)=>{},factory,PracticeModeCatalog.Deathmatch,15);
        var players=Enumerable.Range(0,4).Select(_=>Guid.NewGuid()).ToArray();
        var peers=players.Select((p,i)=>Assert.IsType<MatchPeer>(room.Attach(i+1,p,false))).ToArray();
        try
        {
            room.Submit(peers[0],new ArenaInput(1,1,0,true,2));
            room.Detach(peers[0]);
            room.Step(DateTimeOffset.UtcNow);
            var resumed=Assert.IsType<MatchPeer>(room.Attach(1,players[0],true));
            room.Detach(peers[0]);
            room.Submit(resumed,new ArenaInput(2,0,0,false));
            room.Step(DateTimeOffset.UtcNow);
            room.Step(DateTimeOffset.UtcNow);
            SnapshotFrame? latest=null;
            while(resumed.Frames.Reader.TryRead(out var frame))latest=frame;
            Assert.NotNull(latest);
            Assert.Equal("running",latest.State);
            Assert.Equal(2,latest.Self!.Value.AcknowledgedSequence);
            Assert.Empty(latest.Smoke!);
        }
        finally{room.Abort();}
    }

    [Theory]
    [InlineData(-120)]
    [InlineData(120)]
    public void PracticeResumeGraceIgnoresWallClockCorrection(int wallShiftSeconds)
    {
        var clock=new PracticeClock();
        var factory=new RoomSimulationFactory(new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build());
        var room=new MatchRoom(clock.GetUtcNow().AddMinutes(10),(_,_)=>{},factory,PracticeModeCatalog.Deathmatch,15,clock);
        var players=Enumerable.Range(0,4).Select(_=>Guid.NewGuid()).ToArray();
        var peers=players.Select((p,i)=>Assert.IsType<MatchPeer>(room.Attach(i+1,p,false))).ToArray();
        try
        {
            room.Detach(peers[0]);
            clock.ShiftWall(TimeSpan.FromSeconds(wallShiftSeconds));
            clock.AdvanceMonotonic(TimeSpan.FromMilliseconds(14999));
            room.Step(clock.GetUtcNow());
            var resumed=Assert.IsType<MatchPeer>(room.Attach(1,players[0],true));
            room.Detach(resumed);
            clock.AdvanceMonotonic(TimeSpan.FromSeconds(15));
            Assert.Null(room.Attach(1,players[0],true));
            room.Step(clock.GetUtcNow());
            SnapshotFrame? latest=null;
            while(peers[1].Frames.Reader.TryRead(out var frame))latest=frame;
            Assert.NotNull(latest);
            Assert.Equal("aborted",latest.State);
        }
        finally{room.Abort();}
    }

    private sealed class PracticeClock:TimeProvider
    {
        private DateTimeOffset wall=new(2026,1,1,0,0,0,TimeSpan.Zero);
        private long ticks;
        public override DateTimeOffset GetUtcNow()=>wall;
        public override long TimestampFrequency=>TimeSpan.TicksPerSecond;
        public override long GetTimestamp()=>ticks;
        public void ShiftWall(TimeSpan value)=>wall+=value;
        public void AdvanceMonotonic(TimeSpan value)=>ticks+=value.Ticks;
    }

    private static SceneBridgeFrame WithOwnState(SceneBridgeFrame frame,int ack,bool alive)
    {
        var own=frame.Private.ToArray();var p=own[0];
        own[0]=new ArenaPrivate(p.EntityId,p.TargetAppearance,p.Score,ack,p.X,p.Z,alive,equippedMask:p.EquippedMask);
        return new SceneBridgeFrame(frame.Tick,frame.RemainingMs,frame.Entities,own,frame.Smoke,frame.Winners);
    }

    [Theory]
    [InlineData(WebSocketMessageType.Binary,32)]
    [InlineData(WebSocketMessageType.Text,2049)]
    [InlineData(WebSocketMessageType.Text,0)]
    public async Task InvalidMessageShapeCannotConsumeTicket(WebSocketMessageType type,int size)
    {
        var match=Guid.NewGuid();var admission=new FixtureAdmission(match);
        using var factory=Factory(admission);
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var ct=timeout.Token;var uri=new Uri($"ws://localhost/match/{match}");
        using(var invalid=await factory.Server.CreateWebSocketClient().ConnectAsync(uri,ct))
        {
            await invalid.SendAsync(new ArraySegment<byte>(Enumerable.Repeat((byte)'x',size).ToArray()),type,true,ct);
            Assert.Equal(WebSocketMessageType.Close,(await invalid.ReceiveAsync(new ArraySegment<byte>(new byte[4096]),ct)).MessageType);
        }
        using var valid=await factory.Server.CreateWebSocketClient().ConnectAsync(uri,ct);
        await Send(valid,new{version=1,ticket=FixtureAdmission.Token(1)},ct);
        await Until(valid,e=>e.GetProperty("state").GetString()=="waiting",ct);
        valid.Abort();
    }

}

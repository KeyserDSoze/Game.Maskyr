using System.Threading.Channels;
using System.Text.Json;
using Maskyr.Rules;

namespace Game.Maskyr.MatchHarness;
internal sealed class VerticalPeer(int slot)
{
    internal int Slot{get;}=slot;
    internal Channel<byte[]> Frames{get;}=Channel.CreateBounded<byte[]>(new BoundedChannelOptions(4)
    {FullMode=BoundedChannelFullMode.DropOldest,SingleReader=true,SingleWriter=false});
}
internal sealed class VerticalRoom:IDisposable
{
    private readonly object gate=new();
    private readonly Dictionary<int,VerticalPeer> peers=new();
    private readonly HashSet<Guid> identities=new();
    private readonly VerticalMailbox mailbox=new();
    private readonly VerticalFrameIntegrity integrity;
    private readonly Func<int[],CancellationToken,Task<IVerticalSimulation>> start;
    private readonly int[] selected=new int[4];
    private readonly int catalogSize;
    private readonly Action<string> close;
    private readonly CancellationTokenSource stop=new();
    private readonly DateTimeOffset waitUntil;
    private Task<IVerticalSimulation>? starting;
    private IVerticalSimulation? simulation;
    private Task<VerticalRoomFrame>? exchange;
    private bool terminal;
    internal string Mode{get;}
    internal DateTimeOffset ExpiresAt{get;}
    internal bool Running{get{lock(gate)return simulation is not null&&!terminal;}}
    internal VerticalRoom(string mode,DateTimeOffset expires,Func<CancellationToken,Task<IVerticalSimulation>> start,Action<string> close)
        :this(mode,expires,(_,ct)=>start(ct),close){}
    internal VerticalRoom(string mode,DateTimeOffset expires,Func<int[],CancellationToken,Task<IVerticalSimulation>> start,Action<string> close,int catalogSize=4,int appearanceLimit=6)
    {
        this.catalogSize=catalogSize;
        integrity=new VerticalFrameIntegrity(mode,catalogSize,appearanceLimit);
        Mode=mode;ExpiresAt=expires;this.start=start;this.close=close;
        waitUntil=DateTimeOffset.UtcNow.AddMinutes(2);
    }
    private byte[] Status(string state)=>JsonSerializer.SerializeToUtf8Bytes(new{version=2,map=VerticalDistrict.IdPiazza,mode=Mode,tick=0,
        remainingMs=480000,state,entities=Array.Empty<object>(),self=(object?)null});
    internal VerticalPeer? Attach(int slot,Guid player,int? appearance=null)
    {
        lock(gate)
        {
            if(terminal||starting is not null||slot<1||slot>4||(appearance.HasValue&&!VerticalAvatarCatalog.ValidIndex(appearance.Value,catalogSize))||player==Guid.Empty||peers.ContainsKey(slot)||identities.Contains(player)||
               DateTimeOffset.UtcNow>=ExpiresAt||DateTimeOffset.UtcNow>=waitUntil)return null;
            var peer=new VerticalPeer(slot);peers.Add(slot,peer);identities.Add(player);selected[slot-1]=appearance??slot-1;
            peer.Frames.Writer.TryWrite(Status("waiting"));
            if(peers.Count==4)
            {
                try{starting=start((int[])selected.Clone(),stop.Token);}
                catch(Exception){Finish("aborted");}
            }
            return peer;
        }
    }
    internal void Submit(VerticalPeer peer,VerticalIntent intent)
    {
        lock(gate)
            if(!terminal&&simulation is not null&&peers.TryGetValue(peer.Slot,out var actual)&&actual==peer)
                mailbox.Offer(peer.Slot,intent);
    }
    internal void Detach(VerticalPeer peer)
    {
        lock(gate)
        {
            if(!peers.TryGetValue(peer.Slot,out var actual)||actual!=peer)return;
            peers.Remove(peer.Slot);peer.Frames.Writer.TryComplete();
            if(!terminal)Finish("aborted");
        }
    }
    private void Broadcast(VerticalRoomFrame frame)
    {
        integrity.Accept(frame);
        var acks=new int[4];
        for(int i=0;i<4;i++)
        {
            using var doc=JsonDocument.Parse(frame.For(i+1));
            var self=doc.RootElement.GetProperty("self");
            acks[i]=self.GetProperty("ack").GetInt32();
            if(frame.Tick==0)
            {
                int own=self.GetProperty("entityId").GetInt32();
                var bodies=doc.RootElement.GetProperty("entities").EnumerateArray().ToArray();
                var body=bodies.Single(b=>b.GetProperty("entityId").GetInt32()==own);
                if(body.GetProperty("appearance").GetInt32()!=selected[i])throw new InvalidDataException("Selected appearance mismatch.");
                var ownIds=frame.Frames.Select(bytes=>{using var f=JsonDocument.Parse(bytes);return f.RootElement.GetProperty("self").GetProperty("entityId").GetInt32();}).ToHashSet();
                if(!bodies.Any(b=>!ownIds.Contains(b.GetProperty("entityId").GetInt32())&&b.GetProperty("appearance").GetInt32()==selected[i]))
                    throw new InvalidDataException("Missing civilian double.");
            }
        }
        mailbox.Observe(acks);
        foreach(var peer in peers.Values)peer.Frames.Writer.TryWrite(frame.For(peer.Slot));
    }
    internal void Step(DateTimeOffset now)
    {
        lock(gate)
        {
            if(terminal)return;
            if(now>=ExpiresAt||(simulation is null&&now>=waitUntil)){Finish("aborted");return;}
            try
            {
                if(simulation is null)
                {
                    if(starting is null||!starting.IsCompleted)return;
                    simulation=starting.GetAwaiter().GetResult();
                    Broadcast(simulation.Initial);
                }
                if(exchange is not null)
                {
                    if(!exchange.IsCompleted)return;
                    var frame=exchange.GetAwaiter().GetResult();exchange=null;
                    // Every tick: the short private parry window must not wait for a 10Hz snapshot.
                    Broadcast(frame);
                    if(frame.Tick==14400){Finish("completed");return;}
                }
                exchange=simulation.StepAsync(mailbox.Take(),stop.Token);
            }
            catch(Exception){Finish("aborted");}
        }
    }
    private void Finish(string state)
    {
        if(terminal)return;terminal=true;stop.Cancel();
        if(state=="aborted")foreach(var peer in peers.Values)peer.Frames.Writer.TryWrite(Status("aborted"));
        foreach(var peer in peers.Values)peer.Frames.Writer.TryComplete();
        simulation?.Dispose();
        if(simulation is null&&starting is not null)
            _=starting.ContinueWith(t=>{if(t.Status==TaskStatus.RanToCompletion)t.Result.Dispose();else _=t.Exception;},TaskScheduler.Default);
        if(exchange is not null)_=exchange.ContinueWith(t=>{_=t.Exception;},TaskScheduler.Default);
        var outstanding=new Task[]{(Task?)starting??Task.CompletedTask,(Task?)exchange??Task.CompletedTask};
        _=Task.WhenAll(outstanding).ContinueWith(t=>{_=t.Exception;stop.Dispose();},TaskScheduler.Default);
        close(state);
    }
    public void Dispose(){lock(gate)Finish("aborted");}
}
internal sealed class VerticalDirectory(PracticeClosureQueue closures,VerticalSimulationFactory factory):BackgroundService
{
    private readonly object gate=new();
    private readonly Dictionary<Guid,VerticalRoom> rooms=new();
    internal bool AcceptsCatalog(string? catalog,string? character)=>VerticalAvatarCatalog.Resolve(factory.CatalogSize,catalog,character,"noble")>=0;
    internal (VerticalRoom Room,VerticalPeer Peer)? Attach(HarnessAdmission a,string? catalog=null,string? character=null)
    {
        if(a.Kind!="practice"||a.Resumed||a.Population!=4||a.PolicyVersion!="alpha-v1"||!PracticeModeCatalog.Supports(a.Mode)||
           a.MatchId==Guid.Empty||a.PlayerId==Guid.Empty||a.Slot is <1 or >4||a.MatchExpiresAt<=DateTimeOffset.UtcNow)return null;
        int appearance=VerticalAvatarCatalog.Resolve(factory.CatalogSize,catalog,character,a.CharacterId);
        if(appearance<0)return null;
        lock(gate)
        {
            if(!rooms.TryGetValue(a.MatchId,out var room))
            {
                if(rooms.Count>=32)return null;
                room=new VerticalRoom(a.Mode,a.MatchExpiresAt,(choices,ct)=>factory.CreateAsync(a.Mode,ct,choices),
                    state=>closures.Items.Writer.TryWrite(new PracticeClosure(a.MatchId,state)),factory.CatalogSize,factory.AppearanceLimit);
                rooms.Add(a.MatchId,room);
            }
            if(room.Mode!=a.Mode||room.ExpiresAt!=a.MatchExpiresAt)return null;
            var peer=room.Attach(a.Slot,a.PlayerId,appearance);
            return peer is null?null:(room,peer);
        }
    }
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer=new PeriodicTimer(TimeSpan.FromSeconds(1d/30));
        try
        {
            while(await timer.WaitForNextTickAsync(stoppingToken))
            {
                var now=DateTimeOffset.UtcNow;
                lock(gate)
                {
                    foreach(var room in rooms.Values)room.Step(now);
                    foreach(var id in rooms.Where(p=>p.Value.ExpiresAt<=now).Select(p=>p.Key).ToArray())
                    {rooms[id].Dispose();rooms.Remove(id);}
                }
            }
        }
        finally{lock(gate)foreach(var room in rooms.Values)room.Dispose();}
    }
}

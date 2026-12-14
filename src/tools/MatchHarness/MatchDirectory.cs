using System.Security.Cryptography;
using System.Threading.Channels;
using Maskyr.Rules;

namespace Game.Maskyr.MatchHarness;

internal sealed record SnapshotFrame(int Version,string State,int Tick,long RemainingMs,ArenaEntity[] Entities,ArenaPrivate? Self,string? Outcome=null,ArenaSmoke[]? Smoke=null,string Map=ArenaLayout.Flat);
internal sealed class MatchPeer(int slot)
{
    public int Slot{get;}=slot;
    public Channel<SnapshotFrame> Frames{get;}=Channel.CreateBounded<SnapshotFrame>(
        new BoundedChannelOptions(2){FullMode=BoundedChannelFullMode.DropOldest,SingleReader=true,SingleWriter=false});
}

internal sealed class MatchRoom
{
    private readonly object gate=new();
    private readonly Dictionary<int,MatchPeer> peers=new();
    private readonly DateTimeOffset waitUntil;
    private readonly Action<string> onClosed;
    public DateTimeOffset ExpiresAt{get;}
    private IRoomSimulation? arena;
    private readonly RoomSimulationFactory factory;
    private int lastBroadcast=-1;
    private string state="waiting";
    public MatchRoom(DateTimeOffset expires,Action<string> onClosed,RoomSimulationFactory factory)
    {
        this.onClosed=onClosed;this.factory=factory;
        ExpiresAt=expires;
        waitUntil=DateTimeOffset.UtcNow.AddMinutes(2)<expires?DateTimeOffset.UtcNow.AddMinutes(2):expires;
    }

    public MatchPeer? Attach(int slot)
    {
        lock(gate)
        {
            if(state!="waiting"||DateTimeOffset.UtcNow>=waitUntil||slot<1||slot>4||peers.ContainsKey(slot))return null;
            var peer=new MatchPeer(slot);peers.Add(slot,peer);
            if(peers.Count==4)
            {
                try
                {
                    arena=factory.Create(RandomNumberGenerator.GetInt32(int.MaxValue));
                    state=arena.Ready?"running":"starting";
                    Broadcast();
                }
                catch(Exception){Finish("aborted");}
            }
            else peer.Frames.Writer.TryWrite(new SnapshotFrame(1,"waiting",0,480000,[],null));
            return peer;
        }
    }

    public void Submit(MatchPeer peer,ArenaInput input)
    {
        lock(gate)
        {
            if(state=="running"&&arena is not null&&peers.TryGetValue(peer.Slot,out var actual)&&actual==peer)
                arena.Submit(peer.Slot,input);
        }
    }

    public void Detach(MatchPeer peer)
    {
        lock(gate)
        {
            if(!peers.TryGetValue(peer.Slot,out var actual)||actual!=peer)return;
            peers.Remove(peer.Slot);peer.Frames.Writer.TryComplete();
            if(state=="waiting"||state=="starting"||state=="running")Finish("aborted");
        }
    }

    public void Step(DateTimeOffset now)
    {
        lock(gate)
        {
            if(state=="waiting"&&now>=waitUntil){Finish("aborted");return;}
            if((state!="running"&&state!="starting")||arena is null)return;
            if(now>=ExpiresAt){Finish("aborted");return;}
            arena.Step();
            if(arena.Failed){Finish("aborted");return;}
            if(!arena.Ready)return;
            var frame=arena.Frame;
            if(frame is null)return;
            if(state=="starting"){state="running";Broadcast();}
            if(frame.RemainingMs==0){Finish("finished");return;}
            if(frame.Tick!=lastBroadcast&&frame.Tick%3==0)Broadcast();
        }
    }

    public void Abort()
    {
        lock(gate)
            if(state=="waiting"||state=="starting"||state=="running")Finish("aborted");
    }

    private void Broadcast()
    {
        var frame=arena?.Frame;
        var entities=frame?.Entities??[];
        var winners=state=="finished"?frame?.Winners??[]:[];
        lastBroadcast=frame?.Tick??0;
        foreach(var peer in peers.Values)
        {
            string? outcome=state!="finished"?null:winners.Contains(peer.Slot)?(winners.Length==1?"win":"draw"):"loss";
            peer.Frames.Writer.TryWrite(new SnapshotFrame(1,state=="starting"?"waiting":state,frame?.Tick??0,frame?.RemainingMs??480000,
                entities,frame is null?null:frame.Private[peer.Slot-1],outcome,frame?.Smoke,arena?.Map??ArenaLayout.Flat));
        }
    }
    private void Finish(string terminal)
    {
        state=terminal;Broadcast();
        arena?.Dispose();
        foreach(var peer in peers.Values)peer.Frames.Writer.TryComplete();
        onClosed(terminal=="finished"?"completed":"aborted");
    }
}

internal sealed class MatchDirectory(PracticeClosureQueue closures,RoomSimulationFactory factory) : BackgroundService
{
    private readonly object gate=new();
    private readonly Dictionary<Guid,MatchRoom> rooms=new();
    public (MatchRoom Room,MatchPeer Peer)? Attach(HarnessAdmission admission)
    {
        if(admission.Kind!="practice"||admission.Population!=4||admission.Mode!="deathmatch"||admission.PolicyVersion!="alpha-v1"||
            admission.MatchExpiresAt<=DateTimeOffset.UtcNow||admission.Slot<1||admission.Slot>4)return null;
        lock(gate)
        {
            if(!rooms.TryGetValue(admission.MatchId,out var room))
            {
                if(rooms.Count>=32)return null;
                room=new MatchRoom(admission.MatchExpiresAt,state=>closures.Items.Writer.TryWrite(new PracticeClosure(admission.MatchId,state)),factory);
                rooms.Add(admission.MatchId,room);
            }
            var peer=room.Attach(admission.Slot);
            return peer is null?null:(room,peer);
        }
    }
    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        lock(gate)
            foreach(var room in rooms.Values)room.Abort();
        await base.StopAsync(cancellationToken);
    }
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer=new PeriodicTimer(TimeSpan.FromSeconds(1d/AuthoritativeArena.TickRate));
        while(await timer.WaitForNextTickAsync(stoppingToken))
        {
            var now=DateTimeOffset.UtcNow;
            lock(gate)
            {
                foreach(var room in rooms.Values)room.Step(now);
                // Retain tombstones for the lease to prevent restarting an aborted match.
                foreach(var id in rooms.Where(p=>p.Value.ExpiresAt<=now).Select(p=>p.Key).ToArray())
                    rooms.Remove(id);
            }
        }
    }
}

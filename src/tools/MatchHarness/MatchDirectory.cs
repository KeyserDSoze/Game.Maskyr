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
    private AuthoritativeArena? arena;
    private string state="waiting";
    public MatchRoom(DateTimeOffset expires,Action<string> onClosed)
    {
        this.onClosed=onClosed;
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
                arena=new AuthoritativeArena(new[]{1,2,3,4},24,RandomNumberGenerator.GetInt32(int.MaxValue),480);
                state="running";
                Broadcast();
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
            if(state=="waiting"||state=="running")Finish("aborted");
        }
    }

    public void Step(DateTimeOffset now)
    {
        lock(gate)
        {
            if(state=="waiting"&&now>=waitUntil){Finish("aborted");return;}
            if(state!="running"||arena is null)return;
            if(now>=ExpiresAt){Finish("aborted");return;}
            arena.Step();
            if(arena.Finished){Finish("finished");return;}
            if(arena.Tick%3==0)Broadcast();
        }
    }

    private void Broadcast()
    {
        var entities=arena?.PublicSnapshot()??[];
        var winners=state=="finished"&&arena is not null?arena.Winners():Array.Empty<int>();
        foreach(var peer in peers.Values)
        {
            string? outcome=state!="finished"?null:winners.Contains(peer.Slot)?(winners.Length==1?"win":"draw"):"loss";
            peer.Frames.Writer.TryWrite(new SnapshotFrame(1,state,arena?.Tick??0,arena?.RemainingMs??0,
                entities,arena?.PrivateFor(peer.Slot),outcome,arena?.PublicSmoke()));
        }
    }
    private void Finish(string terminal)
    {
        state=terminal;Broadcast();
        foreach(var peer in peers.Values)peer.Frames.Writer.TryComplete();
        onClosed(terminal=="finished"?"completed":"aborted");
    }
}

internal sealed class MatchDirectory(PracticeClosureQueue closures) : BackgroundService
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
                room=new MatchRoom(admission.MatchExpiresAt,state=>closures.Items.Writer.TryWrite(new PracticeClosure(admission.MatchId,state)));
                rooms.Add(admission.MatchId,room);
            }
            var peer=room.Attach(admission.Slot);
            return peer is null?null:(room,peer);
        }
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

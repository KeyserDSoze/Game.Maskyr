using System.Security.Cryptography;
using System.Threading.Channels;
using Maskyr.Rules;

namespace Game.Maskyr.MatchHarness;

internal sealed record SnapshotFrame(int Version,string State,int Tick,long RemainingMs,ArenaEntity[] Entities,ArenaPrivate? Self,string? Outcome=null,ArenaSmoke[]? Smoke=null,string Map=ArenaLayout.Flat,string Mode=PracticeModeCatalog.Deathmatch);
internal sealed class MatchPeer(int slot)
{
    public int Slot{get;}=slot;
    public Channel<SnapshotFrame> Frames{get;}=Channel.CreateBounded<SnapshotFrame>(
        new BoundedChannelOptions(2){FullMode=BoundedChannelFullMode.DropOldest,SingleReader=true,SingleWriter=false});
}

internal interface ISocketRoom
{
    void Submit(MatchPeer peer,ArenaInput input);
    void Detach(MatchPeer peer);
}

internal sealed class MatchRoom:ISocketRoom
{
    private readonly object gate=new();
    private readonly Dictionary<int,MatchPeer> peers=new();
    private readonly Dictionary<int,Guid> roster=new();
    private readonly Dictionary<int,long> disconnected=new();
    private readonly TimeProvider clock;
    private readonly int reconnectSeconds;
    private readonly DateTimeOffset waitUntil;
    private readonly Action<string,HarnessScore[]?> onClosed;
    public DateTimeOffset ExpiresAt{get;}
    public string Mode{get;}
    private IRoomSimulation? arena;
    private readonly RoomSimulationFactory factory;
    private int lastBroadcast=-1;
    private string state="waiting";
    public MatchRoom(DateTimeOffset expires,Action<string,HarnessScore[]?> onClosed,RoomSimulationFactory factory,string mode,int reconnectSeconds,TimeProvider? clock=null)
    {
        this.onClosed=onClosed;this.factory=factory;Mode=mode;this.reconnectSeconds=reconnectSeconds;
        this.clock=clock??TimeProvider.System;
        ExpiresAt=expires;
        var cap=this.clock.GetUtcNow().AddMinutes(2);
        waitUntil=cap<expires?cap:expires;
    }

    public MatchPeer? Attach(int slot,Guid player,bool resumed)
    {
        lock(gate)
        {
            var now=clock.GetUtcNow();
            if(player==Guid.Empty||slot<1||slot>4||peers.ContainsKey(slot)||now>=ExpiresAt)return null;
            if(resumed)
            {
                if(state!="running"||!roster.TryGetValue(slot,out var original)||original!=player||
                    !disconnected.TryGetValue(slot,out var detachedAt)||ResumeExpired(detachedAt))return null;
                disconnected.Remove(slot);
                var recovered=new MatchPeer(slot);peers.Add(slot,recovered);Broadcast();return recovered;
            }
            if(state!="waiting"||now>=waitUntil||roster.ContainsKey(slot)||roster.ContainsValue(player))return null;
            roster.Add(slot,player);
            var peer=new MatchPeer(slot);peers.Add(slot,peer);
            if(peers.Count==4)
            {
                try
                {
                    arena=factory.Create(RandomNumberGenerator.GetInt32(int.MaxValue),Mode);
                    state=arena.Ready?"running":"starting";
                    Broadcast();
                }
                catch(Exception){Finish("aborted");}
            }
            else peer.Frames.Writer.TryWrite(new SnapshotFrame(1,"waiting",0,480000,[],null,Mode:Mode));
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
            if(state=="running"&&reconnectSeconds>0)
            {
                arena!.DiscardInput(peer.Slot);
                disconnected[peer.Slot]=clock.GetTimestamp();
            }
            else if(state=="waiting"||state=="starting"||state=="running")Finish("aborted");
        }
    }

    private bool ResumeExpired(long detachedAt)=>clock.GetElapsedTime(detachedAt)>=TimeSpan.FromSeconds(reconnectSeconds);

    public void Step(DateTimeOffset now)
    {
        lock(gate)
        {
            if(state=="waiting"&&now>=waitUntil){Finish("aborted");return;}
            if((state!="running"&&state!="starting")||arena is null)return;
            if(now>=ExpiresAt||disconnected.Values.Any(ResumeExpired)){Finish("aborted");return;}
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
            string? outcome=state!="finished"?null:winners.Contains(peer.Slot)?((Mode==PracticeModeCatalog.Manhunt?winners.Length==2:winners.Length==1)?"win":"draw"):"loss";
            peer.Frames.Writer.TryWrite(new SnapshotFrame(1,state=="starting"?"waiting":state,frame?.Tick??0,frame?.RemainingMs??480000,
                entities,frame is null?null:frame.Private[peer.Slot-1],outcome,frame?.Smoke,arena?.Map??ArenaLayout.Flat,Mode));
        }
    }
    private void Finish(string terminal)
    {
        state=terminal;Broadcast();
        HarnessScore[]? scores=terminal=="finished"&&arena?.Frame is { } final?
            final.Private.Select((view,index)=>new HarnessScore(index+1,view.Score)).ToArray():null;
        arena?.Dispose();
        foreach(var peer in peers.Values)peer.Frames.Writer.TryComplete();
        onClosed(terminal=="finished"?"completed":"aborted",scores);
    }
}

internal sealed class MatchDirectory(PracticeClosureQueue closures,RoomSimulationFactory factory,IConfiguration configuration) : BackgroundService
{
    private readonly object gate=new();
    private readonly Dictionary<Guid,MatchRoom> rooms=new();
    private readonly int reconnectSeconds=ReadReconnectSeconds(configuration);
    private static int ReadReconnectSeconds(IConfiguration configuration)
    {
        int seconds=configuration.GetValue("Harness:ReconnectSeconds",0);
        if(seconds<0||seconds>30)throw new InvalidOperationException("Invalid reconnect grace.");
        return seconds;
    }
    public (MatchRoom Room,MatchPeer Peer)? Attach(HarnessAdmission admission)
    {
        if(admission.Kind!="practice"||admission.Population!=4||!PracticeModeCatalog.Supports(admission.Mode)||admission.PolicyVersion!="alpha-v1"||
            admission.MatchExpiresAt<=DateTimeOffset.UtcNow||admission.Slot<1||admission.Slot>4)return null;
        lock(gate)
        {
            if(!rooms.TryGetValue(admission.MatchId,out var room))
            {
                if(admission.Resumed||rooms.Count>=32)return null;
                room=new MatchRoom(admission.MatchExpiresAt,(state,scores)=>closures.Items.Writer.TryWrite(new PracticeClosure(admission.MatchId,state,scores)),factory,admission.Mode,reconnectSeconds);
                rooms.Add(admission.MatchId,room);
            }
            if(room.Mode!=admission.Mode||room.ExpiresAt!=admission.MatchExpiresAt)return null;
            var peer=room.Attach(admission.Slot,admission.PlayerId,admission.Resumed);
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

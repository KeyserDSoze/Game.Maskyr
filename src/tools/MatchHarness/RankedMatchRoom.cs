using Maskyr.Rules;

namespace Game.Maskyr.MatchHarness;

internal sealed record RankedRoomStatus(Guid MatchId,string State,int Admitted,int Connected,DateTimeOffset ExpiresAt);

// The room is the only owner of the run proof. No public snapshot contains it.
internal sealed class RankedMatchRoom:ISocketRoom,IDisposable
{
    private readonly object gate=new();
    private readonly WorkerAllocation allocation;
    private readonly ArenaLoadout[] pins;
    private readonly IRankedWorkerClient client;
    private readonly Func<IRoomSimulation> create;
    private readonly TimeProvider clock;
    private readonly DateTimeOffset waitUntil;
    private readonly Dictionary<int,MatchPeer> peers=new();
    private readonly HashSet<int> admitted=new();
    private readonly HashSet<int> resumed=new();
    private readonly Dictionary<int,(long DetachedAt,Task<bool> Open)> disconnected=new();
    private readonly bool allowResume;
    private static readonly TimeSpan ResumeGrace=TimeSpan.FromSeconds(15);
    private IRoomSimulation? simulation;
    private SceneBridgeFrame? terminal;
    private Task<bool>? start,settlement;
    private long startedAt;
    private DateTimeOffset retryAt;
    private int attempts,lastBroadcast=-1;
    private string state="waiting";
    public Guid MatchId=>allocation.Grant.MatchId;
    public DateTimeOffset ExpiresAt=>allocation.Grant.ExpiresAt;
    public string State{get{lock(gate)return state;}}
    public RankedRoomStatus Status
    {
        get{lock(gate)return new(MatchId,state,admitted.Count,peers.Count,ExpiresAt);}
    }
    // Never revoke a run whose terminal result might be committed.
    public bool TryAbort()
    {
        lock(gate)
        {
            if(state is "settling" or "finished" or "unconfirmed")return false;
            AbortCore();return true;
        }
    }

    public RankedMatchRoom(WorkerAllocation allocation,IRankedWorkerClient client,Func<IRoomSimulation> create,TimeProvider clock,bool allowResume=false)
    {
        this.allowResume=allowResume;
        this.allocation=new WorkerAllocation(allocation.Grant,allocation.Loadouts.Select(p=>p with {Skills=p.Skills.ToArray()}).ToArray());
        pins=RankedWorkerFrames.Loadouts(this.allocation.Loadouts);
        this.client=client;this.create=create;this.clock=clock;
        // The backend admission window remains authoritative; this is a conservative local cap.
        var cap=clock.GetUtcNow().AddMinutes(2);
        var leaseCap=ExpiresAt.AddSeconds(-480);
        waitUntil=cap<leaseCap?cap:leaseCap;
    }

    public bool CanIssue(Guid player)
    {
        lock(gate)return state=="waiting"&&clock.GetUtcNow()<waitUntil&&
            allocation.Loadouts.Any(p=>p.PlayerId==player&&!admitted.Contains(p.Slot));
    }
    public Task<WorkerTicket?> IssueAsync(Guid player,CancellationToken ct)=>
        CanIssue(player)?client.IssueTicketAsync(allocation.Grant,player,ct):Task.FromResult<WorkerTicket?>(null);

    public async Task<MatchPeer?> AdmitAsync(string ticket,CancellationToken ct)
    {
        bool resume;
        lock(gate)
        {
            resume=state=="running"&&allowResume&&clock.GetUtcNow()<ExpiresAt&&
                disconnected.Values.Any(d=>d.Open.IsCompletedSuccessfully&&d.Open.Result&&clock.GetElapsedTime(d.DetachedAt)<ResumeGrace);
            if(!resume&&(state!="waiting"||clock.GetUtcNow()>=waitUntil))return null;
        }
        var pin=resume?await client.ResumeAsync(allocation,ticket,ct):await client.AdmitAsync(allocation,ticket,ct);
        return pin is null?null:resume?AttachResume(pin):Attach(pin);
    }

    internal MatchPeer? Attach(WorkerLoadout pin)
    {
        lock(gate)
        {
            if(state!="waiting"||clock.GetUtcNow()>=waitUntil||pin.Slot<1||pin.Slot>4||admitted.Contains(pin.Slot))return null;
            if(!MatchesPin(pin))return null;
            admitted.Add(pin.Slot);
            var peer=new MatchPeer(pin.Slot);peers.Add(pin.Slot,peer);
            peer.Frames.Writer.TryWrite(new SnapshotFrame(1,"waiting",0,480000,[],null));
            if(admitted.Count==4)
            {
                try{simulation=create();state="preparing";}
                catch(Exception){AbortCore();}
            }
            return peer;
        }
    }

    private bool MatchesPin(WorkerLoadout pin)
    {
        var expected=allocation.Loadouts.SingleOrDefault(p=>p.Slot==pin.Slot);
        return expected is not null&&pin.PlayerId==expected.PlayerId&&pin.PolicyVersion==expected.PolicyVersion&&
            pin.CharacterId==expected.CharacterId&&pin.Skills is not null&&pin.Skills.SequenceEqual(expected.Skills);
    }

    private MatchPeer? AttachResume(WorkerLoadout pin)
    {
        lock(gate)
        {
            if(!allowResume||state!="running"||clock.GetUtcNow()>=ExpiresAt||!MatchesPin(pin)||
                !admitted.Contains(pin.Slot)||resumed.Contains(pin.Slot)||peers.ContainsKey(pin.Slot)||
                !disconnected.TryGetValue(pin.Slot,out var grace)||clock.GetElapsedTime(grace.DetachedAt)>=ResumeGrace||
                !grace.Open.IsCompletedSuccessfully||!grace.Open.Result)return null;
            disconnected.Remove(pin.Slot);resumed.Add(pin.Slot);
            var peer=new MatchPeer(pin.Slot);peers.Add(pin.Slot,peer);
            Broadcast("running",simulation!.Frame);
            return peer;
        }
    }

    public void Submit(MatchPeer peer,ArenaInput input)
    {
        lock(gate)
            if(state=="running"&&simulation is not null&&peers.TryGetValue(peer.Slot,out var actual)&&actual==peer)
                simulation.Submit(peer.Slot,input);
    }
    public void Detach(MatchPeer peer)
    {
        lock(gate)
        {
            if(!peers.TryGetValue(peer.Slot,out var actual)||actual!=peer)return;
            peers.Remove(peer.Slot);peer.Frames.Writer.TryComplete();
            if(state=="running"&&allowResume&&!resumed.Contains(peer.Slot)&&!disconnected.ContainsKey(peer.Slot))
            {
                simulation!.DiscardInput(peer.Slot);
                var player=allocation.Loadouts.Single(p=>p.Slot==peer.Slot).PlayerId;
                long detachedAt=clock.GetTimestamp();
                disconnected.Add(peer.Slot,(detachedAt,Call(()=>client.OpenResumeAsync(allocation.Grant,player,CancellationToken.None))));
            }
            else if(state is "waiting" or "preparing" or "authorizing" or "running")AbortCore();
        }
    }

    public void Step()
    {
        lock(gate)
        {
            if(state is "aborted" or "finished" or "unconfirmed")return;
            var now=clock.GetUtcNow();
            // The durable reply remains authoritative even if it is observed at the lease boundary.
            if(state=="settling"&&settlement is {IsCompletedSuccessfully:true}&&settlement.Result)
            {Finish("finished");return;}
            if(now>=ExpiresAt)
            {
                if(state=="settling"){Finish("unconfirmed");return;}
                AbortCore();return;
            }
            if((state is "waiting" or "preparing" or "authorizing")&&now>=waitUntil)
            {AbortCore();return;}
            try
            {
                switch(state)
                {
                    case "preparing":
                        simulation!.PollReady();
                        if(simulation.Failed){AbortCore();return;}
                        if(!simulation.Ready)return;
                        var initial=simulation.Frame;
                        if(initial is null||!ValidInitial(initial))
                        {AbortCore();return;}
                        state="authorizing";
                        start=Call(()=>client.StartAsync(allocation.Grant,CancellationToken.None));
                        return;
                    case "authorizing":
                        if(start is null||!start.IsCompleted)return;
                        if(!start.IsCompletedSuccessfully||!start.Result)
                        {Observe(start);AbortCore();return;}
                        startedAt=clock.GetTimestamp();state="running";Broadcast("running",simulation!.Frame);return;
                    case "running":
                        if(disconnected.Values.Any(d=>clock.GetElapsedTime(d.DetachedAt)>=ResumeGrace||
                            (d.Open.IsCompleted&&(!d.Open.IsCompletedSuccessfully||!d.Open.Result))))
                        {AbortCore();return;}
                        simulation!.Step();
                        if(simulation.Failed){AbortCore();return;}
                        var frame=simulation.Frame;
                        if(frame is null)return;
                        if(frame.RemainingMs==0)
                        {
                            _=RankedWorkerFrames.TerminalScores(frame,pins);
                            terminal=frame;state="settling";simulation.Dispose();
                            Broadcast("settling",terminal);return;
                        }
                        if(frame.Tick!=lastBroadcast&&frame.Tick%3==0)Broadcast("running",frame);
                        return;
                    case "settling":
                        if(settlement is not null)
                        {
                            if(!settlement.IsCompleted)return;
                            if(settlement.IsCompletedSuccessfully)
                            {Finish(settlement.Result?"finished":"unconfirmed");return;}
                            var error=settlement.Exception?.GetBaseException();
                            if(attempts>=3||!(settlement.IsCanceled||error is HttpRequestException or OperationCanceledException or IOException))
                            {Finish("unconfirmed");return;}
                            settlement=null;retryAt=now.AddMilliseconds(500*attempts);
                        }
                        if(clock.GetElapsedTime(startedAt)<TimeSpan.FromSeconds(480)||now<retryAt)return;
                        attempts++;
                        settlement=Call(()=>client.SettleFrameAsync(allocation,terminal!,CancellationToken.None));
                        return;
                }
            }
            catch(Exception)
            {
                if(state=="settling")Finish("unconfirmed");
                else AbortCore();
            }
        }
    }

    private bool ValidInitial(SceneBridgeFrame frame)
    {
        if(frame.Tick!=0||frame.RemainingMs!=480000||frame.Private is not {Length:4}||
            frame.Entities is null||frame.Entities.Length<4||frame.Entities.Length>SceneBridgeCodec.MaxCrowd+4||
            frame.Private.Select(p=>p.EntityId).Distinct().Count()!=4||
            frame.Entities.Select(e=>e.EntityId).Distinct().Count()!=frame.Entities.Length||
            frame.Winners is not {Length:0})return false;
        for(int i=0;i<4;i++)
        {
            var view=frame.Private[i];
            if(view.EntityId<=0||view.EquippedMask!=pins[i].EquippedMask||view.Score!=0||view.AcknowledgedSequence!=0||
                !frame.Entities.Any(e=>e.EntityId==view.EntityId&&e.Appearance==pins[i].Appearance))return false;
        }
        return true;
    }

    private static Task<bool> Call(Func<Task<bool>> action)
    {
        try{return action();}
        catch(Exception error){return Task.FromException<bool>(error);}
    }
    private static void Observe(Task? task)
    {
        if(task is not null)_=task.ContinueWith(t=>{_=t.Exception;},TaskScheduler.Default);
    }

    private void Broadcast(string wireState,SceneBridgeFrame? frame)
    {
        lastBroadcast=frame?.Tick??0;
        foreach(var peer in peers.Values)
        {
            string? outcome=wireState!="finished"||frame is null?null:
                frame.Winners.Contains(peer.Slot)?(frame.Winners.Length==1?"win":"draw"):"loss";
            peer.Frames.Writer.TryWrite(new SnapshotFrame(1,wireState,frame?.Tick??0,frame?.RemainingMs??480000,
                frame?.Entities??[],frame is null?null:frame.Private[peer.Slot-1],outcome,frame?.Smoke,simulation?.Map??ArenaLayout.Flat));
        }
    }
    private void Finish(string result)
    {
        state=result;
        // Aborted frames need not reveal a partially initialized private roster.
        Broadcast(result,result=="aborted"?null:terminal);
        simulation?.Dispose();
        Observe(start);Observe(settlement);
        foreach(var grace in disconnected.Values)Observe(grace.Open);
        disconnected.Clear();
        foreach(var peer in peers.Values)peer.Frames.Writer.TryComplete();
    }
    private void AbortCore()
    {
        if(state is "aborted" or "finished" or "unconfirmed")return;
        if(state=="settling"){Finish("unconfirmed");return;}
        Observe(Call(()=>client.AbortAsync(allocation.Grant,CancellationToken.None)));
        Finish("aborted");
    }

    public void Dispose()
    {
        lock(gate)AbortCore();
    }
}

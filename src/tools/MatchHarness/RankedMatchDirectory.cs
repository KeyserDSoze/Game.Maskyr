using System.Security.Cryptography;

namespace Game.Maskyr.MatchHarness;

internal sealed class RankedMatchDirectory(IRankedWorkerClient client,RoomSimulationFactory factory,TimeProvider clock,IConfiguration configuration):BackgroundService
{
    private readonly object gate=new();
    private readonly SemaphoreSlim allocationGate=new(1,1);
    private readonly Dictionary<Guid,RankedMatchRoom> rooms=new();
    private bool stopping;
    private readonly bool allowResume=configuration.GetValue<bool>("RankedWorker:ReconnectEnabled");

    public async Task<(Guid MatchId,DateTimeOffset ExpiresAt)?> AllocateAsync(Guid[] players,CancellationToken ct)
    {
        var selected=await AllocatePoolAsync(players,true,ct);
        return selected is { } room?(room.MatchId,room.ExpiresAt):null;
    }

    public Task<(Guid MatchId,DateTimeOffset ExpiresAt,Guid[] Players)?> AllocateNextAsync(Guid[] candidates,CancellationToken ct)=>
        AllocatePoolAsync(candidates,false,ct);

    public Task<(Guid MatchId,DateTimeOffset ExpiresAt,Guid[] Players)?> AllocateQueuedAsync(CancellationToken ct)=>
        AllocateCoreAsync(client.AllocateQueuedAsync,null,false,ct,queued:true);

    private Task<(Guid MatchId,DateTimeOffset ExpiresAt,Guid[] Players)?> AllocatePoolAsync(Guid[] players,bool exact,CancellationToken ct)
    {
        if(players is not {Length:>=4 and <=16}||(exact&&players.Length!=4)||
            players.Any(p=>p==Guid.Empty)||players.Distinct().Count()!=players.Length)
            return Task.FromResult<(Guid,DateTimeOffset,Guid[]) ?>(null);
        var pool=players.ToArray();
        return AllocateCoreAsync(token=>exact?client.AllocateAsync(pool,token):client.AllocateNextAsync(pool,token),pool,exact,ct);
    }

    private async Task<(Guid MatchId,DateTimeOffset ExpiresAt,Guid[] Players)?> AllocateCoreAsync(
        Func<CancellationToken,Task<WorkerAllocation?>> allocate,Guid[]? pool,bool exact,CancellationToken ct,bool queued=false)
    {
        if(!await allocationGate.WaitAsync(0,ct))return null;
        try
        {
            lock(gate)if(stopping||rooms.Count>=8)return null;
            var allocation=await allocate(ct);
            if(allocation is null)return null;
            // Do not revoke an already retained grant if a malfunctioning transport repeats a match ID.
            lock(gate)if(rooms.ContainsKey(allocation.Grant.MatchId))return null;
            RankedMatchRoom? room=null;
            try
            {
                var selected=allocation.Loadouts.OrderBy(p=>p.Slot).Select(p=>p.PlayerId).ToArray();
                _=RankedWorkerFrames.Loadouts(allocation.Loadouts);
                if(pool is not null)
                {
                    var positions=selected.Select(p=>Array.IndexOf(pool,p)).ToArray();
                    if(positions.Any(p=>p<0)||!positions.SequenceEqual(positions.OrderBy(p=>p))||
                        (exact&&!selected.SequenceEqual(pool)))return null;
                }
                room=new RankedMatchRoom(allocation,client,()=>factory.CreateRanked(RandomNumberGenerator.GetInt32(int.MaxValue),allocation),clock,allowResume);
                lock(gate)
                {
                    if(stopping||!rooms.TryAdd(room.MatchId,room))return null;
                }
                // The socket directory owns the room before the backend can deliver tickets.
                // Keep the tombstone on failure, and abort only through the pre-terminal guard.
                if(queued)
                {
                    bool ready;
                    try{ready=await client.MarkReadyAsync(allocation.Grant,ct);}
                    catch(OperationCanceledException) when(ct.IsCancellationRequested)
                    {room.TryAbort();throw;}
                    catch(Exception){room.TryAbort();return null;}
                    if(!ready){room.TryAbort();return null;}
                }
                lock(gate)if(stopping)return null;
                if(room.State=="aborted")return null;
                return (room.MatchId,room.ExpiresAt,selected);
            }
            finally
            {
                bool retained;
                lock(gate)retained=room is not null&&rooms.TryGetValue(room.MatchId,out var stored)&&ReferenceEquals(stored,room);
                if(!retained)
                {
                    if(room is not null)room.Dispose();
                    else
                    {
                        try{await client.AbortAsync(allocation.Grant,CancellationToken.None);}
                        catch(Exception){/* Lease reconciliation remains the fallback. */}
                    }
                }
            }
        }
        finally{allocationGate.Release();}
    }

    private RankedMatchRoom? Find(Guid matchId)
    {
        lock(gate)return !stopping&&rooms.TryGetValue(matchId,out var room)?room:null;
    }

    public RankedRoomStatus? GetStatus(Guid matchId)=>Find(matchId)?.Status;
    public bool? Abort(Guid matchId)=>Find(matchId)?.TryAbort();

    public Task<WorkerTicket?> IssueAsync(Guid matchId,Guid player,CancellationToken ct)=>
        Find(matchId)?.IssueAsync(player,ct)??Task.FromResult<WorkerTicket?>(null);

    public async Task<(ISocketRoom Room,MatchPeer Peer)?> AttachAsync(Guid matchId,string ticket,CancellationToken ct)
    {
        var room=Find(matchId);
        if(room is null)return null;
        var peer=await room.AdmitAsync(ticket,ct);
        return peer is null?null:(room,peer);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer=new PeriodicTimer(TimeSpan.FromSeconds(1d/global::Maskyr.Rules.AuthoritativeArena.TickRate));
        while(await timer.WaitForNextTickAsync(stoppingToken))
        {
            RankedMatchRoom[] snapshot;
            lock(gate)snapshot=rooms.Values.ToArray();
            foreach(var room in snapshot)room.Step();
            var now=clock.GetUtcNow();
            lock(gate)
                foreach(var room in snapshot.Where(r=>r.ExpiresAt<=now))
                    if(rooms.Remove(room.MatchId))room.Dispose();
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        RankedMatchRoom[] snapshot;
        lock(gate){stopping=true;snapshot=rooms.Values.ToArray();}
        foreach(var room in snapshot)room.Dispose();
        await base.StopAsync(cancellationToken);
    }
}

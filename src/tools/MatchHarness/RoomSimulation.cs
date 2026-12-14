using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using Maskyr.Rules;

namespace Game.Maskyr.MatchHarness;

internal interface IRoomSimulation:IDisposable
{
    string Map{get;}
    bool Ready{get;}
    bool Failed{get;}
    SceneBridgeFrame? Frame{get;}
    void Submit(int slot,ArenaInput input);
    void DiscardInput(int slot);
    void PollReady();
    void Step();
}

internal sealed class FlatRoomSimulation(int seed,int crowd,string mode=PracticeModeCatalog.Deathmatch,ArenaLoadout[]? loadouts=null):IRoomSimulation
{
    private readonly AuthoritativeArena arena=new(new[]{1,2,3,4},crowd,seed,480,new FlatArenaWorld(),mode,loadouts);
    public string Map=>ArenaLayout.Flat;
    public bool Ready=>true;
    public bool Failed=>false;
    public SceneBridgeFrame Frame=>SceneBridgeFrame.Capture(arena);
    public void Submit(int slot,ArenaInput input)=>arena.Submit(slot,input);
    public void DiscardInput(int slot)=>arena.DiscardInput(slot);
    public void PollReady(){}
    public void Step()=>arena.Step();
    public void Dispose(){}
}

internal sealed record UnrealWorkerOptions(string Library,string Project);

internal sealed class RoomSimulationFactory
{
    private readonly string? executable;
    private readonly UnrealWorkerOptions? unreal;
    private readonly int crowd;
    public RoomSimulationFactory(IConfiguration configuration)
    {
        executable=configuration["Harness:SceneExecutable"];
        string? unrealExecutable=configuration["Harness:UnrealWorkerExecutable"];
        bool unrealRequested=!string.IsNullOrWhiteSpace(unrealExecutable)||
            !string.IsNullOrWhiteSpace(configuration["Harness:UnrealLibrary"])||
            !string.IsNullOrWhiteSpace(configuration["Harness:UnrealProject"]);
        if(unrealRequested)
        {
            if(!string.IsNullOrWhiteSpace(executable))throw new InvalidOperationException("Configure only one scene provider.");
            if(!OperatingSystem.IsWindows()||!Environment.Is64BitProcess)
                throw new PlatformNotSupportedException("Embedded Unreal requires Win64.");
            if(string.IsNullOrWhiteSpace(unrealExecutable))throw new InvalidOperationException("Missing Unreal worker executable.");
            executable=Path.GetFullPath(unrealExecutable);
            string library=Path.GetFullPath(configuration["Harness:UnrealLibrary"]??throw new InvalidOperationException("Missing Unreal library."));
            string project=Path.GetFullPath(configuration["Harness:UnrealProject"]??throw new InvalidOperationException("Missing Unreal project."));
            if(!File.Exists(library)||!File.Exists(project))throw new InvalidOperationException("Configured Unreal files missing.");
            unreal=new UnrealWorkerOptions(library,project);
        }
        if(!string.IsNullOrWhiteSpace(executable))
        {
            executable=Path.GetFullPath(executable);
            if(!File.Exists(executable))throw new InvalidOperationException("Configured scene executable is missing.");
        }
        crowd=configuration.GetValue("Harness:Crowd",24);
        if(crowd<0||crowd>SceneBridgeCodec.MaxCrowd)
            throw new InvalidOperationException("Invalid configured crowd.");
    }
    // Only the trusted ranked orchestrator can choose the restricted path.
    public IRoomSimulation CreateRanked(int seed,WorkerAllocation allocation)=>
        Create(seed,PracticeModeCatalog.Deathmatch,RankedWorkerFrames.Loadouts(allocation.Loadouts));
    public IRoomSimulation Create(int seed,string mode=PracticeModeCatalog.Deathmatch,ArenaLoadout[]? loadouts=null)=>string.IsNullOrEmpty(executable)?
        new FlatRoomSimulation(seed,crowd,mode,loadouts):new UnityRoomSimulation(executable,seed,crowd,mode,loadouts,unreal);
}

// One unsent command per slot, coalesced against the worker's actual
// acknowledged sequence, not merely the last command received from a socket.
internal sealed class NativeInputMailbox
{
    private readonly ArenaInput?[] pending=new ArenaInput?[4];
    private readonly int[] accepted=new int[4];
    private readonly int[] highestSent=new int[4];
    public int[] HighestSent=>highestSent;

    public bool Offer(SceneBridgeFrame frame,int slot,ArenaInput input)
    {
        if(slot<1||slot>4||frame.RemainingMs==0||frame.Private.Length!=4)return false;
        int index=slot-1;
        var own=frame.Private[index];
        if(!own.Alive||input.Sequence<=Math.Max(accepted[index],own.AcknowledgedSequence)||
            (long)input.Sequence-own.AcknowledgedSequence>1024||
            !(input.X>=-1&&input.X<=1)||!(input.Z>=-1&&input.Z<=1)||!ArenaSkillCatalog.IsValid(input.Ability))
            return false;
        accepted[index]=input.Sequence;
        if(pending[index] is { } old)
            input=new ArenaInput(input.Sequence,input.X,input.Z,input.Strike||old.Strike,old.Ability!=0?old.Ability:input.Ability);
        pending[index]=input;
        return true;
    }

    // Do not synthesize a neutral sequence or rewind the accepted watermark.
    // The dispatched batch belongs to the worker and cannot be recalled here.
    public void DiscardInput(int slot)
    {
        if(slot>=1&&slot<=4)pending[slot-1]=null;
    }

    public SceneInput[] TakeBatch()
    {
        var batch=new List<SceneInput>(4);
        for(int i=0;i<4;i++)
        {
            if(pending[i] is not { } input)continue;
            batch.Add(new SceneInput(i+1,input));
            highestSent[i]=Math.Max(highestSent[i],input.Sequence);
            pending[i]=null;
        }
        return batch.ToArray();
    }

    public void Observe(SceneBridgeFrame frame)
    {
        for(int i=0;i<4;i++)
        {
            var own=frame.Private[i];
            if(!own.Alive||frame.RemainingMs==0||
                (pending[i] is { } input&&input.Sequence<=own.AcknowledgedSequence))
                pending[i]=null;
            accepted[i]=Math.Max(own.AcknowledgedSequence,pending[i]?.Sequence??0);
        }
    }
}

// One process per room. Only one bounded exchange outstanding; never block the gateway tick.
// No fallback to flat rules if the explicitly configured Unity worker fails.
internal sealed class UnityRoomSimulation:IRoomSimulation
{
    private readonly CancellationTokenSource stop=new();
    private readonly Task<WorkerConnection> starting;
    private readonly NativeInputMailbox mailbox=new();
    private WorkerConnection? worker;
    private Task<SceneBridgeFrame>? exchange;
    private SceneBridgeFrame? frame;
    private bool failed,disposed;
    public string Map=>ArenaLayout.Courtyard;
    public bool Ready=>frame is not null&&!failed;
    public bool Failed=>failed;
    public SceneBridgeFrame? Frame=>frame;

    public UnityRoomSimulation(string executable,int seed,int crowd,string mode=PracticeModeCatalog.Deathmatch,ArenaLoadout[]? loadouts=null,UnrealWorkerOptions? unreal=null)
    {
        var pins=ArenaLoadout.Validate(loadouts??Array.Empty<ArenaLoadout>(),mode);
        starting=Task.Run(()=>WorkerConnection.StartAsync(executable,seed,crowd,mode,pins,stop.Token,unreal));
    }

    public void Submit(int slot,ArenaInput input)
    {
        if(disposed||failed||frame is null)return;
        mailbox.Offer(frame,slot,input);
    }

    public void DiscardInput(int slot)=>mailbox.DiscardInput(slot);

    public void PollReady()
    {
        if(disposed||failed||worker is not null||!starting.IsCompleted)return;
        try
        {
            worker=starting.GetAwaiter().GetResult();
            frame=worker.Initial;
            mailbox.Observe(frame);
        }
        catch(Exception){failed=true;Dispose();}
    }

    public void Step()
    {
        PollReady();
        if(disposed||failed||worker is null)return;
        try
        {
            if(exchange is not null)
            {
                if(!exchange.IsCompleted)return;
                var next=exchange.GetAwaiter().GetResult();
                if(frame is null)throw new InvalidDataException("Worker frame missing.");
                SceneFrameContinuity.Validate(frame,next,mailbox.HighestSent,480000);
                mailbox.Observe(next);
                frame=next;exchange=null;
            }
            if(frame is null||frame.RemainingMs==0)return;
            exchange=worker.ExchangeAsync(mailbox.TakeBatch(),stop.Token);
        }
        catch(Exception){failed=true;Dispose();}
    }

    public void Dispose()
    {
        if(disposed)return;
        disposed=true;stop.Cancel();
        worker?.Dispose();
        // Startup can complete just after cancellation; always observe and dispose its result.
        _=starting.ContinueWith(task=>
        {
            if(task.Status==TaskStatus.RanToCompletion)task.Result.Dispose();
            else _=task.Exception;
            stop.Dispose();
        },TaskScheduler.Default);
        if(exchange is not null)_=exchange.ContinueWith(task=>{_=task.Exception;},TaskScheduler.Default);
    }

    private sealed class WorkerConnection:IDisposable
    {
        private readonly Process process;
        private readonly TcpClient socket;
        private readonly NetworkStream stream;
        private int closed;
        public SceneBridgeFrame Initial{get;}
        private WorkerConnection(Process process,TcpClient socket,SceneBridgeFrame initial)
        {this.process=process;this.socket=socket;stream=socket.GetStream();Initial=initial;}

        public static async Task<WorkerConnection> StartAsync(string executable,int seed,int crowd,string mode,ArenaLoadout[] loadouts,CancellationToken ct,UnrealWorkerOptions? unreal)
        {
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(60));
            var token=timeout.Token;
            var listener=new TcpListener(IPAddress.Loopback,0);
            Process? process=null;TcpClient? socket=null;
            try
            {
                listener.Start(1);
                int port=((IPEndPoint)listener.LocalEndpoint).Port;
                string secret=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
                var info=new ProcessStartInfo(executable){UseShellExecute=false,CreateNoWindow=true};
                if(unreal is null)
                {
                    info.ArgumentList.Add("-batchmode");info.ArgumentList.Add("-nographics");
                    info.ArgumentList.Add("-logFile");
                    info.ArgumentList.Add(Path.Combine(Path.GetTempPath(),"maskyr-scene-"+Guid.NewGuid().ToString("N")+".log"));
                }
                else
                {
                    info.Environment["MASKYR_UNREAL_LIBRARY"]=unreal.Library;
                    info.Environment["MASKYR_UNREAL_PROJECT"]=unreal.Project;
                }
                info.Environment["MASKYR_SCENE_PORT"]=port.ToString(System.Globalization.CultureInfo.InvariantCulture);
                info.Environment["MASKYR_SCENE_KEY"]=secret;
                info.Environment.Remove("MatchServer__Key");info.Environment.Remove("MASKYR_MATCH_SERVER_KEY");
                info.Environment.Remove("RankedWorker__Key");info.Environment.Remove("RankedWorker:Key");
                info.Environment.Remove("MASKYR_RANKED_WORKER_KEY");
                process=Process.Start(info)??throw new InvalidOperationException("Scene worker launch failed.");
                socket=await listener.AcceptTcpClientAsync(token);
                socket.NoDelay=true;
                var stream=socket.GetStream();
                var hello=await SceneBridgeCodec.ReadPacketAsync(stream,token);
                if(!CryptographicOperations.FixedTimeEquals(hello,Encoding.ASCII.GetBytes(secret)))
                    throw new InvalidDataException("Worker authentication failed.");
                await SceneBridgeCodec.WritePacketAsync(stream,SceneBridgeCodec.EncodeStart(seed,crowd,480,mode,loadouts),token);
                var initial=SceneBridgeCodec.DecodeSnapshot(await SceneBridgeCodec.ReadPacketAsync(stream,token));
                if(initial.Tick!=0||initial.RemainingMs!=480000||initial.Entities.Length!=crowd+4)
                    throw new InvalidDataException("Invalid worker initial state.");
                if(initial.Smoke.Length!=0||initial.Winners.Length!=0)
                    throw new InvalidDataException("Worker initial effects.");
                for(int i=0;i<4;i++)
                {
                    var own=initial.Private[i];
                    int appearance=loadouts.Length==0?i%AvatarCatalog.Count:loadouts[i].Appearance;
                    if(own.EquippedMask!=(loadouts.Length==0?255:loadouts[i].EquippedMask)||own.Score!=0||
                        own.AcknowledgedSequence!=0||!own.Alive||
                        !initial.Entities.Any(e=>e.EntityId==own.EntityId&&e.Appearance==appearance))
                        throw new InvalidDataException("Worker initial slot mismatch.");
                }
                return new WorkerConnection(process,socket,initial);
            }
            catch
            {
                socket?.Dispose();
                StopProcess(process);
                throw;
            }
            finally{listener.Stop();}
        }

        public async Task<SceneBridgeFrame> ExchangeAsync(SceneInput[] inputs,CancellationToken ct)
        {
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(3));
            await SceneBridgeCodec.WritePacketAsync(stream,SceneBridgeCodec.EncodeInputs(inputs),timeout.Token);
            return SceneBridgeCodec.DecodeSnapshot(await SceneBridgeCodec.ReadPacketAsync(stream,timeout.Token));
        }

        public void Dispose()
        {
            if(Interlocked.Exchange(ref closed,1)!=0)return;
            socket.Dispose();StopProcess(process);
        }
        private static void StopProcess(Process? process)
        {
            if(process is null)return;
            try{if(!process.HasExited)process.Kill(entireProcessTree:true);}
            catch(InvalidOperationException){}
            catch(System.ComponentModel.Win32Exception){}
            finally{process.Dispose();}
        }
    }
}

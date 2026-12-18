using System.Text.Json;
using Maskyr.Rules;

namespace Game.Maskyr.MatchHarness;

internal sealed record VerticalRoomFrame(int Tick,byte[][] Frames)
{
    internal byte[] For(int slot)=>Frames[slot-1];
}
internal interface IVerticalSimulation:IDisposable
{
    VerticalRoomFrame Initial{get;}
    Task<VerticalRoomFrame> StepAsync(VerticalCommand[] commands,CancellationToken ct);
}
internal sealed class ReferenceVerticalSimulation:IVerticalSimulation
{
    private readonly VerticalPracticeArena arena;
    private readonly string mode;
    public ReferenceVerticalSimulation(string mode,int seed,int[]? selected=null,int appearanceLimit=6,int catalogSize=4)
    {
        this.mode=mode;
        var d=VerticalDistrict.Create();
        arena=new VerticalPracticeArena(d,new SpatialBlockoutWorld(d),mode,seed,VerticalStudyRoster.Spawns(),VerticalStudyRoster.Civilians(),movingCrowd:true,selectedAppearances:selected,appearanceLimit:appearanceLimit,catalogSize:catalogSize);
    }
    private VerticalRoomFrame Capture()=>new(arena.Tick,Enumerable.Range(1,4).Select(s=>VerticalStudyExport.Snapshot(arena,s,mode)).ToArray());
    public VerticalRoomFrame Initial=>Capture();
    public Task<VerticalRoomFrame> StepAsync(VerticalCommand[] commands,CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        foreach(var c in commands)if(c.Detach)arena.Detach(c.Slot);else arena.Submit(c.Slot,c.Intent);
        arena.Step();return Task.FromResult(Capture());
    }
    public void Dispose(){}
}
internal sealed class NativeVerticalSimulation(VerticalWorkerConnection worker,string mode):IVerticalSimulation
{
    public VerticalRoomFrame Initial=>worker.Project(mode);
    public async Task<VerticalRoomFrame> StepAsync(VerticalCommand[] commands,CancellationToken ct)
    {
        await worker.StepAsync(commands,1,ct);
        return worker.Project(mode);
    }
    public void Dispose()=>worker.Dispose();
}
internal sealed class VerticalSimulationFactory
{
    private readonly string provider;
    internal int AppearanceLimit{get;}
    internal int CatalogSize{get;}
    private readonly string executable="",library="",project="";
    public VerticalSimulationFactory(IConfiguration config)
    {
        provider=config["Harness:VerticalProvider"]??"";
        AppearanceLimit=config.GetValue<int?>("Harness:CrowdAppearanceLimit")??6;
        CatalogSize=config["Harness:VerticalCatalog"] switch{null or "" or "alpha-v1"=>4,"social-v2"=>8,_=>throw new InvalidOperationException("Unknown vertical catalog.")};
        if(AppearanceLimit is not (4 or 6 or 8))throw new InvalidOperationException("Crowd appearance limit must be 4, 6 or 8.");
        if(provider=="Reference")return;
        if(provider!="Unreal")throw new InvalidOperationException("Explicit vertical provider required.");
        if(!OperatingSystem.IsWindows()||!Environment.Is64BitProcess)throw new PlatformNotSupportedException("Native study requires Win64.");
        string FilePath(string key)
        {
            var path=Path.GetFullPath(config[key]??throw new InvalidOperationException("Missing native configuration."));
            if(!File.Exists(path))throw new InvalidOperationException("Native configuration file missing.");
            return path;
        }
        executable=FilePath("Harness:UnrealWorkerExecutable");library=FilePath("Harness:UnrealLibrary");project=FilePath("Harness:UnrealProject");
    }
    internal async Task<IVerticalSimulation> CreateAsync(string mode,CancellationToken ct,int[]? selected=null)
    {
        int seed=System.Security.Cryptography.RandomNumberGenerator.GetInt32(int.MaxValue);
        if(provider=="Reference")return new ReferenceVerticalSimulation(mode,seed,selected,AppearanceLimit,CatalogSize);
        return new NativeVerticalSimulation(await VerticalWorkerConnection.StartAsync(executable,library,project,mode,seed,ct,selected,AppearanceLimit,CatalogSize),mode);
    }
}

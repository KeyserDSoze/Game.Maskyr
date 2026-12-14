using System.Diagnostics;
using System.Text.Json;
using Maskyr.Rules;

namespace Game.Maskyr.MatchHarness;

// Explicit developer benchmark; no production capacity or real-time scheduling claim.
internal static class SimulationBenchmark
{
    private sealed record Result(string Mode,int Crowd,int Ticks,double StartupMs,double MedianMs,
        double P95Ms,double MaxMs,int OverTickBudget,int MaxBinarySnapshotBytes);
    public static async Task RunAsync(bool dedicated)
    {
        string? executable=Environment.GetEnvironmentVariable("Harness__SceneExecutable");
        if(dedicated&&(string.IsNullOrWhiteSpace(executable)||!File.Exists(executable)))
            throw new InvalidOperationException("Set Harness__SceneExecutable to the built dedicated server.");
        using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(8));
        var results=new List<Result>();
        foreach(int crowd in new[]{100,200,300})
        {
            timeout.Token.ThrowIfCancellationRequested();
            var startup=Stopwatch.StartNew();
            using IRoomSimulation room=dedicated?
                new UnityRoomSimulation(Path.GetFullPath(executable!),42,crowd):
                new FlatRoomSimulation(42,crowd);
            while(!room.Ready)
            {
                timeout.Token.ThrowIfCancellationRequested();
                room.Step();
                if(room.Failed)throw new InvalidOperationException("Simulation startup failed.");
                if(!room.Ready)await Task.Delay(2,timeout.Token);
            }
            double startupMs=startup.Elapsed.TotalMilliseconds;
            var first=room.Frame??throw new InvalidOperationException("Missing initial frame.");
            if(first.Entities.Length!=crowd+4||first.Private.Length!=4)
                throw new InvalidOperationException("Unexpected initial population.");
            var samples=new List<double>(300);
            int bytes=0,sequence=0;
            for(int i=0;i<330;i++)
            {
                timeout.Token.ThrowIfCancellationRequested();
                var current=room.Frame??throw new InvalidOperationException("Missing frame.");
                int tick=current.Tick;
                sequence++;
                // Four moving participants and occasional skill intents, with the same seed across runs.
                for(int slot=1;slot<=4;slot++)
                {
                    float axis=(i/30+slot)%2==0?.35f:-.35f;
                    int ability=i%90==0?2:0;
                    room.Submit(slot,new ArenaInput(sequence,axis,slot%2==0?.25f:-.25f,i%45==0,ability));
                }
                var watch=Stopwatch.StartNew();
                do
                {
                    room.Step();
                    if(room.Failed)throw new InvalidOperationException("Simulation exchange failed.");
                    if(room.Frame?.Tick>tick)break;
                    await Task.Delay(1,timeout.Token);
                }while(true);
                var frame=room.Frame??throw new InvalidOperationException("Missing completed frame.");
                if(frame.Tick!=tick+1||frame.Private.Length!=4)
                    throw new InvalidOperationException("Invalid simulation progression.");
                var packet=SceneBridgeCodec.EncodeSnapshot(frame);
                double elapsed=watch.Elapsed.TotalMilliseconds;
                if(i>=30){samples.Add(elapsed);bytes=Math.Max(bytes,packet.Length);}
            }
            samples.Sort();
            results.Add(new Result(dedicated?"unity-worker":"portable-flat",crowd,samples.Count,startupMs,
                Percentile(samples,.5),Percentile(samples,.95),samples[^1],
                samples.Count(v=>v>1000d/AuthoritativeArena.TickRate),bytes));
        }
        Console.WriteLine(JsonSerializer.Serialize(results,new JsonSerializerOptions{WriteIndented=true}));
    }
    private static double Percentile(List<double> sorted,double fraction)=>
        sorted[Math.Max(0,(int)Math.Ceiling(sorted.Count*fraction)-1)];
}

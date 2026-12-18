using System.Diagnostics;
using System.Text.Json;
using Maskyr.Rules;

namespace Game.Maskyr.UnrealWorker;

// Real engine probes only. Never substitutes flat rules or fake native responses.
internal static class UnrealProbe
{
    private static void Require(bool condition)
    {
        if(!condition)throw new InvalidOperationException("Native collision probe failed.");
    }

    public static void Collision(NativeUnrealApi engine)
    {
        using var world=new UnrealArenaWorld(engine);
        var left=new ArenaPoint(-3,0);
        var right=new ArenaPoint(3,0);
        world.Register(1,left);world.Register(2,right);
        Require(!world.ClearLine(1,2,left,right));
        var actual=world.Move(1,left,right);
        Require(actual.X<-1.4f);
        Require(!world.TryPlace(1,new ArenaPoint(0,0)));
        left=new ArenaPoint(-3,3);right=new ArenaPoint(3,3);
        Require(world.TryPlace(1,left));Require(world.TryPlace(2,right));
        Require(world.ClearLine(1,2,left,right));
        world.SetVisible(2,false);
        Require(!world.ClearLine(1,2,left,right));
        world.SetVisible(2,true);
        Require(world.ClearLine(1,2,left,right));
        engine.Pump();
        Console.WriteLine($"MASKYR_UNREAL_COLLISION_PROBE_OK cells={world.NavigationAudit.Cells} edges={world.NavigationAudit.Edges}");
    }

    public static void Benchmark(NativeUnrealApi engine,int crowd)
    {
        using var world=new UnrealArenaWorld(engine);
        var arena=new AuthoritativeArena(new[]{1,2,3,4},crowd,1741,480,world);
        // Warm up for 60 logical ticks; measure 300 real managed/native ticks.
        for(int i=0;i<60;i++){engine.Pump();arena.Step();}
        var samples=new double[300];
        for(int i=0;i<samples.Length;i++)
        {
            long start=Stopwatch.GetTimestamp();
            engine.Pump();arena.Step();
            var snapshot=SceneBridgeFrame.Capture(arena);
            Require(snapshot.Entities.Length==crowd+4&&snapshot.Tick==61+i);
            samples[i]=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }
        Array.Sort(samples);
        Console.WriteLine(JsonSerializer.Serialize(new
        {
            provider="unreal-embedded",crowd,ticks=samples.Length,
            tickBudgetMs=1000.0/AuthoritativeArena.TickRate,
            p50Ms=samples[149],p95Ms=samples[284],maxMs=samples[^1],
            exceededBudget=samples.Count(x=>x>1000.0/AuthoritativeArena.TickRate),
            workingSetBytes=Environment.WorkingSet
        }));
    }
}

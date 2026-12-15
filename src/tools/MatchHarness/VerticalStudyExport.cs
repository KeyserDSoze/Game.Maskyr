using System.Text.Json;
using Maskyr.Rules;

namespace Game.Maskyr.MatchHarness;

// Explicit offline study exports only; no live v2 admission endpoint.
internal static class VerticalStudyExport
{
    private static float[] Point(SpatialPoint p)=>new[]{p.X,p.Z,p.Height};
    internal static byte[] Layout()
    {
        var d=VerticalDistrict.Create();var b=d.Map.Bounds;
        return JsonSerializer.SerializeToUtf8Bytes(new
        {
            version=2,map=VerticalDistrict.Id,
            bounds=new[]{b.MinX,b.MaxX,b.MinZ,b.MaxZ,b.MinHeight,b.MaxHeight},
            boxes=d.Boxes.Select(box=>new{center=Point(box.Center),size=Point(box.Size)}),
            surfaces=d.Surfaces.Select(s=>new{id=s.Id,minX=s.MinX,maxX=s.MaxX,minZ=s.MinZ,maxZ=s.MaxZ,height=s.Height}),
            links=d.Links.Select(l=>new{id=l.Id,from=l.From,to=l.To,kind=l.Kind.ToString().ToLowerInvariant(),
                durationTicks=l.DurationTicks,entry=Point(l.Entry),exit=Point(l.Exit),
                path=l.PathFrom(l.Entry).Skip(1).Select(Point)})
        });
    }
    internal static byte[] Snapshot(VerticalPracticeArena arena,int slot,string mode)
    {
        var own=arena.PrivateFor(slot);
        return JsonSerializer.SerializeToUtf8Bytes(new
        {
            version=2,map=VerticalDistrict.Id,mode,tick=arena.Tick,remainingMs=arena.RemainingMs,
            state=arena.Finished?"finished":"running",
            entities=arena.PublicSnapshot().Select(b=>new{entityId=b.EntityId,appearance=b.Appearance,
                x=b.Position.X,z=b.Position.Z,height=b.Position.Height,facingX=b.FacingX,facingZ=b.FacingZ,
                speed=b.Speed,visible=b.Visible,motion=b.Motion.ToString().ToLowerInvariant(),windup=b.Windup,staggered=b.Staggered}),
            self=new{entityId=own.EntityId,ack=own.Ack,score=own.Score,x=own.Position.X,z=own.Position.Z,height=own.Position.Height,
                alive=own.Alive,incomingUntilTick=own.IncomingUntil,stunnedUntilTick=own.StunnedUntil,
                targetAppearance=own.TargetAppearance,round=own.Round,hunter=own.Hunter}
        });
    }
    internal static void WriteLayout(string path)=>File.WriteAllBytes(Path.GetFullPath(path),Layout());
    internal static void Probe()
    {
        var d=VerticalDistrict.Create();var evidence=VerticalStudyScenario.Run(d,new SpatialBlockoutWorld(d),()=>{});
        Console.WriteLine(JsonSerializer.Serialize(new{map=VerticalDistrict.Id,ticks=evidence.Ticks,parried=evidence.Parried,
            counterHit=evidence.CounterHit,jumpLanded=evidence.JumpLanded,jumpPeak=evidence.JumpPeak,world="managed-reference"}));
    }
}

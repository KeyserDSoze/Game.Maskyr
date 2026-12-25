using Game.Maskyr.MatchHarness;
using Maskyr.Rules;
using System.Text.Json;
using Xunit;

namespace Game.Maskyr.Applications.Tests;

public sealed class VerticalFrameDeltaTests
{
    private static readonly string[] Motions=["grounded","traversing","interrupted","airborne","hanging"];

    private static SoloTrainingSession Session()
    {
        var key=new string('a',64);
        var session=new SoloTrainingSession(Guid.NewGuid(),key,"merchant",19,8);
        Assert.True(session.TryClaim(session.MatchId,key));
        return session;
    }

    // A body as the client keeps it, the same whether it came whole or as a move.
    private static string Body(JsonElement b)=>string.Join('|',new[]{"entityId","appearance","x","z","height","facingX","facingZ","speed"}
        .Select(k=>b.GetProperty(k).GetRawText()))+$"|{b.GetProperty("visible").GetBoolean()}|{b.GetProperty("motion").GetString()}|{b.GetProperty("windup").GetBoolean()}|{b.GetProperty("staggered").GetBoolean()}";

    private static string Moved(JsonElement move,string appearance)
    {
        var v=move.EnumerateArray().Select(e=>e.GetRawText()).ToArray();
        Assert.Equal(8,v.Length);
        int flags=int.Parse(v[7]);
        return string.Join('|',v[0],appearance,v[1],v[2],v[3],v[4],v[5],v[6])+$"|{(flags&1)!=0}|{Motions[flags>>3]}|{(flags&2)!=0}|{(flags&4)!=0}";
    }

    [Fact]
    public void AfterTheFirstFrameOnlyWhatChangedIsSent()
    {
        var session=Session();
        var delta=new VerticalFrameDelta();
        var first=session.Initial();
        Assert.Equal(first,delta.Next(first));
        using var start=JsonDocument.Parse(first);
        var bodies=start.RootElement.GetProperty("entities").EnumerateArray()
            .ToDictionary(b=>b.GetProperty("entityId").GetInt32(),Body);
        var things=start.RootElement.GetProperty("movables").EnumerateArray()
            .ToDictionary(m=>m.GetProperty("id").GetInt32(),m=>m.GetRawText());
        int fewest=int.MaxValue;
        long whole=0,sent=0;
        for(int tick=0;tick<600;tick++)
        {
            var frame=session.Advance();
            // A frame dropped on the way to a slow player is never offered to the delta.
            if(tick%5==3)continue;
            var wire=delta.Next(frame);
            whole+=frame.Length;sent+=wire.Length;
            using var full=JsonDocument.Parse(frame);
            using var change=JsonDocument.Parse(wire);
            Assert.False(change.RootElement.TryGetProperty("entities",out _));
            foreach(var move in change.RootElement.GetProperty("moved").EnumerateArray())
            {
                int id=move[0].GetInt32();
                bodies[id]=Moved(move,bodies[id].Split('|')[1]);
            }
            foreach(var body in full.RootElement.GetProperty("entities").EnumerateArray())
                Assert.Equal(Body(body),bodies[body.GetProperty("entityId").GetInt32()]);
            int listed=0;
            if(change.RootElement.TryGetProperty("movables",out var loose))
                foreach(var thing in loose.EnumerateArray()){things[thing.GetProperty("id").GetInt32()]=thing.GetRawText();listed++;}
            fewest=Math.Min(fewest,things.Count-listed);
            foreach(var thing in full.RootElement.GetProperty("movables").EnumerateArray())
                Assert.Equal(thing.GetRawText(),things[thing.GetProperty("id").GetInt32()]);
            foreach(var property in full.RootElement.EnumerateObject().Where(p=>p.Name is not ("entities" or "movables")))
                Assert.Equal(property.Value.GetRawText(),change.RootElement.GetProperty(property.Name).GetRawText());
            Assert.Equal(full.RootElement.EnumerateObject().Count(p=>p.Name!="movables"),
                change.RootElement.EnumerateObject().Count(p=>p.Name!="movables"));
        }
        // Things lying still are not sent again.
        Assert.True(fewest>=things.Count/2,$"Only {fewest} of {things.Count} things left unsaid in one frame.");
        Assert.True(sent*8<whole,$"{sent} bytes sent for {whole}.");
    }

    [Fact]
    public void AFrameThatIsNotOfARunningMatchIsSentWholeAndSoIsTheNextOne()
    {
        var session=Session();
        var delta=new VerticalFrameDelta();
        delta.Next(session.Initial());
        var waiting=JsonSerializer.SerializeToUtf8Bytes(new{version=2,map="piazza-del-pavone-v1",mode="deathmatch",tick=0,
            remainingMs=480000,state="waiting",entities=Array.Empty<object>(),self=(object?)null});
        Assert.Equal(waiting,delta.Next(waiting));
        var next=session.Advance();
        Assert.Equal(next,delta.Next(next));
    }

    [Fact]
    public void APlayerAsksForChangesOnlyInTheHello()
    {
        var hello=JsonSerializer.Deserialize<SoloTrainingHost.Hello>(
            """{"version":2,"ticket":"t","catalog":"social-v2","delta":true}""",SoloTrainingHost.Wire);
        Assert.True(hello!.Delta);
        Assert.False(JsonSerializer.Deserialize<SoloTrainingHost.Hello>("""{"version":2,"ticket":"t"}""",SoloTrainingHost.Wire)!.Delta);
    }
}

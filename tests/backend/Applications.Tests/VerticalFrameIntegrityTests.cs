using Game.Maskyr.MatchHarness;
using Maskyr.Rules;
using Xunit;
namespace Game.Maskyr.Applications.Tests;
public sealed class VerticalFrameIntegrityTests
{
    [Fact]
    public async Task RejectsWrongTickAndDuplicatedRecipient()
    {
        using var sim=new ReferenceVerticalSimulation("deathmatch",17);
        var initial=sim.Initial;
        var state=new VerticalFrameIntegrity("deathmatch");
        state.Accept(initial);
        var next=await sim.StepAsync(Array.Empty<global::Maskyr.Rules.VerticalCommand>(),CancellationToken.None);
        Assert.Throws<System.IO.InvalidDataException>(()=>{state.Accept(new VerticalRoomFrame(2,next.Frames));});
        var duplicate=next.Frames.ToArray();duplicate[1]=duplicate[0];
        Assert.Throws<System.IO.InvalidDataException>(()=>{state.Accept(new VerticalRoomFrame(1,duplicate));});
        state.Accept(next);
        Assert.Throws<System.IO.InvalidDataException>(()=>{state.Accept(next);});
    }

    [Fact]
    public void ExpandedRosterCannotOverrepresentOneCivilianAppearance()
    {
        using var sim=new ReferenceVerticalSimulation("deathmatch",19,new[]{0,0,1,1},8,8);
        var frames=sim.Initial.Frames;
        var owners=frames.Select(bytes=>System.Text.Json.Nodes.JsonNode.Parse(bytes)!["self"]!["entityId"]!.GetValue<int>()).ToHashSet();
        var parsed=frames.Select(bytes=>System.Text.Json.Nodes.JsonNode.Parse(bytes)!).ToArray();
        // Give one of the rarest looks to the most common one, so the crowd cannot stay balanced.
        var looks=parsed[0]["entities"]!.AsArray()
            .Where(b=>!owners.Contains(b!["entityId"]!.GetValue<int>())&&b["appearance"]!.GetValue<int>()<8)
            .GroupBy(b=>b!["appearance"]!.GetValue<int>()).OrderBy(g=>g.Count()).ThenBy(g=>g.Key).ToArray();
        int changed=looks[0].First()!["entityId"]!.GetValue<int>();
        foreach(var root in parsed)
            root["entities"]!.AsArray().Single(b=>b!["entityId"]!.GetValue<int>()==changed)!["appearance"]=looks[^1].Key;
        var modified=new VerticalRoomFrame(0,parsed.Select(r=>System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(r)).ToArray());
        Assert.Throws<System.IO.InvalidDataException>(()=>new VerticalFrameIntegrity("deathmatch",8,8).Accept(modified));
    }
    [Fact]
    public void TownsfolkRoleLooksAreAcceptedButNeverOnAParticipant()
    {
        using var sim=new ReferenceVerticalSimulation("deathmatch",19,new[]{0,0,1,1},8,4);
        new VerticalFrameIntegrity("deathmatch",8,4).Accept(sim.Initial);
        var parsed=sim.Initial.Frames.Select(bytes=>System.Text.Json.Nodes.JsonNode.Parse(bytes)!).ToArray();
        Assert.Contains(parsed[0]["entities"]!.AsArray(),b=>global::Maskyr.Rules.VerticalAvatarCatalog.IsRoleLook(b!["appearance"]!.GetValue<int>()));
        int player=parsed[0]["self"]!["entityId"]!.GetValue<int>();
        foreach(var root in parsed)
            root["entities"]!.AsArray().First(b=>b!["entityId"]!.GetValue<int>()==player)!["appearance"]=global::Maskyr.Rules.VerticalAvatarCatalog.GuardLook;
        var modified=new VerticalRoomFrame(0,parsed.Select(r=>System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(r)).ToArray());
        Assert.Throws<System.IO.InvalidDataException>(()=>new VerticalFrameIntegrity("deathmatch",8,4).Accept(modified));
    }
    [Fact]
    public void StairCuesMustBePublicBoundedAndIdenticalForEveryRecipient()
    {
        using var sim=new ReferenceVerticalSimulation("deathmatch",17);
        var roots=sim.Initial.Frames.Select(b=>System.Text.Json.Nodes.JsonNode.Parse(b)!).ToArray();
        int id=roots[0]["entities"]![0]!["entityId"]!.GetValue<int>();
        foreach(var root in roots)
            root["stairCues"]=new System.Text.Json.Nodes.JsonArray(new System.Text.Json.Nodes.JsonObject
            {["entityId"]=id,["kind"]="request",["side"]=1,["until"]=30});
        byte[][] Encode()=>roots.Select(r=>System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(r)).ToArray();
        new VerticalFrameIntegrity("deathmatch").Accept(new VerticalRoomFrame(0,Encode()));
        roots[1]["stairCues"]![0]!["side"]=-1;
        Assert.Throws<System.IO.InvalidDataException>(()=>new VerticalFrameIntegrity("deathmatch").Accept(new VerticalRoomFrame(0,Encode())));
        foreach(var root in roots)
        {
            root["stairCues"]![0]!["side"]=1;
            root["stairCues"]![0]!["kind"]="hidden-role";
        }
        Assert.Throws<System.IO.InvalidDataException>(()=>new VerticalFrameIntegrity("deathmatch").Accept(new VerticalRoomFrame(0,Encode())));
        foreach(var root in roots)
        {
            root["stairCues"]![0]!["kind"]="request";
            root["stairCues"]!.AsArray().Add(root["stairCues"]![0]!.DeepClone());
        }
        Assert.Throws<System.IO.InvalidDataException>(()=>new VerticalFrameIntegrity("deathmatch").Accept(new VerticalRoomFrame(0,Encode())));
    }

    [Fact]
    public void MovesOnAWallMustBeKnownBoundedAndIdenticalForEveryRecipient()
    {
        using var sim=new ReferenceVerticalSimulation("deathmatch",17);
        var roots=sim.Initial.Frames.Select(b=>System.Text.Json.Nodes.JsonNode.Parse(b)!).ToArray();
        int id=roots[0]["entities"]![0]!["entityId"]!.GetValue<int>();
        static System.Text.Json.Nodes.JsonObject At(double x,double z,double height)=>new(){["x"]=x,["z"]=z,["height"]=height};
        System.Text.Json.Nodes.JsonObject Move()=>new()
        {["entityId"]=id,["kind"]="leap",["from"]=At(0,0,3),["to"]=At(1,0,4),["tick"]=2,["ticks"]=10};
        void Accept(Action<System.Text.Json.Nodes.JsonObject>? alter=null,bool onlyOne=false)
        {
            for(int i=0;i<roots.Length;i++)
            {
                var move=Move();
                if(!onlyOne||i==1)alter?.Invoke(move);
                roots[i]["moves"]=new System.Text.Json.Nodes.JsonArray(move);
            }
            new VerticalFrameIntegrity("deathmatch").Accept(new VerticalRoomFrame(0,
                roots.Select(r=>System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(r)).ToArray()));
        }
        Accept();
        foreach(Action<System.Text.Json.Nodes.JsonObject> wrong in new Action<System.Text.Json.Nodes.JsonObject>[]
        {
            m=>m["kind"]="teleport",m=>m["entityId"]=999999,m=>m["tick"]=10,m=>m["ticks"]=0,m=>m["ticks"]=500,
            m=>m["to"]=At(900,0,4),m=>m["role"]="player",m=>m["from"]!.AsObject().Remove("height")
        })Assert.ThrowsAny<Exception>(()=>Accept(wrong));
        Assert.Throws<System.IO.InvalidDataException>(()=>Accept(m=>m["tick"]=3,true));
    }
    [Fact]
    public async Task RadarFixIsPrivateOptionalAndBounded()
    {
        using var sim=new ReferenceVerticalSimulation("deathmatch",17);
        var initial=sim.Initial;
        var next=await sim.StepAsync(Array.Empty<global::Maskyr.Rules.VerticalCommand>(),CancellationToken.None);
        void Accept(System.Text.Json.Nodes.JsonObject? radar)
        {
            var frames=next.Frames.ToArray();
            var root=System.Text.Json.Nodes.JsonNode.Parse(frames[0])!;
            var self=root["self"]!.AsObject();
            self.Remove("radar");
            if(radar is not null)self["radar"]=radar;
            frames[0]=System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(root);
            var state=new VerticalFrameIntegrity("deathmatch");
            state.Accept(initial);
            state.Accept(new VerticalRoomFrame(1,frames));
        }
        static System.Text.Json.Nodes.JsonObject Fix(int sector,int band)=>new(){["sector"]=sector,["band"]=band};
        using(var first=System.Text.Json.JsonDocument.Parse(next.For(1)))
            Assert.True(first.RootElement.GetProperty("self").TryGetProperty("radar",out _));
        Accept(null);
        Accept(Fix(11,0));
        Accept(Fix(-1,3));
        foreach(var bad in new[]{Fix(12,0),Fix(-1,2),Fix(4,3),Fix(0,4)})
            Assert.Throws<System.IO.InvalidDataException>(()=>Accept(bad));
    }

    [Fact]
    public void ProtectionIsPrivateAndBounded()
    {
        using var sim=new ReferenceVerticalSimulation("deathmatch",17);
        var roots=sim.Initial.Frames.Select(b=>System.Text.Json.Nodes.JsonNode.Parse(b)!).ToArray();
        roots[0]["self"]!["protectedUntilTick"]=60;
        byte[][] Encode()=>roots.Select(r=>System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(r)).ToArray();
        new VerticalFrameIntegrity("deathmatch").Accept(new VerticalRoomFrame(0,Encode()));
        roots[0]["self"]!["protectedUntilTick"]=61;
        Assert.Throws<System.IO.InvalidDataException>(()=>new VerticalFrameIntegrity("deathmatch").Accept(new VerticalRoomFrame(0,Encode())));
    }

    // A room match runs into whatever the city does, and every seat must be told the same.
    [Fact]
    public async Task FramesStayValidWhileSomethingHappensInTheCity()
    {
        using var sim=new ReferenceVerticalSimulation("deathmatch",23,new[]{0,0,1,1},8,8);
        var integrity=new VerticalFrameIntegrity("deathmatch",8,8);
        var frame=sim.Initial;integrity.Accept(frame);
        var first=VerticalCityProgram.Draw(LiveDistrict.Current.Roster,23)[0];
        for(int tick=1;tick<=first.Start+VerticalCityProgram.LineTicks+1;tick++)
        {
            frame=await sim.StepAsync(Array.Empty<VerticalCommand>(),CancellationToken.None);
            integrity.Accept(frame);
        }
        using var doc=System.Text.Json.JsonDocument.Parse(frame.Frames[0]);
        var city=doc.RootElement.GetProperty("city");
        Assert.Equal(first.Kind,city.GetProperty("kind").GetString());
        Assert.Equal(first.Lines[1],city.GetProperty("line").GetInt32());
    }
}

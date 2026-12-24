using Game.Maskyr.MatchHarness;
using Maskyr.Rules;
using System.Text.Json;
using Xunit;
using VerticalRoom = Game.Maskyr.MatchHarness.VerticalRoom;

namespace Game.Maskyr.Applications.Tests;
public sealed class VerticalRoomTests
{
    [Fact]
    public void FourDistinctAdmissionsStartAndDisconnectAbortsExactlyOnce()
    {
        int closed=0;string? state=null;
        using var room=new VerticalRoom("deathmatch",DateTimeOffset.UtcNow.AddMinutes(10),
            _=>Task.FromResult<IVerticalSimulation>(new ReferenceVerticalSimulation("deathmatch",17)),
            s=>{closed++;state=s;});
        var first=room.Attach(1,Guid.NewGuid());
        Assert.NotNull(first);
        Assert.Null(room.Attach(1,Guid.NewGuid()));
        for(int i=2;i<=4;i++)Assert.NotNull(room.Attach(i,Guid.NewGuid()));
        room.Step(DateTimeOffset.UtcNow);
        room.Step(DateTimeOffset.UtcNow);
        Assert.True(room.Running);
        room.Detach(first!);room.Detach(first!);
        Assert.Equal(1,closed);Assert.Equal("aborted",state);
        Assert.Null(room.Attach(1,Guid.NewGuid()));
    }
    [Fact]
    public async Task ReferenceSimulationProjectsOnlyOneOwnSlot()
    {
        using var sim=new ReferenceVerticalSimulation("deathmatch",17);
        var frames=await sim.StepAsync(Array.Empty<VerticalCommand>(),CancellationToken.None);
        Assert.Equal(1,frames.Tick);
        using var a=JsonDocument.Parse(frames.For(1));
        using var b=JsonDocument.Parse(frames.For(2));
        Assert.False(a.RootElement.TryGetProperty("own",out _));
        Assert.NotEqual(a.RootElement.GetProperty("self").GetProperty("entityId").GetInt32(),
            b.RootElement.GetProperty("self").GetProperty("entityId").GetInt32());
        Assert.Equal(a.RootElement.GetProperty("entities").GetRawText(),b.RootElement.GetProperty("entities").GetRawText());
    }
    [Fact]
    public void AllFourTrustedSelectionsArePinnedInSlotOrderBeforeWorkerStart()
    {
        int[]? pinned=null;
        using var room=new VerticalRoom("deathmatch",DateTimeOffset.UtcNow.AddMinutes(10),
            (choices,_)=>{pinned=choices;return Task.FromResult<IVerticalSimulation>(new ReferenceVerticalSimulation("deathmatch",17,choices));},
            _=>{});
        Assert.NotNull(room.Attach(3,Guid.NewGuid(),1));
        Assert.NotNull(room.Attach(1,Guid.NewGuid(),2));
        Assert.NotNull(room.Attach(4,Guid.NewGuid(),2));
        Assert.Null(pinned);
        Assert.NotNull(room.Attach(2,Guid.NewGuid(),2));
        Assert.Equal(new[]{2,2,1,2},pinned);
        room.Step(DateTimeOffset.UtcNow);
        Assert.True(room.Running);
    }

    [Theory]
    [InlineData(4)]
    [InlineData(6)]
    [InlineData(8)]
    public void ExpandedPracticePinsAllChoicesAndFillsRequestedPalette(int limit)
    {
        var selected=new[]{7,7,4,0};
        using var sim=new ReferenceVerticalSimulation("deathmatch",19,selected,limit,8);
        var integrity=new VerticalFrameIntegrity("deathmatch",8,limit);
        integrity.Accept(sim.Initial);
        var owners=sim.Initial.Frames.Select(f=>{using var doc=JsonDocument.Parse(f);return doc.RootElement.GetProperty("self").GetProperty("entityId").GetInt32();}).ToArray();
        using var first=JsonDocument.Parse(sim.Initial.For(1));
        var bodies=first.RootElement.GetProperty("entities").EnumerateArray().ToArray();
        Assert.Equal(limit,bodies.Select(b=>b.GetProperty("appearance").GetInt32())
            .Where(a=>!VerticalAvatarCatalog.IsRoleLook(a)).Distinct().Count());
        for(int i=0;i<4;i++)
        {
            Assert.Equal(selected[i],bodies.Single(b=>b.GetProperty("entityId").GetInt32()==owners[i]).GetProperty("appearance").GetInt32());
            Assert.Contains(bodies,b=>!owners.Contains(b.GetProperty("entityId").GetInt32())&&b.GetProperty("appearance").GetInt32()==selected[i]);
        }
        Assert.Throws<System.IO.InvalidDataException>(()=>new VerticalFrameIntegrity("deathmatch").Accept(sim.Initial));
    }

    [Fact]
    public void ExpandedChoiceIsExplicitAndOnlyAvailableInExpandedPractice()
    {
        Assert.Equal(0,VerticalAvatarCatalog.Resolve(4,null,null,"noble"));
        Assert.Equal(-1,VerticalAvatarCatalog.Resolve(4,"social-v2","merchant","noble"));
        Assert.Equal(-1,VerticalAvatarCatalog.Resolve(8,null,null,"noble"));
        Assert.Equal(-1,VerticalAvatarCatalog.Resolve(8,"social-v2","unknown","noble"));
        Assert.Equal(4,VerticalAvatarCatalog.Resolve(8,"social-v2","merchant","noble"));
        Assert.Equal(7,VerticalAvatarCatalog.Resolve(8,"social-v2","pilgrim","noble"));
        Assert.Equal(1,VerticalAvatarCatalog.Resolve(8,"social-v2",null,"alchemist"));
        Assert.Equal(4,AvatarCatalog.Count);
    }
}

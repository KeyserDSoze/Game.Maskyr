using Game.Maskyr.MatchHarness;
using Maskyr.Rules;
using System.Text.Json;
using Xunit;

namespace Game.Maskyr.Applications.Tests;
public sealed class VerticalRoomTests
{
    [Fact]
    public void FourDistinctAdmissionsStartAndDisconnectAbortsExactlyOnce()
    {
        int closed=0;string? state=null;
        using var room=new VerticalRoom("deathmatch",DateTimeOffset.UtcNow.AddMinutes(10),
            ()=>Task.FromResult<IVerticalSimulation>(new ReferenceVerticalSimulation("deathmatch",17)),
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
}

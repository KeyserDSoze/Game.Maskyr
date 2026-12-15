using Game.Maskyr.MatchHarness;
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
}

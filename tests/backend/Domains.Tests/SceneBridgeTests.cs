using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class SceneBridgeTests
{
    [Fact]
    public void InputBatchRoundTripsWithoutClientIdentityOrPositionClaims()
    {
        var input=new[]{new SceneInput(1,new ArenaInput(17,.5f,-.5f,true,2)),
            new SceneInput(4,new ArenaInput(19,0,1,false))};
        var decoded=SceneBridgeCodec.DecodeInputs(SceneBridgeCodec.EncodeInputs(input));
        Assert.Equal(input.Length,decoded.Length);
        Assert.Equal(1,decoded[0].Slot);
        Assert.Equal(17,decoded[0].Input.Sequence);
        Assert.Equal(2,decoded[0].Input.Ability);
        Assert.True(decoded[0].Input.Strike);
        Assert.Equal(4,decoded[1].Slot);
    }

    [Fact]
    public void SnapshotRoundTripsPrivateViewsAndOwnerlessSmoke()
    {
        var a=new AuthoritativeArena(new[]{1,2,3,4},24,3,30);
        a.Submit(1,new ArenaInput(1,1,0,false,2));a.Step();
        var snapshot=SceneBridgeFrame.Capture(a);
        var decoded=SceneBridgeCodec.DecodeSnapshot(SceneBridgeCodec.EncodeSnapshot(snapshot));
        Assert.Equal(snapshot.Tick,decoded.Tick);
        Assert.Equal(snapshot.Entities,decoded.Entities);
        Assert.Equal(snapshot.Private,decoded.Private);
        Assert.Equal(snapshot.Smoke,decoded.Smoke);
        Assert.Equal(snapshot.Winners,decoded.Winners);
    }

    [Fact]
    public void InvalidOrTrailingPacketsAreRejected()
    {
        Assert.Throws<InvalidDataException>(()=>SceneBridgeCodec.DecodeInputs(new byte[]{255,255,255,255}));
        var data=SceneBridgeCodec.EncodeInputs(Array.Empty<SceneInput>()).Concat(new byte[]{0}).ToArray();
        Assert.Throws<InvalidDataException>(()=>SceneBridgeCodec.DecodeInputs(data));
        Assert.Throws<InvalidDataException>(()=>SceneBridgeCodec.EncodeInputs(
            new[]{new SceneInput(5,new ArenaInput(1,0,0,false))}));
    }

    [Fact]
    public async Task FramingRejectsOversizedAndTruncatedMessages()
    {
        using var valid=new MemoryStream();
        await SceneBridgeCodec.WritePacketAsync(valid,new byte[]{1,2,3},CancellationToken.None);
        valid.Position=0;
        Assert.Equal(new byte[]{1,2,3},await SceneBridgeCodec.ReadPacketAsync(valid,CancellationToken.None));
        using var huge=new MemoryStream(new byte[]{255,255,255,127});
        await Assert.ThrowsAsync<InvalidDataException>(()=>SceneBridgeCodec.ReadPacketAsync(huge,CancellationToken.None));
        using var truncated=new MemoryStream(new byte[]{5,0,0,0,1});
        await Assert.ThrowsAsync<EndOfStreamException>(()=>SceneBridgeCodec.ReadPacketAsync(truncated,CancellationToken.None));
    }
}

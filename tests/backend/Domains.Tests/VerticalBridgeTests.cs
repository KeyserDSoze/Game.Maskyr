using Maskyr.Rules;
using Xunit;
namespace Game.Maskyr.Domains.Tests;
public sealed class VerticalBridgeTests
{
    [Fact]
    public void CommandsRoundTripAndRejectTrailingOrDuplicateSlots()
    {
        var commands=new[]{new VerticalCommand(1,new VerticalIntent(1,0,1,true,VerticalAction.Jump)),new VerticalCommand(4)};
        var packet=VerticalBridge.Encode(commands);
        var decoded=VerticalBridge.Decode(packet);
        Assert.Equal(VerticalAction.Jump,decoded[0].Intent.Action);
        Assert.True(decoded[1].Detach);
        Assert.Throws<System.IO.InvalidDataException>(()=>VerticalBridge.Decode(packet.Concat(new byte[]{0}).ToArray()));
        Assert.Throws<System.IO.InvalidDataException>(()=>VerticalBridge.Encode(new[]{commands[0],commands[0]}));
    }
    [Fact]
    public void MailboxPreservesFirstEdgeAndDetachDominates()
    {
        var box=new VerticalMailbox();
        Assert.True(box.Offer(1,new VerticalIntent(1,0,1,false,VerticalAction.Jump)));
        Assert.True(box.Offer(1,new VerticalIntent(2,1,0,true)));
        Assert.False(box.Offer(1,new VerticalIntent(2,0,0,false)));
        var batch=box.Take();
        Assert.Single(batch);
        Assert.Equal(2,batch[0].Intent.Sequence);
        Assert.Equal(VerticalAction.Jump,batch[0].Intent.Action);
        box.Observe(new[]{2,0,0,0});
        Assert.True(box.Offer(1,new VerticalIntent(3,0,0,false,VerticalAction.Parry)));
        box.Detach(1);
        Assert.False(box.Offer(1,new VerticalIntent(4,0,0,false)));
        Assert.True(Assert.Single(box.Take()).Detach);
    }
    [Fact]
    public void ReactiveDefenseSupersedesOrdinaryPendingAction()
    {
        var box=new VerticalMailbox();
        Assert.True(box.Offer(2,new VerticalIntent(1,0,0,false,VerticalAction.Strike,7)));
        Assert.True(box.Offer(2,new VerticalIntent(2,0,0,false,VerticalAction.Parry)));
        Assert.True(box.Offer(2,new VerticalIntent(3,1,0,true,VerticalAction.Jump)));
        var input=Assert.Single(box.Take()).Intent;
        Assert.Equal(VerticalAction.Parry,input.Action);
        Assert.Equal(0,input.Target);
        Assert.Equal(3,input.Sequence);
    }
}

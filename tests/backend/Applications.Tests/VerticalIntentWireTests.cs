using Game.Maskyr.MatchHarness;
using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Applications.Tests;
public sealed class VerticalIntentWireTests
{
    [Fact]
    public void StrictVersionedIntentHasNoClientPositionOrRole()
    {
        const string valid="{\"version\":2,\"sequence\":1,\"x\":0.5,\"z\":-1,\"run\":true,\"action\":\"strike\",\"target\":42,\"link\":0}";
        Assert.True(VerticalIntentWire.TryDecode(valid,out var input));
        Assert.Equal(VerticalAction.Strike,input.Action);
        Assert.Equal(42,input.Target);
        Assert.True(VerticalIntentWire.TryDecode(valid.Replace("strike","social"),out var social));
        Assert.Equal(VerticalAction.Social,social.Action);
        Assert.True(VerticalIntentWire.TryDecode(valid.Replace("strike","social").Replace("42","0"),out _));
        Assert.True(VerticalIntentWire.TryDecode(valid.Replace("strike","yield").Replace("42","0"),out var yield));
        Assert.Equal(VerticalAction.Yield,yield.Action);
        Assert.False(VerticalIntentWire.TryDecode(valid.Replace("strike","yield"),out _));
        Assert.True(VerticalIntentWire.TryDecode(valid.Replace("strike","release").Replace("42","0"),out var release));
        Assert.Equal(VerticalAction.Release,release.Action);
        Assert.False(VerticalIntentWire.TryDecode(valid.Replace("strike","release"),out _));
        // A thing looked at is named by its number and, in "link", by what is done with it.
        Assert.True(VerticalIntentWire.TryDecode(valid.Replace("strike","use").Replace("\"link\":0","\"link\":3"),out var use));
        Assert.Equal((VerticalAction.Use,42,(int)VerticalUse.Window),(use.Action,use.Target,use.Link));
        Assert.False(VerticalIntentWire.TryDecode(valid.Replace("strike","use"),out _));
        Assert.False(VerticalIntentWire.TryDecode(valid.Replace("strike","use").Replace("\"link\":0","\"link\":40"),out _));
        foreach(var bad in new[]{valid.Replace("\"version\":2","\"version\":1"),
            valid.Replace("\"x\":0.5","\"x\":2"),valid.Replace("\"target\":42","\"target\":-1"),
            valid.Replace("\"link\":0","\"link\":7"),valid.Replace("\"run\":true","\"run\":1"),
            valid.Replace("\"sequence\":1","\"sequence\":1,\"sequence\":2"),
            valid.Replace("\"sequence\":1","\"sequence\":1,\"height\":6"),
            valid.Replace("\"sequence\":1","\"sequence\":1,\"hunter\":true")})
            Assert.False(VerticalIntentWire.TryDecode(bad,out _));
    }
}

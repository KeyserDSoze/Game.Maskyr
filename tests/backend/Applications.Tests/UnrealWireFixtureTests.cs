using System.Text.Json;
using Game.Maskyr.MatchHarness;
using Xunit;

namespace Game.Maskyr.Applications.Tests;

public sealed class UnrealWireFixtureTests
{
    [Fact]
    public void FixturesAreDeterministicAndUseRealGatewayProjections()
    {
        var cases=UnrealWireFixtures.Build();
        Assert.Equal(41,cases.Length);
        Assert.Equal(8,cases.Count(c=>c.Ranked));
        Assert.Equal(4,cases.Select(c=>c.Mode).Distinct().Count());
        foreach(var c in cases)
        {
            using var waiting=JsonDocument.Parse(c.Frames[0].Json);
            Assert.Equal("waiting",waiting.RootElement.GetProperty("state").GetString());
            Assert.Equal(JsonValueKind.Null,waiting.RootElement.GetProperty("self").ValueKind);
            using var live=JsonDocument.Parse(c.Frames[1].Json);
            var frame=live.RootElement;
            Assert.Equal("running",frame.GetProperty("state").GetString());
            Assert.Equal(c.Mode,frame.GetProperty("mode").GetString());
            var self=frame.GetProperty("self");
            int id=self.GetProperty("entityId").GetInt32();
            Assert.Contains(frame.GetProperty("entities").EnumerateArray(),e=>e.GetProperty("entityId").GetInt32()==id);
            Assert.All(frame.GetProperty("entities").EnumerateArray(),e=>Assert.Equal(8,e.EnumerateObject().Count()));
            using var end=JsonDocument.Parse(c.Frames[^1].Json);
            if(c.Ranked)
            {
                Assert.Contains(end.RootElement.GetProperty("state").GetString(),new[]{"finished","unconfirmed"});
                Assert.InRange(self.GetProperty("equippedMask").GetInt32(),1,254);
            }
            else Assert.Equal(c.RedactedAbort?"aborted":c.Crowd==300?"running":"finished",end.RootElement.GetProperty("state").GetString());
            if(c.RedactedAbort)
                Assert.Equal(JsonValueKind.Null,end.RootElement.GetProperty("self").ValueKind);
            if(c.Crowd==300)
                Assert.Equal(304,frame.GetProperty("entities").GetArrayLength());
        }
        Assert.Equal(UnrealWireFixtures.Serialize(cases),UnrealWireFixtures.Serialize(UnrealWireFixtures.Build()));
    }
}

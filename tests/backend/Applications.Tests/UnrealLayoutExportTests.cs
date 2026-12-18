using System.Text.Json;
using Game.Maskyr.MatchHarness;
using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Applications.Tests;
public sealed class UnrealLayoutExportTests
{
    [Fact]
    public void ExportsCanonicalLayoutAndCoordinatesWithoutPrivateData()
    {
        using var doc=JsonDocument.Parse(UnrealLayoutExport.Serialize());
        var root=doc.RootElement;
        Assert.Equal(ArenaLayout.Courtyard,root.GetProperty("map").GetString());
        var boxes=root.GetProperty("obstacles").EnumerateArray().ToArray();
        Assert.Equal(ArenaLayout.Obstacles.Length,boxes.Length);
        for(int i=0;i<boxes.Length;i++)
        {
            var b=ArenaLayout.Obstacles[i];
            Assert.Equal(b.X,boxes[i].GetProperty("x").GetSingle());
            Assert.Equal(b.Z,boxes[i].GetProperty("z").GetSingle());
            Assert.Equal(b.Width,boxes[i].GetProperty("width").GetSingle());
            Assert.Equal(b.Depth,boxes[i].GetProperty("depth").GetSingle());
            Assert.Equal(b.Height,boxes[i].GetProperty("height").GetSingle());
        }
        Assert.Equal(4,root.GetProperty("spawns").GetArrayLength());
        Assert.Equal(UnrealLayoutExport.Serialize(),UnrealLayoutExport.Serialize());
    }
}

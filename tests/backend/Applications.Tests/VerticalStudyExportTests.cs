using System.Text.Json;
using Game.Maskyr.MatchHarness;
using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Applications.Tests;
public sealed class VerticalStudyExportTests
{
    [Fact]
    public void LayoutExportPreservesHeightAndAllCanonicalBoxesAndLinks()
    {
        var district=VerticalDistrict.Create();
        using var doc=JsonDocument.Parse(VerticalStudyExport.Layout());
        var root=doc.RootElement;
        Assert.Equal(2,root.GetProperty("version").GetInt32());
        Assert.Equal(VerticalDistrict.Id,root.GetProperty("map").GetString());
        var boxes=root.GetProperty("boxes").EnumerateArray().ToArray();
        Assert.Equal(district.Boxes.Count,boxes.Length);
        Assert.Equal(district.Links.Count,root.GetProperty("links").GetArrayLength());
        for(int i=0;i<boxes.Length;i++)
        {
            var c=boxes[i].GetProperty("center");
            Assert.Equal(district.Boxes[i].Center.Height,c[2].GetSingle());
            Assert.Equal(district.Boxes[i].Center.X,c[0].GetSingle());
        }
    }
    [Fact]
    public void PiazzaLayoutExportMatchesTheCommittedPlannerFixture()
    {
        var district=VerticalDistrict.CreateV3(false);
        using var live=JsonDocument.Parse(VerticalStudyExport.LayoutV3Baseline());
        var root=live.RootElement;
        Assert.Equal(3,root.GetProperty("version").GetInt32());
        Assert.Equal(VerticalDistrict.IdV3,root.GetProperty("map").GetString());
        Assert.Equal(district.Boxes.Count,root.GetProperty("boxes").GetArrayLength());
        Assert.Equal(district.Links.Count,root.GetProperty("links").GetArrayLength());
        Assert.Equal(district.Buildings.Count,root.GetProperty("buildings").GetArrayLength());
        // The Unreal planner tests read this file; drifting geometry must fail here rather than in a native build.
        var directory=new DirectoryInfo(AppContext.BaseDirectory);
        while(directory!=null&&!File.Exists(Path.Combine(directory.FullName,"scripts","fixtures","district-v3.json")))directory=directory.Parent;
        Assert.NotNull(directory);
        using var fixture=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory!.FullName,"scripts","fixtures","district-v3.json")));
        Assert.Equal(root.GetRawText(),fixture.RootElement.GetRawText());
    }
    // scripts/pavone-dressing.py reads these sections; the editor map is built from the same boxes.
    [Fact]
    public void PavoneLayoutExportDescribesItsHousesRoomsAndOpenings()
    {
        var district=VerticalDistrict.CreatePiazza();
        using var doc=JsonDocument.Parse(VerticalStudyExport.LayoutPiazza());
        var root=doc.RootElement;
        Assert.Equal(4,root.GetProperty("version").GetInt32());
        Assert.Equal(VerticalDistrict.IdPiazza,root.GetProperty("map").GetString());
        Assert.Equal(district.Boxes.Count,root.GetProperty("boxes").GetArrayLength());
        Assert.Equal(district.Links.Count,root.GetProperty("links").GetArrayLength());
        var piazza=root.GetProperty("piazza");
        Assert.Equal(district.Boxes.Count,piazza.GetProperty("roles").GetArrayLength());
        Assert.Equal(district.Piazza!.Rooms.Count,piazza.GetProperty("rooms").GetArrayLength());
        Assert.Equal(district.Piazza.Openings.Count,piazza.GetProperty("openings").GetArrayLength());
        Assert.Equal(district.Piazza.Furniture.Count,piazza.GetProperty("furniture").GetArrayLength());
        var buildings=piazza.GetProperty("buildings").EnumerateArray().ToArray();
        Assert.Equal(8,buildings.Length);
        foreach(var building in buildings)
        {
            Assert.Equal(9,building.GetProperty("cells").GetArrayLength());
            Assert.Equal(9,building.GetProperty("roof").GetArrayLength());
        }
    }
    [Fact]
    public void PublicProjectionContainsNoSlotRoleOrPrivateAttackDeadline()
    {
        var d=VerticalDistrict.Create();
        var a=new VerticalPracticeArena(d,new SpatialBlockoutWorld(d),"assassinate",17,
            new[]{new SpatialSpawn(1,new(0,-12,0)),new SpatialSpawn(2,new(0,-10.5f,0)),
                  new SpatialSpawn(3,new(5,-12,0)),new SpatialSpawn(4,new(8,-12,0))},Array.Empty<SpatialPoint>());
        // The defender turns round first: a blow that goes unseen is not announced.
        Assert.True(a.Submit(2,new VerticalIntent(1,0,-1,false)));
        a.Step();
        Assert.True(a.Submit(1,new VerticalIntent(1,0,0,false,VerticalAction.Strike,a.PrivateFor(2).EntityId)));
        a.Step();
        using var own=JsonDocument.Parse(VerticalStudyExport.Snapshot(a,2,"assassinate"));
        using var other=JsonDocument.Parse(VerticalStudyExport.Snapshot(a,3,"assassinate"));
        var root=own.RootElement;
        Assert.Equal(2,root.GetProperty("version").GetInt32());
        Assert.Equal(a.Tick+9,root.GetProperty("self").GetProperty("incomingUntilTick").GetInt32());
        Assert.Equal(0,other.RootElement.GetProperty("self").GetProperty("incomingUntilTick").GetInt32());
        Assert.Equal(root.GetProperty("entities").GetRawText(),other.RootElement.GetProperty("entities").GetRawText());
        foreach(var body in root.GetProperty("entities").EnumerateArray())
        {
            Assert.False(body.TryGetProperty("slot",out _));
            Assert.False(body.TryGetProperty("hunter",out _));
            Assert.False(body.TryGetProperty("incomingUntilTick",out _));
            Assert.True(body.TryGetProperty("height",out _));
        }
    }
}

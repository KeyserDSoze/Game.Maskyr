using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class VerticalDistrictRuntimeTests
{
    [Fact]
    public void PiazzaRosterStartsAndMovesInTheSameDistrictAsTheExport()
    {
        var district=VerticalDistrict.CreateV3();
        var arena=new VerticalPracticeArena(district,new SpatialBlockoutWorld(district),
            PracticeModeCatalog.Deathmatch,23,district.Roster.Spawns,district.Roster.Civilians,movingCrowd:true);
        Assert.Equal(VerticalDistrict.IdV3,arena.MapId);
        Assert.Equal(district.Roster.Civilians.Length+4,arena.PublicSnapshot().Length);
        for(int i=0;i<60;i++)arena.Step();
        Assert.Equal(60,arena.Tick);
        Assert.All(arena.PublicSnapshot(),b=>Assert.True(b.Position.Finite));
    }
}

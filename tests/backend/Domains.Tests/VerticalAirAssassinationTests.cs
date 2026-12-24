using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class VerticalAirAssassinationTests
{
    // Strike from a roof at somebody in the street, with or without a lock on them.
    private static bool Leap(SpatialPoint perch,int surface,SpatialPoint street,bool locked)
    {
        var d=VerticalDistrict.CreateV3();
        var spawns=new[]{new SpatialSpawn(1,perch,surface),new SpatialSpawn(2,street),d.Roster.Spawns[2],d.Roster.Spawns[3]};
        var arena=new VerticalPracticeArena(d,new SpatialBlockoutWorld(d),PracticeModeCatalog.Assassinate,3,spawns,Array.Empty<SpatialPoint>());
        int victim=arena.PrivateFor(2).EntityId;
        for(int tick=1;tick<=80;tick++)
        {
            arena.Submit(1,new VerticalIntent(tick,0,0,false,tick==31?VerticalAction.Strike:VerticalAction.None,
                tick==31&&locked?victim:0));
            arena.Step();
        }
        return !arena.PrivateFor(2).Alive&&arena.PrivateFor(1).Alive&&arena.PrivateFor(1).Position.Height<.1f;
    }

    [Theory]
    [InlineData(-9f,-19.6f,9.5f,42,-9f,-13f)]
    [InlineData(53f,-19.6f,14f,45,53f,-13.8f)]
    [InlineData(31.5f,19.6f,12f,52,29f,13.6f)]
    public void ALockedTargetWellBelowTheRoofIsReachedByLeaping(float x,float z,float height,int surface,float tx,float tz)
    {
        Assert.True(Leap(new(x,z,height),surface,new(tx,tz,0),true));
    }

    [Fact]
    public void WithoutALockOnlyTheShortDropRemains()
    {
        Assert.False(Leap(new(-46,-19.6f,7.5f),40,new(-46,-13.6f,0),false));
        Assert.True(Leap(new(-46,-19.6f,7.5f),40,new(-46,-16,0),false));
    }

    [Fact]
    public void ATargetBeyondReachStaysUntouched()
    {
        Assert.False(Leap(new(-9,-19.6f,9.5f),42,new(-9,-11,0),true));
    }
}

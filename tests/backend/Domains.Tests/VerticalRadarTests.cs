using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class VerticalRadarTests
{
    private static VerticalPracticeArena Arena(string mode,params (float x,float z)[] at)
    {
        var d=VerticalDistrict.CreateV3();
        var spawns=at.Select((p,i)=>new SpatialSpawn(i+1,new SpatialPoint(p.x,p.z,0))).ToArray();
        return new VerticalPracticeArena(d,new SpatialBlockoutWorld(d),mode,19,spawns,Array.Empty<SpatialPoint>(),
            selectedAppearances:new[]{0,1,2,3},catalogSize:8);
    }
    private static VerticalPracticeArena Spread()=>Arena(PracticeModeCatalog.Contract,(-30,0),(-20,0),(30,0),(20,14));
    // Players wear different looks, so the wanted look names the target.
    private static int TargetSlot(VerticalPracticeArena arena,int slot)=>arena.PrivateFor(slot).TargetAppearance+1;

    [Fact]
    public void TheReadingGivesACoarseDirectionAndABandForTheTarget()
    {
        var arena=Spread();arena.Step();
        for(int slot=1;slot<=4;slot++)
        {
            var own=arena.PrivateFor(slot);var target=arena.PrivateFor(TargetSlot(arena,slot));
            double dx=target.Position.X-own.Position.X,dz=target.Position.Z-own.Position.Z,distance=own.Position.Distance(target.Position);
            var radar=own.Radar!.Value;
            Assert.Equal(distance>32?0:distance>16?1:distance>7?2:3,radar.Band);
            if(radar.Band==3){Assert.Equal(-1,radar.Sector);continue;}
            int expected=((int)Math.Round(Math.Atan2(dz,dx)/(Math.PI/6))+12)%12;
            Assert.Equal(expected,radar.Sector);
        }
    }

    [Fact]
    public void VeryCloseThereIsNoDirectionLeft()
    {
        var arena=Arena(PracticeModeCatalog.Contract,(-3,-12),(-1,-12),(1,-12),(3,-12));arena.Step();
        for(int slot=1;slot<=4;slot++)
            Assert.Equal((-1,3),(arena.PrivateFor(slot).Radar!.Value.Sector,arena.PrivateFor(slot).Radar!.Value.Band));
    }

    [Fact]
    public void TheReadingIsRefreshedTwiceASecondOnly()
    {
        var arena=Spread();arena.Step();
        int runner=TargetSlot(arena,1);
        var first=arena.PrivateFor(1).Radar;
        var seen=new List<VerticalRadar?>();
        for(int tick=1;tick<=13;tick++)
        {
            arena.Submit(runner,new VerticalIntent(tick,0,1,true));
            arena.Step();seen.Add(arena.PrivateFor(1).Radar);
        }
        Assert.All(seen,reading=>Assert.Equal(first,reading));
    }

    [Fact]
    public void WithoutAnAssignedTargetThereIsNoRadar()
    {
        var arena=Arena(PracticeModeCatalog.Assassinate,(-30,0),(-20,0),(30,0),(20,14));arena.Step();
        for(int slot=1;slot<=4;slot++)Assert.Null(arena.PrivateFor(slot).Radar);
    }

    [Fact]
    public void AManhuntRadarBelongsToTheHuntersOnly()
    {
        var arena=Arena(PracticeModeCatalog.Manhunt,(-30,0),(-20,0),(30,0),(20,14));arena.Step();
        for(int slot=1;slot<=4;slot++)
            Assert.Equal(arena.PrivateFor(slot).Hunter,arena.PrivateFor(slot).Radar.HasValue);
    }
}

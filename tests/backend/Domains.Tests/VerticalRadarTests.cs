using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class VerticalRadarTests
{
    private static VerticalPracticeArena Arena(string mode,params (float x,float z)[] at)=>Arena(19,mode,at);
    private static VerticalPracticeArena Arena(int seed,string mode,params (float x,float z)[] at)
    {
        var d=VerticalDistrict.CreateV3();
        var spawns=at.Select((p,i)=>new SpatialSpawn(i+1,new SpatialPoint(p.x,p.z,0))).ToArray();
        return new VerticalPracticeArena(d,new SpatialBlockoutWorld(d),mode,seed,spawns,Array.Empty<SpatialPoint>(),
            selectedAppearances:new[]{0,1,2,3},catalogSize:8);
    }
    private static VerticalPracticeArena Spread(int seed=19)=>Arena(seed,PracticeModeCatalog.Contract,(-30,0),(-20,0),(30,0),(20,14));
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
            Assert.InRange(radar.Sector,0,11);
            Assert.InRange(Off(radar.Sector,dx,dz),0,Blur);
        }
    }
    // Degrees between the true bearing and the middle of the reported sector.
    private const double Blur=35.001;
    private static double Off(int sector,double dx,double dz)
    {
        double off=Math.Abs(Math.Atan2(dz,dx)*180/Math.PI-sector*30)%360;
        return Math.Min(off,360-off);
    }

    // An exact sector would pick the target out of its lookalikes as they cross the boundaries.
    [Fact]
    public void TheDirectionIsBlurredButNeverPointsAway()
    {
        int exact=0,blurred=0;
        for(int seed=1;seed<=40;seed++)
        {
            var arena=Spread(seed);arena.Step();
            for(int slot=1;slot<=4;slot++)
            {
                var own=arena.PrivateFor(slot);var target=arena.PrivateFor(TargetSlot(arena,slot));
                if(own.Radar!.Value.Sector<0)continue;
                double off=Off(own.Radar.Value.Sector,target.Position.X-own.Position.X,target.Position.Z-own.Position.Z);
                Assert.InRange(off,0,Blur);
                if(off<=15)exact++;else blurred++;
            }
        }
        Assert.True(exact>blurred&&blurred>0,$"exact {exact}, blurred {blurred}");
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

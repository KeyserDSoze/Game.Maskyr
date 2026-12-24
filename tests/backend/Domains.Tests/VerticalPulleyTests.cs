using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class VerticalPulleyTests
{
    private static VerticalPracticeArena Arena(VerticalDistrict d,SpatialPoint first,SpatialPoint second)
    {
        var spawns=new[]{new SpatialSpawn(1,first),new SpatialSpawn(2,second),d.Roster.Spawns[2],d.Roster.Spawns[3]};
        return new VerticalPracticeArena(d,new SpatialBlockoutWorld(d),PracticeModeCatalog.Deathmatch,3,spawns,Array.Empty<SpatialPoint>());
    }
    private static VerticalPublicBody Body(VerticalPracticeArena arena,int slot)=>
        arena.PublicSnapshot().Single(b=>b.EntityId==arena.PrivateFor(slot).EntityId);

    [Fact]
    public void TheDistrictHasTwoPulleysOntoTallRoofs()
    {
        var d=VerticalDistrict.CreateV3();
        Assert.Equal(new[]{1,2},d.Pulleys.Select(p=>p.Id).ToArray());
        foreach(var p in d.Pulleys)
        {
            Assert.True(p.Ride.Exit.Height>=9,$"pulley {p.Id} only reaches {p.Ride.Exit.Height}");
            Assert.True(d.Map.Contains(p.Ride.From,p.Ride.Entry)&&d.Map.Contains(p.Ride.To,p.Ride.Exit));
            // The rope hangs clear of balconies and ledges; the client draws the swing over the eaves to match.
            Assert.Equal(2.4f,Math.Abs(p.Ride.Entry.Z-p.Ride.Exit.Z),2);
        }
        Assert.True(d.Pulleys[0].Ride.Entry.Distance(d.Pulleys[1].Ride.Entry)>40);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void KickingAPulleyCarriesThePlayerToTheRoofInAboutTwoSeconds(int index)
    {
        var d=VerticalDistrict.CreateV3();var pulley=d.Pulleys[index];
        var arena=Arena(d,pulley.Ride.Entry,d.Roster.Spawns[1].Position);
        int arrived=0;
        for(int tick=1;tick<=90&&arrived==0;tick++)
        {
            arena.Submit(1,new VerticalIntent(tick,0,0,false,tick==1?VerticalAction.Interact:VerticalAction.None));
            arena.Step();
            if(Body(arena,1).Motion==TraversalState.Grounded&&Body(arena,1).Position.Height>8)arrived=tick;
        }
        Assert.InRange(arrived,30,66);
        Assert.Equal(pulley.Ride.Exit.Height,Body(arena,1).Position.Height,2);
    }

    [Fact]
    public void TheCounterweightNeedsAMomentBeforeTheNextRide()
    {
        var d=VerticalDistrict.CreateV3();var pulley=d.Pulleys[0];
        var aside=new SpatialPoint(pulley.Ride.Entry.X+4,pulley.Ride.Entry.Z,0);
        var arena=Arena(d,pulley.Ride.Entry,aside);
        int ack=0;
        float Kick(int until)
        {
            // The second player walks to the rope and kicks every tick.
            for(;ack<until;)
            {
                ack++;
                var at=arena.PrivateFor(2).Position;
                float dx=pulley.Ride.Entry.X-at.X;
                arena.Submit(1,new VerticalIntent(ack,0,0,false,ack==1?VerticalAction.Interact:VerticalAction.None));
                arena.Submit(2,new VerticalIntent(ack,Math.Abs(dx)>.3f?Math.Sign(dx):0,0,false,
                    Math.Abs(dx)>.3f?VerticalAction.None:VerticalAction.Interact));
                arena.Step();
            }
            return arena.PrivateFor(2).Position.Height;
        }
        Assert.Equal(0f,Kick(120));
        Assert.True(Kick(300)>8,"the rope never came back");
    }

    [Fact]
    public void AwayFromTheRopeNothingHappens()
    {
        var d=VerticalDistrict.CreateV3();var pulley=d.Pulleys[0];
        var start=new SpatialPoint(pulley.Ride.Entry.X+2,pulley.Ride.Entry.Z,0);
        var arena=Arena(d,start,d.Roster.Spawns[1].Position);
        for(int tick=1;tick<=20;tick++){arena.Submit(1,new VerticalIntent(tick,0,0,false,VerticalAction.Interact));arena.Step();}
        Assert.Equal(TraversalState.Grounded,Body(arena,1).Motion);
        Assert.Equal(0f,Body(arena,1).Position.Height);
    }
}

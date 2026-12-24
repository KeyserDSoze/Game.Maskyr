using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class VerticalCrowdFlowTests
{
    private static VerticalPracticeArena Arena(VerticalDistrict d,SpatialSpawn player,SpatialSpawn other,params SpatialPoint[] civilians)
    {
        var spawns=new[]{player,other,new SpatialSpawn(3,new SpatialPoint(-30,0,0)),new SpatialSpawn(4,new SpatialPoint(30,0,0))};
        return new VerticalPracticeArena(d,new SpatialBlockoutWorld(d),PracticeModeCatalog.Deathmatch,19,spawns,civilians);
    }
    private static VerticalPublicBody Body(VerticalPracticeArena arena,int slot)=>
        arena.PublicSnapshot().Single(b=>b.EntityId==arena.PrivateFor(slot).EntityId);
    // Five abreast and two deep: nobody can step out of the way sideways.
    private static SpatialPoint[] Crowd()=>new[]{-1.66f,-.83f,0f,.83f,1.66f}
        .SelectMany(z=>new[]{new SpatialPoint(0,-12+z,0),new SpatialPoint(.85f,-12+z,0)}).ToArray();

    [Fact]
    public void AClimberIsNotThrownOffByABodyOnTheLedge()
    {
        var d=VerticalDistrict.CreateV3();
        var link=d.Links.Single(l=>l.Id==1000);
        var start=new SpatialPoint(link.Entry.X+link.Outward.X*1.3f,link.Entry.Z+link.Outward.Z*1.3f,0);
        var arena=Arena(d,new SpatialSpawn(1,start),new SpatialSpawn(2,link.Exit,link.To));
        for(int tick=1;tick<=120;tick++)
        {
            bool up=Body(arena,1).Position.Height>2.4f&&Body(arena,1).Motion==TraversalState.Grounded;
            arena.Submit(1,new VerticalIntent(tick,up?0:-link.Outward.X,up?0:-link.Outward.Z,!up));
            arena.Step();
            Assert.NotEqual(TraversalState.Interrupted,Body(arena,1).Motion);
        }
        Assert.Equal(TraversalState.Grounded,Body(arena,1).Motion);
        Assert.Equal(link.Exit.Height,Body(arena,1).Position.Height,2);
        // Standing on someone's toes never locks either of them in place.
        for(int tick=121;tick<=165;tick++){arena.Submit(1,new VerticalIntent(tick,1,0,false));arena.Step();}
        var me=Body(arena,1);var them=Body(arena,2);
        Assert.True(!VerticalCrowdWorld.Overlap(me.Position,them.Position),$"still overlapping {me.Position.X},{me.Position.Z},{me.Position.Height} {them.Position.X},{them.Position.Z},{them.Position.Height} {me.Motion} {them.Motion}");
    }

    [Theory]
    [InlineData(true,60)]
    [InlineData(false,150)]
    public void NobodyInTheCrowdStopsAPlayer(bool run,int ticks)
    {
        var d=VerticalDistrict.CreateV3();
        var arena=Arena(d,new SpatialSpawn(1,new SpatialPoint(-3,-12,0)),new SpatialSpawn(2,new SpatialPoint(0,20,0)),Crowd());
        int stopped=0;
        for(int tick=1;tick<=ticks;tick++)
        {
            float before=arena.PrivateFor(1).Position.X;
            arena.Submit(1,new VerticalIntent(tick,1,0,run));
            arena.Step();
            if(tick>10&&arena.PrivateFor(1).Position.X-before<.005f)stopped++;
        }
        Assert.True(arena.PrivateFor(1).Position.X>2.5f,$"held at {arena.PrivateFor(1).Position.X}");
        Assert.True(stopped<=(run?3:14),$"stood still for {stopped} ticks");
    }

    [Fact]
    public void WhoeverIsLandedOnStepsAway()
    {
        var d=VerticalDistrict.CreateV3();
        VerticalPracticeArena Jump(out int tick,params SpatialPoint[] civilians)
        {
            var arena=Arena(d,new SpatialSpawn(1,new SpatialPoint(-6,-12,0)),new SpatialSpawn(2,new SpatialPoint(0,20,0)),civilians);
            for(tick=1;tick<=40;tick++)
            {
                arena.Submit(1,new VerticalIntent(tick,tick<12?1:0,0,true,tick==11?VerticalAction.Jump:VerticalAction.None));
                arena.Step();
            }
            return arena;
        }
        var landing=Jump(out _).PrivateFor(1).Position;
        var arena=Jump(out int tick,landing);
        for(;tick<=100;tick++){arena.Submit(1,new VerticalIntent(tick,0,0,false));arena.Step();}
        var other=arena.PublicSnapshot().Single(b=>Enumerable.Range(1,4).All(s=>arena.PrivateFor(s).EntityId!=b.EntityId));
        Assert.False(VerticalCrowdWorld.Overlap(arena.PrivateFor(1).Position,other.Position),
            $"still overlapping {arena.PrivateFor(1).Position.X}/{other.Position.X}");
    }

    [Fact]
    public void ARunningJumpCarriesPastAPerson()
    {
        var d=VerticalDistrict.CreateV3();
        var arena=Arena(d,new SpatialSpawn(1,new SpatialPoint(-6,-12,0)),new SpatialSpawn(2,new SpatialPoint(0,20,0)),
            new SpatialPoint(0,-12,0));
        bool jumped=false;
        for(int tick=1;tick<=75;tick++)
        {
            bool jump=!jumped&&arena.PrivateFor(1).Position.X>-2.3f;
            arena.Submit(1,new VerticalIntent(tick,1,0,true,jump?VerticalAction.Jump:VerticalAction.None));
            arena.Step();jumped|=jump;
            Assert.NotEqual(TraversalState.Interrupted,Body(arena,1).Motion);
        }
        Assert.True(jumped);
        Assert.True(arena.PrivateFor(1).Position.X>2,$"held at {arena.PrivateFor(1).Position.X}");
    }
}

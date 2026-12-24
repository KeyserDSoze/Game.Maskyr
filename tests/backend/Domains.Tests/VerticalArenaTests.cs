using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;
public sealed class VerticalArenaTests
{
    private static VerticalPracticeArena Create(string mode="deathmatch")
    {
        var district=VerticalDistrict.Create();
        return new VerticalPracticeArena(district,new SpatialBlockoutWorld(district),mode,17,
            new[]{new SpatialSpawn(1,new(0,-12,0)),new SpatialSpawn(2,new(0,-10.5f,0)),
                  new SpatialSpawn(3,new(5,-12,0)),new SpatialSpawn(4,new(8,-12,0))},
            new[]{new SpatialPoint(4,-10,0)});
    }
    // Slot 2 spawns looking away from slot 1; one step toward it turns it round.
    private static void FaceTheAttacker(VerticalPracticeArena a)
    {
        Assert.True(a.Submit(2,new VerticalIntent(1,0,-1,false)));a.Step();
        Assert.True(a.Submit(2,new VerticalIntent(2,0,0,false)));
        for(int i=0;i<6;i++)a.Step();
    }
    [Fact]
    public void AStrikeFromBehindIsNeitherWarnedNorParried()
    {
        var a=Create("assassinate");
        Assert.True(a.Submit(1,new VerticalIntent(1,0,0,false,VerticalAction.Strike,a.PrivateFor(2).EntityId)));
        a.Step();
        Assert.True(a.PublicSnapshot().Single(b=>b.EntityId==a.PrivateFor(1).EntityId).Windup);
        for(int i=0;i<12&&a.PrivateFor(2).Alive;i++)
        {
            Assert.Equal(0,a.PrivateFor(2).IncomingUntil);
            a.Submit(2,new VerticalIntent(i+1,0,0,false,VerticalAction.Parry));
            a.Step();
        }
        Assert.False(a.PrivateFor(2).Alive);
        Assert.Equal(0,a.PrivateFor(1).StunnedUntil);
    }
    [Fact]
    public void AttackParryCounterAndPrivateWindowAreIntegrated()
    {
        var a=Create("assassinate");
        int victim=a.PrivateFor(2).EntityId;
        FaceTheAttacker(a);
        Assert.True(a.Submit(1,new VerticalIntent(1,0,0,false,VerticalAction.Strike,victim)));
        a.Step();
        Assert.Equal(0,a.PrivateFor(1).IncomingUntil);
        Assert.Equal(a.Tick+9,a.PrivateFor(2).IncomingUntil);
        Assert.True(a.Submit(2,new VerticalIntent(3,0,0,false,VerticalAction.Parry)));
        a.Step();
        Assert.Equal(0,a.PrivateFor(2).IncomingUntil);
        Assert.True(a.PrivateFor(1).StunnedUntil>a.Tick);
        Assert.True(a.Submit(2,new VerticalIntent(4,0,0,false,VerticalAction.Strike,a.PrivateFor(1).EntityId)));
        a.Step();
        for(int i=0;i<9;i++)a.Step();
        Assert.False(a.PrivateFor(1).Alive);
        Assert.True(a.PrivateFor(2).Score>0);
    }
    [Fact]
    public void RunnerStunBlocksMovementButDoesNotKillOrAwardXp()
    {
        var a=Create("manhunt");
        // Slots 3/4 are runners in round one, face +Z then face -X via motion.
        Assert.True(a.Submit(3,new VerticalIntent(1,-1,0,false)));
        for(int i=0;i<8;i++)a.Step();
        // Use an explicit trusted spawn pair for close-range runner test.
        var d=VerticalDistrict.Create();
        a=new VerticalPracticeArena(d,new SpatialBlockoutWorld(d),"manhunt",17,
            new[]{new SpatialSpawn(1,new(0,-10.5f,0)),new SpatialSpawn(2,new(8,-12,0)),
                  new SpatialSpawn(3,new(0,-12,0)),new SpatialSpawn(4,new(5,-12,0))},Array.Empty<SpatialPoint>());
        Assert.True(a.Submit(3,new VerticalIntent(1,0,0,false,VerticalAction.Strike,a.PrivateFor(1).EntityId)));
        a.Step();for(int i=0;i<9;i++)a.Step();
        var victim=a.PrivateFor(1);
        Assert.True(victim.Alive);
        Assert.Equal(a.Tick+150,victim.StunnedUntil);
        Assert.Equal(0,a.PrivateFor(3).Score);
        Assert.True(a.Submit(1,new VerticalIntent(1,1,0,true)));
        a.Step();Assert.Equal(victim.Position,a.PrivateFor(1).Position);
    }
    [Fact]
    public void SequencedIntentExpiresAndDetachDiscardsPendingEdges()
    {
        var a=Create();
        Assert.True(a.Submit(1,new VerticalIntent(1,1,0,true)));
        Assert.False(a.Submit(1,new VerticalIntent(1,0,0,false)));
        Assert.False(a.Submit(1,new VerticalIntent(1026,0,0,false)));
        for(int i=0;i<8;i++)a.Step();
        for(int i=0;i<12;i++)a.Step();
        var p=a.PrivateFor(1).Position;
        a.Step();Assert.Equal(p,a.PrivateFor(1).Position);
        Assert.True(a.Submit(1,new VerticalIntent(2,0,0,false,VerticalAction.Strike,a.PrivateFor(2).EntityId)));
        a.Detach(1);a.Step();
        Assert.Equal(2,a.PrivateFor(1).Ack);
        Assert.Equal(0,a.PrivateFor(2).IncomingUntil);
    }
    [Fact]
    public void AuthoritativeWalkAndRunPublishDistinctActualSpeed()
    {
        var a=Create();
        var start=a.PrivateFor(1).Position;
        int sequence=1;
        Assert.True(a.Submit(1,new VerticalIntent(sequence++,1,0,false)));
        a.Step();
        var first=a.PublicSnapshot().Single(b=>b.EntityId==a.PrivateFor(1).EntityId);
        Assert.InRange(start.Distance(first.Position),.017f,.019f);
        Assert.InRange(first.Speed,.5f,.56f);
        for(int i=0;i<7;i++){Assert.True(a.Submit(1,new VerticalIntent(sequence++,1,0,false)));a.Step();}
        var walk=a.PublicSnapshot().Single(b=>b.EntityId==a.PrivateFor(1).EntityId);
        Assert.InRange(walk.Speed,2.19f,2.21f);
        for(int i=0;i<10;i++){Assert.True(a.Submit(1,new VerticalIntent(sequence++,1,0,true)));a.Step();}
        var run=a.PublicSnapshot().Single(b=>b.EntityId==a.PrivateFor(1).EntityId);
        Assert.InRange(run.Speed,4.99f,5.01f);
        Assert.True(run.Position.Distance(walk.Position)>walk.Speed/30f*10);
    }
    [Fact]
    public void JumpUsesPhysicalSupportAndReturnsToStreet()
    {
        var d=VerticalDistrict.Create();var w=new SpatialBlockoutWorld(d);
        Assert.True(w.Register(1,new(0,-15,0)));
        var b=new TraversalBody(1,d.Map,w,1,new(0,-15,0));
        Assert.True(b.TryJump(1,0,true));
        float peak=0;
        for(int i=0;i<45&&b.State!=TraversalState.Grounded;i++){b.Step();peak=Math.Max(peak,b.Position.Height);}
        Assert.InRange(peak,.9f,1.1f);
        Assert.Equal(TraversalState.Grounded,b.State);
        Assert.Equal(0f,b.Position.Height);
        Assert.InRange(b.Position.X,4.4f,4.8f);
    }
}

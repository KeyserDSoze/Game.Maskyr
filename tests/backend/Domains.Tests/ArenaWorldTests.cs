using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class ArenaWorldTests
{
    [Fact]
    public void AuthoritativeMovementUsesWorldResultRatherThanRequestedPosition()
    {
        var world=new BlockingWorld();
        var arena=new AuthoritativeArena(new[]{1,2,3,4},0,7,10,world);
        var before=arena.PrivateFor(1);
        Assert.True(arena.Submit(1,new ArenaInput(1,1,0,false)));
        arena.Step();
        var after=arena.PrivateFor(1);
        Assert.Equal(before.X,after.X);
        Assert.Equal(before.Z,after.Z);
        Assert.Equal(4,world.Registered);
        Assert.True(world.Moves>0);
    }

    [Fact]
    public void CourtyardGeometryHasClearInitialSpawnAndBoundaries()
    {
        Assert.Equal(4,ArenaLayout.Spawns.Length);
        foreach(var point in ArenaLayout.Spawns)
            Assert.DoesNotContain(ArenaLayout.Obstacles,b=>b.Contains(point,.4f));
        Assert.Contains(ArenaLayout.Obstacles,b=>b.Contains(new ArenaPoint(0,0),0));
        Assert.Contains(ArenaLayout.Obstacles,b=>b.Contains(new ArenaPoint(12,0),0));
    }

    [Fact]
    public void StarterAbilitiesAreServerOwnedAndDisguiseExpiresWithoutChangingIdentity()
    {
        var arena=new AuthoritativeArena(new[]{1,2,3,4},0,7,30);
        var self=arena.PrivateFor(1);
        var original=arena.PublicSnapshot().Single(e=>e.EntityId==self.EntityId).Appearance;
        Assert.True(arena.Submit(1,new ArenaInput(1,0,0,false,1)));
        arena.Step();
        var disguise=arena.PublicSnapshot().Single(e=>e.EntityId==self.EntityId);
        Assert.NotEqual(original,disguise.Appearance);
        Assert.True(arena.PrivateFor(1).DisguiseCooldownMs>0);
        Assert.True(arena.Submit(1,new ArenaInput(2,0,0,false,1)));
        arena.Step();
        Assert.Equal(disguise.Appearance,arena.PublicSnapshot().Single(e=>e.EntityId==self.EntityId).Appearance);
        for(int i=0;i<150;i++)arena.Step();
        Assert.Equal(original,arena.PublicSnapshot().Single(e=>e.EntityId==self.EntityId).Appearance);
        Assert.Equal(self.EntityId,arena.PrivateFor(1).EntityId);
    }

    [Fact]
    public void SmokeIsPublicSpatialEffectWithNoOwnerAndExpires()
    {
        var arena=new AuthoritativeArena(new[]{1,2,3,4},0,7,30);
        Assert.False(arena.Submit(1,new ArenaInput(1,0,0,false,9)));
        Assert.True(arena.Submit(1,new ArenaInput(1,0,0,false,2)));
        arena.Step();
        var smoke=Assert.Single(arena.PublicSmoke());
        Assert.Equal(3f,smoke.Radius);
        Assert.True(arena.PrivateFor(1).SmokeCooldownMs>0);
        Assert.DoesNotContain(typeof(ArenaSmoke).GetFields(),f=>f.Name.Contains("owner",StringComparison.OrdinalIgnoreCase));
        for(int i=0;i<91;i++)arena.Step();
        Assert.Empty(arena.PublicSmoke());
    }

    [Fact]
    public void SmokeSegmentOcclusionHandlesCrossingAndDegenerateSegments()
    {
        var center=new ArenaPoint(0,0);
        Assert.True(ArenaLayout.SegmentTouchesCircle(new(-5,0),new(5,0),center,3));
        Assert.False(ArenaLayout.SegmentTouchesCircle(new(-5,4),new(5,4),center,3));
        Assert.True(ArenaLayout.SegmentTouchesCircle(center,center,center,3));
    }

    private sealed class BlockingWorld:IArenaWorld
    {
        public int Registered,Moves;
        public void Register(int id,ArenaPoint point)=>Registered++;
        public ArenaPoint Move(int id,ArenaPoint from,ArenaPoint desired){Moves++;return from;}
        public bool TryPlace(int id,ArenaPoint point)=>true;
        public void SetVisible(int id,bool visible){}
        public bool ClearLine(int actor,int victim,ArenaPoint from,ArenaPoint to)=>false;
    }

    [Fact]
    public void RespawnCandidatesDeduplicateAndPreferClearUncrowdedPositions()
    {
        var preferred=new ArenaPoint(0,5);
        var bodies=new[]{new ArenaEntity(1,0,0,5,0,1,0,true),new ArenaEntity(2,0,5,0,0,1,0,false)};
        ArenaSmoke[] clouds=[new(1,-5,0,3,1000)];
        var ranked=RespawnOrder.Rank(preferred,ArenaLayout.Spawns,bodies,clouds,999);
        Assert.Equal(4,ranked.Length);Assert.Equal(4,ranked.Distinct().Count());
        Assert.Equal(new ArenaPoint(5,0),ranked[0]);
        Assert.Equal(new ArenaPoint(0,-5),ranked[1]);
        Assert.Equal(preferred,ranked[2]);
        Assert.Equal(new ArenaPoint(-5,0),ranked[3]);
        Assert.Equal(preferred,RespawnOrder.Rank(preferred,ArenaLayout.Spawns,Array.Empty<ArenaEntity>(),clouds,1000)[0]);
    }


    [Fact]
    public void RespawnDeduplicatesNearIdenticalCardinalPositions()
    {
        var preferred=new ArenaPoint(.0000001f,-5);
        var ranked=RespawnOrder.Rank(preferred,ArenaLayout.Spawns,Array.Empty<ArenaEntity>(),Array.Empty<ArenaSmoke>(),0);
        Assert.Equal(4,ranked.Length);
        Assert.Equal(preferred,ranked[0]);
        Assert.DoesNotContain(new ArenaPoint(0,-5),ranked);
    }

}

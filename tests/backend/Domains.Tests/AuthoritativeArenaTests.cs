using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class AuthoritativeArenaTests
{
    private static AuthoritativeArena Arena()=>new(new[]{1,2,3,4},24,19,480);
    [Fact]
    public void InputIsBoundedSequencedAndNeverContainsPosition()
    {
        var a=Arena();
        var before=a.PrivateFor(1);
        Assert.False(a.Submit(1,new ArenaInput(1,float.NaN,0,false)));
        Assert.False(a.Submit(99,new ArenaInput(1,1,1,false)));
        Assert.True(a.Submit(1,new ArenaInput(1,1,1,false)));
        Assert.False(a.Submit(1,new ArenaInput(1,0,0,false)));
        Assert.False(a.Submit(1,new ArenaInput(5000,0,0,false)));
        a.Step();
        var after=a.PrivateFor(1);
        var distance=Math.Sqrt(Math.Pow(after.X-before.X,2)+Math.Pow(after.Z-before.Z,2));
        Assert.InRange(distance,0.10,0.107);
        Assert.Equal(1,after.AcknowledgedSequence);
    }

    [Fact]
    public void InputExpiresAndDoesNotAdvanceActorForever()
    {
        var a=Arena();
        a.Submit(1,new ArenaInput(1,1,0,false));
        for(int i=0;i<30;i++)a.Step();
        var before=a.PrivateFor(1);
        for(int i=0;i<30;i++)a.Step();
        var after=a.PrivateFor(1);
        Assert.Equal(before.X,after.X);
        Assert.Equal(before.Z,after.Z);
        Assert.Equal(60,a.Tick);
    }

    [Fact]
    public void PublicProjectionIsUniformAndContainsNoPlayerIdsOrTargets()
    {
        var a=Arena();
        var snapshot=a.PublicSnapshot();
        Assert.Equal(28,snapshot.Length);
        Assert.Equal(28,snapshot.Select(x=>x.EntityId).Distinct().Count());
        Assert.All(snapshot,x=>Assert.InRange(x.Appearance,0,3));
        Assert.DoesNotContain(typeof(ArenaEntity).GetFields(),f=>
            f.Name.Contains("player",StringComparison.OrdinalIgnoreCase)||
            f.Name.Contains("target",StringComparison.OrdinalIgnoreCase)||
            f.Name.Contains("role",StringComparison.OrdinalIgnoreCase));
        Assert.Contains(snapshot,x=>x.EntityId==a.PrivateFor(1).EntityId);
        Assert.NotEqual(a.PrivateFor(1).EntityId,a.PrivateFor(2).EntityId);
        Assert.InRange(a.PrivateFor(1).TargetAppearance,0,3);
    }

    [Fact]
    public void SeededCrowdAndFixedTickAreReproducible()
    {
        var a=Arena();var b=Arena();
        for(int i=0;i<60;i++){a.Step();b.Step();}
        Assert.Equal(a.PublicSnapshot(),b.PublicSnapshot());
        Assert.Equal(2000,a.ElapsedMs);
    }

    [Fact]
    public void MovementStaysInsideArenaAndFinishedSessionRejectsCommands()
    {
        var a=new AuthoritativeArena(new[]{1,2},0,3,5);
        for(int i=0;i<150;i++){a.Submit(1,new ArenaInput(i+1,1,1,false));a.Step();}
        Assert.True(a.Finished);
        Assert.InRange(a.PrivateFor(1).X,-12,12);
        Assert.InRange(a.PrivateFor(1).Z,-10,10);
        Assert.False(a.Submit(1,new ArenaInput(151,1,0,false)));
        a.Step();Assert.Equal(150,a.Tick);
    }

    [Fact]
    public void AttackCommandIsAnIntentAndNeverSuppliesTargetOrScore()
    {
        var a=Arena();
        Assert.DoesNotContain(typeof(ArenaInput).GetFields(),f=>
            f.Name.Contains("target",StringComparison.OrdinalIgnoreCase)||
            f.Name.Contains("score",StringComparison.OrdinalIgnoreCase)||
            f.Name.Contains("position",StringComparison.OrdinalIgnoreCase));
        a.Submit(1,new ArenaInput(1,0,0,true));
        a.Step();
        var score=a.PrivateFor(1).Score;
        for(int i=0;i<30;i++)a.Step();
        Assert.Equal(score,a.PrivateFor(1).Score);
    }

    [Theory]
    [InlineData(0,41,1)]
    [InlineData(1,41,2)]
    [InlineData(0,42,2)]
    [InlineData(1,42,1)]
    public void SimultaneousOpposingStrikesUseRotatingPriorityNotSubmissionOrder(int seed,int strikeTick,int winner)
    {
        var a=new AuthoritativeArena(new[]{1,2},0,seed,30);
        var b=new AuthoritativeArena(new[]{1,2},0,seed,30);
        ApproachBoth(a);ApproachBoth(b);
        while(a.Tick<strikeTick-1){a.Step();b.Step();}
        Assert.True(a.Submit(1,new ArenaInput(41,0,0,true)));
        Assert.True(a.Submit(2,new ArenaInput(41,0,0,true)));
        Assert.True(b.Submit(2,new ArenaInput(41,0,0,true)));
        Assert.True(b.Submit(1,new ArenaInput(41,0,0,true)));
        a.Step();b.Step();
        Assert.Equal(100,a.PrivateFor(winner).Score);
        Assert.True(a.PrivateFor(winner).Alive);
        Assert.False(a.PrivateFor(3-winner).Alive);
        Assert.Equal(0,a.PrivateFor(3-winner).Score);
        Assert.Equal(a.PublicSnapshot(),b.PublicSnapshot());
        Assert.Equal(a.PrivateFor(1).Score,b.PrivateFor(1).Score);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void SameTickSmokeBlocksTargetedMorphRegardlessOfSlotPriority(int seed)
    {
        var a=new AuthoritativeArena(new[]{1,2},0,seed,30);
        ApproachBoth(a);
        Assert.True(a.Submit(1,new ArenaInput(41,0,0,false,4)));
        Assert.True(a.Submit(2,new ArenaInput(41,0,0,false,2)));
        a.Step();
        Assert.Single(a.PublicSmoke());
        Assert.Equal(0,a.PrivateFor(1).Skills.MorphCooldownMs);
        Assert.True(a.PrivateFor(2).SmokeCooldownMs>0);
    }

    [Fact]
    public void InitiativeGivesEverySlotFirstPriorityOncePerCycle()
    {
        foreach(int count in new[]{2,4,8})
        foreach(int seed in new[]{0,1,-1,int.MinValue,int.MaxValue})
        {
            var first=Enumerable.Range(1,count).Select(t=>ArenaInitiative.FirstIndex(seed,t,count)).ToArray();
            Assert.Equal(Enumerable.Range(0,count),first.OrderBy(i=>i));
            Assert.Equal(first[0],ArenaInitiative.FirstIndex(seed,count+1,count));
        }
        Assert.Throws<ArgumentOutOfRangeException>(()=>ArenaInitiative.FirstIndex(0,0,4));
        Assert.Throws<ArgumentOutOfRangeException>(()=>ArenaInitiative.FirstIndex(0,1,1));
    }

    private static void ApproachBoth(AuthoritativeArena arena)
    {
        for(int i=1;i<=40;i++)
        {
            Assert.True(arena.Submit(1,new ArenaInput(i,0,-1,false)));
            Assert.True(arena.Submit(2,new ArenaInput(i,0,1,false)));
            arena.Step();
        }
    }

    [Fact]
    public void AuthoritativeBlendedHitUsesPublicMatchingBodiesEvenWithoutCivilians()
    {
        // Four restricted participants share an appearance. Test world places
        // them in a legal, close formation at the first movement update.
        var pins=Enumerable.Range(1,4).Select(slot=>new ArenaLoadout(slot,0,1)).ToArray();
        var a=new AuthoritativeArena(new[]{1,2,3,4},0,7,30,new BlendFixtureWorld(),PracticeModeCatalog.Deathmatch,pins);
        // First update places the synthetic fixture; the second settles
        // motion before evaluating stationary public body similarity.
        a.Step();a.Step();
        // Locate a slot whose assigned target is directly ahead by recreating
        // the deterministic domain ring, not by using hidden state in the client.
        var session=new MatchSession(new DeathmatchRules(),new[]{1,2,3,4},30000,7);
        int target=session.TargetOf(1);
        var actor=a.PrivateFor(1);
        var victim=a.PrivateFor(target);
        // Fixture assigns the actual target to (0,-1.5); two other figures
        // stand at (±1.4,0). All are stationary and match the current appearance.
        Assert.Equal(0f,actor.X);Assert.Equal(0f,actor.Z);
        Assert.Equal(0f,victim.X);Assert.Equal(-1.5f,victim.Z);
        Assert.Equal(SocialBlendHint.Similar,SocialBlendRules.Observe(actor.EntityId,a.PublicSnapshot()));
        Assert.True(a.Submit(1,new ArenaInput(1,0,0,true)));a.Step();
        Assert.Equal(150,a.PrivateFor(1).Score);
        Assert.False(a.PrivateFor(target).Alive);
    }

    private sealed class BlendFixtureWorld:IArenaWorld
    {
        private readonly Dictionary<int,ArenaPoint> points=new();
        private int slot;
        private readonly int target=new MatchSession(new DeathmatchRules(),new[]{1,2,3,4},30000,7).TargetOf(1);
        private int side;
        public void Register(int id,ArenaPoint point)
        {
            slot++;
            points[id]=slot==1?new ArenaPoint(0,0):slot==target?new ArenaPoint(0,-1.5f):
                new ArenaPoint(++side==1?-1.4f:1.4f,0);
        }
        public ArenaPoint Move(int id,ArenaPoint from,ArenaPoint desired)=>points[id];
        public bool TryPlace(int id,ArenaPoint point)=>true;
        public void SetVisible(int id,bool visible){}
        public bool ClearLine(int actor,int victim,ArenaPoint from,ArenaPoint to)=>true;
    }


    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StrikeSelectionOnlyQueriesOcclusionForContendersAndFallsBackIfBlocked(bool blockBest)
    {
        var world=new StrikeOcclusionFixture(blockBest);
        var arena=new AuthoritativeArena(new[]{1,2,3,4},0,7,30,world);
        arena.Step();arena.Step();
        int best=arena.PrivateFor(2).EntityId;
        int fallback=arena.PrivateFor(3).EntityId;
        Assert.True(arena.Submit(1,new ArenaInput(1,0,0,true)));
        arena.Step();
        Assert.Equal(blockBest?new[]{best,fallback}:new[]{best},world.Checked);
        Assert.NotEqual(0,arena.PrivateFor(1).Score);
    }

    private sealed class StrikeOcclusionFixture:IArenaWorld
    {
        private readonly Dictionary<int,ArenaPoint> points=new();
        private readonly bool blockBest;
        private int slot,bestId;
        public List<int> Checked {get;}=new();
        public StrikeOcclusionFixture(bool blockBest){this.blockBest=blockBest;}
        public void Register(int id,ArenaPoint point)
        {
            slot++;
            if(slot==2)bestId=id;
            points[id]=slot switch
            {
                1=>new ArenaPoint(0,0),2=>new ArenaPoint(0,-1.5f),
                3=>new ArenaPoint(.8f,-1.2f),_=>new ArenaPoint(0,1.5f)
            };
        }
        public ArenaPoint Move(int id,ArenaPoint from,ArenaPoint desired)=>points[id];
        public bool TryPlace(int id,ArenaPoint point)=>true;
        public void SetVisible(int id,bool visible){}
        public bool ClearLine(int actor,int victim,ArenaPoint from,ArenaPoint to)
        {
            Checked.Add(victim);
            return !blockBest||victim!=bestId;
        }
    }


    [Fact]
    public void OnlineRespawnWaitsForWorldAndRetriesWithBoundedFrequency()
    {
        var world=new RespawnFixture();
        var a=new AuthoritativeArena(new[]{1,2},0,0,30,world);
        ApproachBoth(a);
        Assert.True(a.Submit(1,new ArenaInput(41,0,0,true)));a.Step();
        int victim=a.PrivateFor(2).EntityId;
        Assert.False(a.PrivateFor(2).Alive);
        while(a.Tick<131)a.Step();
        Assert.False(a.PrivateFor(2).Alive);
        Assert.InRange(world.Attempts,1,5);
        int attempts=world.Attempts;
        for(int i=0;i<5;i++)a.Step();
        Assert.Equal(attempts,world.Attempts);
        Assert.False(a.Submit(2,new ArenaInput(41,0,0,false,2)));
        world.AllowPlacement=true;
        a.Step();
        Assert.True(a.PrivateFor(2).Alive);
        Assert.True(a.PublicSnapshot().Single(e=>e.EntityId==victim).Visible);
        Assert.True(a.Submit(2,new ArenaInput(41,0,0,false,2)));
        a.Step();Assert.True(a.PrivateFor(2).SmokeCooldownMs>0);
    }

    private sealed class RespawnFixture:IArenaWorld
    {
        public bool AllowPlacement;
        public int Attempts;
        public void Register(int id,ArenaPoint point){}
        public ArenaPoint Move(int id,ArenaPoint from,ArenaPoint desired)=>desired;
        public bool TryPlace(int id,ArenaPoint point){Attempts++;return AllowPlacement;}
        public void SetVisible(int id,bool visible){}
        public bool ClearLine(int actor,int victim,ArenaPoint from,ArenaPoint to)=>true;
    }

    [Fact]
    public void TerminalTickFreezesMovementAndCancelsPendingPersonalEffects()
    {
        var a=new AuthoritativeArena(new[]{1,2},0,0,3);
        ApproachBoth(a);
        a.Submit(1,new ArenaInput(41,0,0,false,6));a.Step();
        Assert.True(a.PrivateFor(2).Skills.Poisoned);
        a.Submit(2,new ArenaInput(41,0,0,false,5));a.Step();
        Assert.NotEqual(0,a.PrivateFor(2).Skills.RevealedEntityId);
        a.Submit(1,new ArenaInput(42,0,0,false,2));a.Step();
        while(a.Tick<89)a.Step();
        Assert.True(a.Submit(2,new ArenaInput(42,1,0,false,3)));
        var before=a.PrivateFor(2);
        a.Step();
        Assert.True(a.Finished);Assert.Equal(90,a.Tick);
        Assert.Equal(before.X,a.PrivateFor(2).X);Assert.Equal(before.Z,a.PrivateFor(2).Z);
        Assert.All(a.PublicSnapshot(),e=>Assert.Equal(0f,e.Speed));
        Assert.Equal(0,a.PrivateFor(2).Skills.RevealedEntityId);
        Assert.False(a.PrivateFor(2).Skills.Poisoned);
        Assert.Equal(0,a.PrivateFor(2).Skills.DecoyCooldownMs);
        Assert.True(a.PrivateFor(1).Skills.PoisonCooldownMs>0);
        Assert.Single(a.PublicSmoke());Assert.Equal(0,a.PrivateFor(1).Score);
        Assert.False(a.Submit(1,new ArenaInput(43,1,0,true)));
        var final=a.PublicSnapshot();a.Step();Assert.Equal(final,a.PublicSnapshot());
    }

    [Fact]
    public void TerminalTickRemovesEffectsExpiringAtExactBoundary()
    {
        var a=new AuthoritativeArena(new[]{1,2},24,0,7);
        while(a.Tick<29)a.Step();
        a.Submit(1,new ArenaInput(1,0,0,false,3));a.Step();
        while(a.Tick<119)a.Step();
        a.Submit(1,new ArenaInput(2,0,0,false,2));a.Step();
        Assert.Single(a.PublicSmoke());
        while(!a.Finished)a.Step();
        Assert.Empty(a.PublicSmoke());
        Assert.Equal(26,a.PublicSnapshot().Length);
        Assert.All(a.PublicSnapshot(),e=>Assert.Equal(0f,e.Speed));
    }

}

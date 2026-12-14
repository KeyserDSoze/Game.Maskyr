using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class ArenaSkillTests
{
    [Fact]
    public void EightStableCodesAreUniqueAndMatchCatalog()
    {
        Assert.Equal(new[]{"disguise","smoke","decoy","morph","reveal","poison","silence","blink"},
            Enumerable.Range(1,ArenaSkillCatalog.Count).Select(ArenaSkillCatalog.Id));
        Assert.False(ArenaSkillCatalog.IsValid(9));
    }

    [Fact]
    public void BlinkUsesWorldMovementAndCannotBeRepeatedDuringCooldown()
    {
        var arena=new AuthoritativeArena(new[]{1,2,3,4},0,7,30);
        var before=arena.PrivateFor(1);
        Assert.True(arena.Submit(1,new ArenaInput(1,0,0,false,8)));
        arena.Step();
        var after=arena.PrivateFor(1);
        Assert.Equal(before.Z+2,after.Z,3);
        Assert.True(after.Skills.BlinkCooldownMs>0);
        arena.Submit(1,new ArenaInput(2,0,0,false,8));arena.Step();
        Assert.Equal(after.Z,arena.PrivateFor(1).Z);
    }

    [Fact]
    public void DecoySharesPublicSchemaAndDisappearsAfterExpiry()
    {
        var arena=new AuthoritativeArena(new[]{1,2,3,4},0,7,30);
        var before=arena.PublicSnapshot();
        arena.Submit(1,new ArenaInput(1,0,0,false,3));arena.Step();
        var added=Assert.Single(arena.PublicSnapshot(),e=>!before.Any(p=>p.EntityId==e.EntityId));
        Assert.Equal(before.Single(e=>e.EntityId==arena.PrivateFor(1).EntityId).Appearance,added.Appearance);
        Assert.True(arena.PrivateFor(1).Skills.DecoyCooldownMs>0);
        for(int i=0;i<181;i++)arena.Step();
        Assert.Equal(4,arena.PublicSnapshot().Length);
    }

    [Fact]
    public void RevealIsPrivateAndSilencePreventsIt()
    {
        var arena=new AuthoritativeArena(new[]{1,2,3,4},0,7,30);
        int target=Enumerable.Range(2,3).Single(slot=>
            arena.PublicSnapshot().Single(e=>e.EntityId==arena.PrivateFor(slot).EntityId).Appearance==
            arena.PrivateFor(1).TargetAppearance);
        arena.Submit(target,new ArenaInput(1,0,0,false,7));
        arena.Submit(1,new ArenaInput(1,0,0,false,5));arena.Step();
        Assert.Equal(0,arena.PrivateFor(1).Skills.RevealedEntityId);
        Assert.True(arena.PrivateFor(target).Skills.SilenceCooldownMs>0);
        // Reveal is a bounded own-state feature, never a public role field.
        Assert.DoesNotContain(typeof(ArenaEntity).GetFields(),f=>f.Name.Contains("reveal",StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void PoisonWithoutAValidTargetDoesNotConsumeCooldown()
    {
        var arena=new AuthoritativeArena(new[]{1,2,3,4},0,7,30);
        arena.Submit(1,new ArenaInput(1,0,0,false,6));arena.Step();
        Assert.Equal(0,arena.PrivateFor(1).Skills.PoisonCooldownMs);
        Assert.Equal(0,arena.PrivateFor(1).Score);
    }

    [Fact]
    public void RevealShowsOnlyTheOwnAssignedTargetUntilExpiry()
    {
        var arena=new AuthoritativeArena(new[]{1,2,3,4},0,7,30);
        int target=Enumerable.Range(2,3).Single(slot=>
            arena.PublicSnapshot().Single(e=>e.EntityId==arena.PrivateFor(slot).EntityId).Appearance==
            arena.PrivateFor(1).TargetAppearance);
        arena.Submit(1,new ArenaInput(1,0,0,false,5));arena.Step();
        Assert.Equal(arena.PrivateFor(target).EntityId,arena.PrivateFor(1).Skills.RevealedEntityId);
        Assert.All(Enumerable.Range(2,3),slot=>Assert.Equal(0,arena.PrivateFor(slot).Skills.RevealedEntityId));
        for(int i=0;i<91;i++)arena.Step();
        Assert.Equal(0,arena.PrivateFor(1).Skills.RevealedEntityId);
    }

    [Fact]
    public void PoisonResolvesDelayedStrikeThroughNormalMatchRules()
    {
        var arena=new AuthoritativeArena(new[]{1,2,3,4},0,7,30);
        int target=Enumerable.Range(2,3).Single(slot=>
            arena.PublicSnapshot().Single(e=>e.EntityId==arena.PrivateFor(slot).EntityId).Appearance==
            arena.PrivateFor(1).TargetAppearance);
        int sequence=Approach(arena,target);
        Assert.True(arena.Submit(1,new ArenaInput(++sequence,0,0,false,6)));
        arena.Step();
        Assert.True(arena.PrivateFor(target).Skills.Poisoned);
        Assert.True(arena.PrivateFor(target).Alive);
        Assert.Equal(0,arena.PrivateFor(1).Score);
        for(int i=0;i<30;i++)arena.Step();
        Assert.True(arena.PrivateFor(target).Alive);
        for(int i=0;i<31;i++)arena.Step();
        Assert.False(arena.PrivateFor(target).Alive);
        Assert.Equal(100,arena.PrivateFor(1).Score);
        Assert.False(arena.PrivateFor(target).Skills.Poisoned);
    }

    [Fact]
    public void PoisonOnWrongCandidateConsumesCooldownAndUsesWrongTargetPenalty()
    {
        var arena=new AuthoritativeArena(new[]{1,2,3,4},0,7,30);
        int wrong=Enumerable.Range(2,3).First(slot=>
            arena.PublicSnapshot().Single(e=>e.EntityId==arena.PrivateFor(slot).EntityId).Appearance!=
            arena.PrivateFor(1).TargetAppearance);
        int sequence=Approach(arena,wrong);
        arena.Submit(1,new ArenaInput(++sequence,0,0,false,6));arena.Step();
        Assert.True(arena.PrivateFor(1).Skills.PoisonCooldownMs>0);
        for(int i=0;i<61;i++)arena.Step();
        Assert.Equal(-50,arena.PrivateFor(1).Score);
        Assert.True(arena.PrivateFor(wrong).Alive);
    }

    private static int Approach(AuthoritativeArena arena,int target)
    {
        int sequence=0;
        for(int i=0;i<350;i++)
        {
            var a=arena.PrivateFor(1);var b=arena.PrivateFor(target);
            float dx=b.X-a.X,dz=b.Z-a.Z;
            float distance=MathF.Sqrt(dx*dx+dz*dz);
            if(distance<=1.5f)return sequence;
            Assert.True(arena.Submit(1,new ArenaInput(++sequence,dx/distance,dz/distance,false)));
            arena.Step();
        }
        throw new InvalidOperationException("Failed to approach candidate.");
    }

    [Fact]
    public void MorphWithoutNearbyBodyDoesNotConsumeCooldown()
    {
        var arena=new AuthoritativeArena(new[]{1,2,3,4},0,7,30);
        arena.Submit(1,new ArenaInput(1,0,0,false,4));arena.Step();
        Assert.Equal(0,arena.PrivateFor(1).Skills.MorphCooldownMs);
    }

    [Fact]
    public void MorphCopiesCurrentPublicAppearanceOfNearbyPlayerWithoutCivilian()
    {
        var arena=new AuthoritativeArena(new[]{1,2,3,4},0,7,30);
        int sequence=Approach(arena,2);
        int ownId=arena.PrivateFor(1).EntityId,targetId=arena.PrivateFor(2).EntityId;
        int original=arena.PublicSnapshot().Single(e=>e.EntityId==ownId).Appearance;
        Assert.True(arena.Submit(2,new ArenaInput(1,0,0,false,1)));
        arena.Step();
        int expected=arena.PublicSnapshot().Single(e=>e.EntityId==targetId).Appearance;
        Assert.NotEqual(original,expected);
        Assert.True(arena.Submit(1,new ArenaInput(++sequence,0,0,false,4)));
        arena.Step();
        Assert.Equal(expected,arena.PublicSnapshot().Single(e=>e.EntityId==ownId).Appearance);
        Assert.True(arena.PrivateFor(1).Skills.MorphCooldownMs>0);
        Assert.Equal(0,arena.PrivateFor(1).Score);
        for(int i=0;i<181;i++)arena.Step();
        Assert.Equal(original,arena.PublicSnapshot().Single(e=>e.EntityId==ownId).Appearance);
    }

    [Fact]
    public void MorphCanCopyDecoyAndDoesNotRequireDifferentAppearanceOrHiddenRole()
    {
        var arena=new AuthoritativeArena(new[]{1,2,3,4},0,7,30);
        int ownId=arena.PrivateFor(1).EntityId;
        int original=arena.PublicSnapshot().Single(e=>e.EntityId==ownId).Appearance;
        arena.Submit(1,new ArenaInput(1,0,0,false,3));arena.Step();
        arena.Submit(1,new ArenaInput(2,0,0,false,1));arena.Step();
        Assert.NotEqual(original,arena.PublicSnapshot().Single(e=>e.EntityId==ownId).Appearance);
        arena.Submit(1,new ArenaInput(3,0,0,false,4));arena.Step();
        Assert.Equal(original,arena.PublicSnapshot().Single(e=>e.EntityId==ownId).Appearance);
        Assert.True(arena.PrivateFor(1).Skills.MorphCooldownMs>0);
    }

    [Fact]
    public void MorphRespectsWorldOcclusionEvenWhenBodyIsInRange()
    {
        var arena=new AuthoritativeArena(new[]{1,2,3,4},0,7,30,new OccludedWorld());
        int sequence=Approach(arena,2);
        int ownId=arena.PrivateFor(1).EntityId;
        int before=arena.PublicSnapshot().Single(e=>e.EntityId==ownId).Appearance;
        arena.Submit(1,new ArenaInput(++sequence,0,0,false,4));arena.Step();
        Assert.Equal(0,arena.PrivateFor(1).Skills.MorphCooldownMs);
        Assert.Equal(before,arena.PublicSnapshot().Single(e=>e.EntityId==ownId).Appearance);
    }

    private sealed class OccludedWorld:IArenaWorld
    {
        public void Register(int id,ArenaPoint point){}
        public ArenaPoint Move(int id,ArenaPoint from,ArenaPoint desired)=>desired;
        public bool TryPlace(int id,ArenaPoint point)=>true;
        public void SetVisible(int id,bool visible){}
        public bool ClearLine(int actor,int victim,ArenaPoint from,ArenaPoint to)=>false;
    }

    [Fact]
    public void MovingDecoyKeepsAppearanceIdentityAndExpiryWithoutMovingOwner()
    {
        var a=new AuthoritativeArena(new[]{1,2,3,4},0,7,30);
        var b=new AuthoritativeArena(new[]{1,2,3,4},0,7,30);
        var original=a.PublicSnapshot();var own=a.PrivateFor(1);
        Assert.True(a.Submit(1,new ArenaInput(1,0,0,false,3)));
        Assert.True(b.Submit(1,new ArenaInput(1,0,0,false,3)));
        a.Step();b.Step();
        var created=Assert.Single(a.PublicSnapshot(),x=>!original.Any(p=>p.EntityId==x.EntityId));
        bool moved=false;
        for(int i=0;i<60;i++)
        {
            a.Step();b.Step();
            var decoy=Assert.Single(a.PublicSnapshot(),x=>x.EntityId==created.EntityId);
            Assert.Equal(created.Appearance,decoy.Appearance);
            Assert.InRange(decoy.Speed,0,3.21f);
            moved|=Math.Abs(decoy.X-created.X)+Math.Abs(decoy.Z-created.Z)>.1f;
        }
        Assert.True(moved);
        Assert.Equal(a.PublicSnapshot(),b.PublicSnapshot());
        Assert.Equal(own.X,a.PrivateFor(1).X);Assert.Equal(own.Z,a.PrivateFor(1).Z);
        Assert.Equal(own.Score,a.PrivateFor(1).Score);
        for(int i=0;i<121;i++)a.Step();
        Assert.DoesNotContain(a.PublicSnapshot(),x=>x.EntityId==created.EntityId);
        Assert.True(a.PrivateFor(1).Skills.DecoyCooldownMs>0);
    }

    [Fact]
    public void DecoyMovementCannotBypassWorldCollision()
    {
        var world=new FixedBodyWorld();
        var a=new AuthoritativeArena(new[]{1,2,3,4},0,7,30,world);
        var original=a.PublicSnapshot();
        a.Submit(1,new ArenaInput(1,0,0,false,3));a.Step();
        var created=Assert.Single(a.PublicSnapshot(),x=>!original.Any(p=>p.EntityId==x.EntityId));
        for(int i=0;i<60;i++)a.Step();
        var after=Assert.Single(a.PublicSnapshot(),x=>x.EntityId==created.EntityId);
        Assert.Equal(created.X,after.X);Assert.Equal(created.Z,after.Z);Assert.Equal(0f,after.Speed);
        Assert.True(world.Moved.Contains(created.EntityId));
    }

    private sealed class FixedBodyWorld:IArenaWorld
    {
        public readonly HashSet<int> Moved=new();
        public void Register(int id,ArenaPoint point){}
        public ArenaPoint Move(int id,ArenaPoint from,ArenaPoint desired){Moved.Add(id);return from;}
        public bool TryPlace(int id,ArenaPoint point)=>true;
        public void SetVisible(int id,bool visible){}
        public bool ClearLine(int actor,int victim,ArenaPoint from,ArenaPoint to)=>true;
    }


    [Fact]
    public void CancellingActiveWindowsNeverRefundsCooldownOrAffectsOtherActors()
    {
        var runtime=ArenaSkillCatalog.CreatePractice();
        ArenaSkillCatalog.EquipPractice(runtime,1);ArenaSkillCatalog.EquipPractice(runtime,2);
        Assert.Equal(ActivationResult.Applied,runtime.Activate(1,"silence",100));
        Assert.Equal(ActivationResult.Applied,runtime.Activate(2,"silence",100));
        runtime.CancelActive(1,200);
        Assert.False(runtime.IsActive(1,"silence",199));
        Assert.False(runtime.IsActive(1,"silence",200));
        Assert.True(runtime.IsActive(2,"silence",200));
        Assert.Equal(17900,runtime.RemainingCooldown(1,"silence",200));
        Assert.Equal(ActivationResult.Cooldown,runtime.Activate(1,"silence",201));
        Assert.Equal(ActivationResult.Applied,runtime.Activate(1,"silence",18100));
        Assert.True(runtime.IsActive(1,"silence",18100));
    }

    [Fact]
    public void EliminatedPlayerLosesSilenceButRetainsCooldownAndPublicSmoke()
    {
        var arena=new AuthoritativeArena(new[]{1,2,3,4},0,7,30);
        int target=Enumerable.Range(2,3).Single(slot=>
            arena.PublicSnapshot().Single(e=>e.EntityId==arena.PrivateFor(slot).EntityId).Appearance==arena.PrivateFor(1).TargetAppearance);
        int sequence=Approach(arena,target);
        // Poison is cast before smoke; it resolves through the ordinary delayed rules.
        arena.Submit(1,new ArenaInput(++sequence,0,0,false,6));arena.Step();
        Assert.True(arena.PrivateFor(target).Skills.Poisoned);
        arena.Submit(target,new ArenaInput(1,0,0,false,7));arena.Step();
        Assert.True(arena.PrivateFor(target).Skills.Silenced);
        arena.Submit(target,new ArenaInput(2,0,0,false,2));arena.Step();
        for(int i=0;i<61;i++)arena.Step();
        Assert.False(arena.PrivateFor(target).Alive);
        Assert.False(arena.PrivateFor(target).Skills.Poisoned);
        Assert.False(arena.PrivateFor(target).Skills.Silenced);
        Assert.True(arena.PrivateFor(target).Skills.SilenceCooldownMs>0);
        Assert.Single(arena.PublicSmoke());
        for(int i=0;i<91;i++)arena.Step();
        Assert.True(arena.PrivateFor(target).Alive);
        Assert.False(arena.PrivateFor(target).Skills.Silenced);
        Assert.True(arena.PrivateFor(target).Skills.SilenceCooldownMs>0);
    }

    [Fact]
    public void ManhuntRoleSwapClearsPersonalEffectsButNotCooldownOrPublicSmoke()
    {
        var arena=new AuthoritativeArena(new[]{1,2,3,4},0,7,30,new FlatArenaWorld(),PracticeModeCatalog.Manhunt);
        for(int i=0;i<420;i++)arena.Step();
        arena.Submit(1,new ArenaInput(1,0,0,false,7));arena.Step();
        arena.Submit(1,new ArenaInput(2,0,0,false,1));arena.Step();
        arena.Submit(1,new ArenaInput(3,0,0,false,2));arena.Step();
        Assert.True(arena.PrivateFor(1).Skills.Silenced);
        int ownId=arena.PrivateFor(1).EntityId;
        Assert.NotEqual(0,arena.PublicSnapshot().Single(e=>e.EntityId==ownId).Appearance);
        while(arena.Tick<450)arena.Step();
        Assert.Equal(2,arena.PrivateFor(1).Round);
        Assert.False(arena.PrivateFor(1).Skills.Silenced);
        Assert.True(arena.PrivateFor(1).Skills.SilenceCooldownMs>0);
        Assert.True(arena.PrivateFor(1).DisguiseCooldownMs>0);
        Assert.Equal(0,arena.PublicSnapshot().Single(e=>e.EntityId==ownId).Appearance);
        Assert.Single(arena.PublicSmoke());
    }


    [Fact]
    public void ContractRotationClearsRevealAndPoisonWithoutRefundingCooldown()
    {
        var a=new AuthoritativeArena(new[]{1,2,3,4},0,7,60,new FlatArenaWorld(),PracticeModeCatalog.Wanted);
        var contract=new MatchSession(new WantedRules(),new[]{1,2,3,4},60000,7);
        int target=contract.TargetOf(1);
        int sequence=Approach(a,target);
        a.Submit(1,new ArenaInput(++sequence,0,0,false));a.Step();
        while(a.Tick<869)a.Step();
        a.Submit(1,new ArenaInput(++sequence,0,0,false,5));a.Step();
        Assert.NotEqual(0,a.PrivateFor(1).Skills.RevealedEntityId);
        a.Submit(1,new ArenaInput(++sequence,0,0,false,6));a.Step();
        Assert.True(a.PrivateFor(target).Skills.Poisoned);
        a.Submit(1,new ArenaInput(++sequence,0,0,false,1));a.Step();
        int own=a.PrivateFor(1).EntityId;
        int appearance=a.PublicSnapshot().Single(e=>e.EntityId==own).Appearance;
        while(a.Tick<900)a.Step();
        Assert.False(a.PrivateFor(target).Skills.Poisoned);
        Assert.Equal(0,a.PrivateFor(1).Skills.RevealedEntityId);
        Assert.True(a.PrivateFor(1).Skills.PoisonCooldownMs>0);
        Assert.True(a.PrivateFor(1).Skills.RevealCooldownMs>0);
        Assert.Equal(appearance,a.PublicSnapshot().Single(e=>e.EntityId==own).Appearance);
        for(int i=0;i<61;i++)a.Step();
        Assert.Equal(0,a.PrivateFor(1).Score);
        Assert.True(a.PrivateFor(target).Alive);
    }

    [Fact]
    public void DeathmatchHitCancelsOldRevealButKeepsItsCooldown()
    {
        var a=new AuthoritativeArena(new[]{1,2,3,4},0,7,30);
        var contract=new MatchSession(new DeathmatchRules(),new[]{1,2,3,4},30000,7);
        int target=contract.TargetOf(1);
        int sequence=Approach(a,target);
        a.Submit(1,new ArenaInput(++sequence,0,0,false,5));a.Step();
        Assert.NotEqual(0,a.PrivateFor(1).Skills.RevealedEntityId);
        a.Submit(1,new ArenaInput(++sequence,0,0,true));a.Step();
        Assert.Equal(100,a.PrivateFor(1).Score);
        Assert.Equal(0,a.PrivateFor(1).Skills.RevealedEntityId);
        Assert.True(a.PrivateFor(1).Skills.RevealCooldownMs>0);
    }

}

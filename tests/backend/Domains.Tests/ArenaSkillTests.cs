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
    public void MorphWithoutNearbyCivilianDoesNotConsumeCooldown()
    {
        var arena=new AuthoritativeArena(new[]{1,2,3,4},0,7,30);
        arena.Submit(1,new ArenaInput(1,0,0,false,4));arena.Step();
        Assert.Equal(0,arena.PrivateFor(1).Skills.MorphCooldownMs);
    }
}

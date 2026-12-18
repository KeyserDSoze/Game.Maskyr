using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class GameRulesTests
{
    private static MatchSession Match() => new(new DeathmatchRules(), new[] {1,2,3,4}, 10000, 7);

    [Fact]
    public void InitialTargetsAreReproducibleAndEachPlayerHasOneHunter()
    {
        var a = Match(); var b = Match();
        var targets = Enumerable.Range(1,4).Select(a.TargetOf).ToArray();
        Assert.Equal(4, targets.Distinct().Count());
        foreach (var id in Enumerable.Range(1,4))
        {
            Assert.NotEqual(id,a.TargetOf(id));
            Assert.Equal(a.TargetOf(id),b.TargetOf(id));
        }
    }

    [Fact]
    public void ValidStrikeScoresAndTargetRespawnsAfterDelay()
    {
        var m = Match(); var target = m.TargetOf(1);
        Assert.Equal(StrikeResult.Hit,m.Strike(1,target,true,true));
        Assert.Equal(150,m.ScoreOf(1));
        Assert.False(m.IsAlive(target));
        Assert.NotEqual(target,m.TargetOf(1));
        m.AdvanceTo(2999);
        Assert.False(m.IsAlive(target));
        m.AdvanceTo(3000);
        Assert.True(m.IsAlive(target));
    }

    [Fact]
    public void InvalidGeometryAndUnknownActorsDoNotScore()
    {
        var m = Match();
        Assert.Equal(StrikeResult.Rejected,m.Strike(1,m.TargetOf(1),false,false));
        Assert.Equal(StrikeResult.Rejected,m.Strike(1,99,true,false));
        Assert.Equal(StrikeResult.Rejected,m.Strike(99,1,true,false));
        Assert.Equal(StrikeResult.Rejected,m.Strike(1,1,true,false));
        Assert.Equal(0,m.ScoreOf(1));
    }

    [Fact]
    public void WrongTargetAndCivilianHavePenaltiesAndCooldown()
    {
        var m = Match();
        var wrong = Enumerable.Range(2,3).First(x=>x!=m.TargetOf(1));
        Assert.Equal(StrikeResult.WrongTarget,m.Strike(1,wrong,true,false));
        Assert.True(m.IsAlive(wrong));
        Assert.Equal(-50,m.ScoreOf(1));
        Assert.Equal(StrikeResult.Rejected,m.Strike(1,0,true,false));
        m.AdvanceTo(1000);
        Assert.Equal(StrikeResult.Civilian,m.Strike(1,0,true,false));
        Assert.Equal(-150,m.ScoreOf(1));
    }

    [Fact]
    public void DeadActorCannotStrikeAndDeadVictimCannotBeScoredAgain()
    {
        var m = Match(); var target=m.TargetOf(1);
        m.Strike(1,target,true,false);
        Assert.Equal(StrikeResult.Rejected,m.Strike(target,m.TargetOf(target),true,false));
        var other = Enumerable.Range(1,4).First(x=>x!=1&&x!=target);
        Assert.Equal(StrikeResult.Rejected,m.Strike(other,target,true,false));
        Assert.Equal(100,m.ScoreOf(1));
    }

    [Fact]
    public void DeadlineFreezesMatchAndTiesAreExplicit()
    {
        var m=Match();
        Assert.Throws<InvalidOperationException>(()=>m.Winners());
        m.AdvanceTo(10000);
        Assert.True(m.Finished);
        Assert.Equal(new[]{1,2,3,4},m.Winners());
        Assert.Equal(StrikeResult.Rejected,m.Strike(1,m.TargetOf(1),true,false));
        Assert.Throws<ArgumentOutOfRangeException>(()=>m.AdvanceTo(9999));
    }

    [Fact]
    public void UniqueWinnerAndAlternativeRuleCanBeRegistered()
    {
        var registry=new ModeRegistry();
        registry.Register(new DeathmatchRules());
        registry.Register(new AlternateRules());
        var m=new MatchSession(registry.Get("test"),new[]{1,2},10000,1);
        Assert.Equal(StrikeResult.Hit,m.Strike(1,m.TargetOf(1),true,false));
        Assert.Equal(7,m.ScoreOf(1));
        m.AdvanceTo(10000);
        Assert.Equal(new[]{1},m.Winners());
        Assert.Throws<ArgumentException>(()=>registry.Register(new AlternateRules()));
    }

    [Fact]
    public void RosterMustBeUniqueAndPositive()
    {
        Assert.Throws<ArgumentException>(()=>new MatchSession(new DeathmatchRules(),new[]{1,1},1000,1));
        Assert.Throws<ArgumentException>(()=>new MatchSession(new DeathmatchRules(),new[]{0,2},1000,1));
    }

    [Fact]
    public void LoadoutRejectsLockedUnknownDuplicateAndOversizedSkills()
    {
        var a=Abilities();
        Assert.Throws<ArgumentException>(()=>a.Equip(1,new[]{"smoke"},new[]{"disguise"},2));
        Assert.Throws<ArgumentException>(()=>a.Equip(1,new[]{"unknown"},new[]{"unknown"},2));
        Assert.Throws<ArgumentException>(()=>a.Equip(1,new[]{"smoke","smoke"},new[]{"smoke"},2));
        Assert.Throws<ArgumentException>(()=>a.Equip(1,new[]{"smoke","disguise"},new[]{"smoke","disguise"},1));
    }

    [Fact]
    public void EffectsExpireAndCooldownIsPerPlayerAndAbility()
    {
        var a=Abilities();
        a.Equip(1,new[]{"smoke","disguise"},new[]{"smoke","disguise"},2);
        a.Equip(2,new[]{"smoke"},new[]{"smoke"},2);
        Assert.Equal(ActivationResult.Applied,a.Activate(1,"smoke",0));
        Assert.Equal(ActivationResult.Cooldown,a.Activate(1,"smoke",0));
        Assert.Equal(ActivationResult.Applied,a.Activate(2,"smoke",0));
        Assert.Equal(ActivationResult.Applied,a.Activate(1,"disguise",0));
        Assert.True(a.IsActive(1,"smoke",2999));
        Assert.False(a.IsActive(1,"smoke",3000));
        Assert.Equal(7000,a.RemainingCooldown(1,"smoke",3000));
        Assert.Equal(ActivationResult.Applied,a.Activate(1,"smoke",10000));
    }

    [Fact]
    public void UnequippedAndRejectedEffectsDoNotConsumeCooldown()
    {
        var a=Abilities();
        a.Register(new AbilityDefinition("test",1000,100),new RejectEffect());
        a.Equip(1,new[]{"test"},new[]{"test"},2);
        Assert.Equal(ActivationResult.NotEquipped,a.Activate(1,"smoke",0));
        Assert.Equal(ActivationResult.Rejected,a.Activate(1,"test",0));
        Assert.Equal(0,a.RemainingCooldown(1,"test",0));
        Assert.False(a.IsActive(1,"test",0));
    }

    [Fact]
    public void ReequipCannotResetCooldownOrActiveWindow()
    {
        var a=Abilities(); a.Equip(1,new[]{"smoke"},new[]{"smoke"},2);
        a.Activate(1,"smoke",0);
        a.Equip(1,new[]{"disguise"},new[]{"disguise"},2);
        a.Equip(1,new[]{"smoke"},new[]{"smoke"},2);
        Assert.Equal(ActivationResult.Cooldown,a.Activate(1,"smoke",1));
        Assert.True(a.IsActive(1,"smoke",1));
        Assert.Throws<ArgumentOutOfRangeException>(()=>a.Activate(1,"smoke",-1));
    }

    private static AbilityRuntime Abilities()
    {
        var a=new AbilityRuntime();
        a.Register(new AbilityDefinition("smoke",10000,3000),new TimedEffect());
        a.Register(new AbilityDefinition("disguise",15000,5000),new TimedEffect());
        return a;
    }
    private sealed class RejectEffect : IAbilityEffect
    { public bool CanActivate(int actor) => false; }
    private sealed class AlternateRules : IModeRules
    {
        public string Id => "test";
        public int Score(StrikeResult result,bool blended) => result==StrikeResult.Hit?7:0;
        public long RespawnMs => 3000;
        public long StrikeCooldownMs => 1000;
    }
}

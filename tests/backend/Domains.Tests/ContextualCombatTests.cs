using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;
public sealed class ContextualCombatTests
{
    private sealed class World:IContextualCombatWorld
    {
        public int Target=2;
        public bool Clear=true,Seen=true;
        public bool Notices(int victim,int actor)=>Seen;
        public HashSet<int> Dead=new();
        public List<(int Actor,int Victim,ContextAction Action)> Resolved=new();
        public bool CanAct(int entity)=>!Dead.Contains(entity);
        public bool TrySelect(int actor,ContextAction action,out int target){target=Target;return Clear;}
        public bool CanResolve(int actor,int victim,ContextAction action)=>Clear&&CanAct(actor)&&CanAct(victim);
        public bool Resolve(int actor,int victim,ContextAction action)
        {Resolved.Add((actor,victim,action));if(action==ContextAction.Assassinate)Dead.Add(victim);return true;}
    }
    [Fact]
    public void AssassinationIsTelegraphedAndOnlyCommitsAtDeadline()
    {
        var world=new World();var combat=new ContextualCombat(world);
        Assert.True(combat.TryBegin(1,PracticeModeCatalog.Deathmatch,false));
        Assert.False(combat.TryBegin(1,PracticeModeCatalog.Deathmatch,false));
        Assert.Equal(9,combat.IncomingUntil(2));
        for(int i=0;i<8;i++)combat.Step();
        Assert.Empty(world.Resolved);
        combat.Step();
        Assert.Single(world.Resolved);
        Assert.Contains((1,2,ContextAction.Assassinate),world.Resolved);
        Assert.False(combat.TryParry(2));
    }
    [Fact]
    public void ADropWarnsOnlyInItsLastNineTicksAndLandsBeforeItResolves()
    {
        var world=new World();var combat=new ContextualCombat(world);
        Assert.True(combat.TryBeginAerial(1,2,PracticeModeCatalog.Deathmatch,false,20,()=>true));
        int due=20+ContextualCombat.PlungeStrikeTicks;
        Assert.True(combat.IsWindingUp(1));
        for(int i=0;i<due-ContextualCombat.WindupTicks-1;i++){combat.Step();Assert.Equal(0,combat.IncomingUntil(2));}
        Assert.False(combat.TryParry(2));
        combat.Step();
        Assert.Equal(due,combat.IncomingUntil(2));
        while(combat.Tick<due-1)combat.Step();
        Assert.Empty(world.Resolved);
        combat.Step();
        Assert.Single(world.Resolved);
    }
    [Fact]
    public void ADropThatCannotStartLeavesNoAttackOrCooldown()
    {
        var world=new World();var combat=new ContextualCombat(world);
        Assert.False(combat.TryBeginAerial(1,2,PracticeModeCatalog.Deathmatch,false,20,()=>false));
        Assert.False(combat.IsWindingUp(1));
        Assert.False(combat.TryBeginAerial(1,2,PracticeModeCatalog.Manhunt,false,20,()=>true));
        Assert.True(combat.TryBegin(1,PracticeModeCatalog.Deathmatch,false));
    }
    [Fact]
    public void SuccessfulEliminationProtectsTheActorForTwoSeconds()
    {
        var world=new World();var combat=new ContextualCombat(world);
        Assert.True(combat.TryBegin(1,PracticeModeCatalog.Deathmatch,false));
        for(int i=0;i<ContextualCombat.WindupTicks;i++)combat.Step();
        Assert.True(combat.IsProtected(1));
        world.Target=1;
        Assert.False(combat.TryBegin(3,PracticeModeCatalog.Deathmatch,false));
        for(int i=0;i<ContextualCombat.ProtectionTicks-1;i++)combat.Step();
        Assert.True(combat.IsProtected(1));combat.Step();
        Assert.False(combat.IsProtected(1));
        Assert.True(combat.TryBegin(3,PracticeModeCatalog.Deathmatch,false));
    }
    [Fact]
    public void ABlowTheDefenderCannotSeeGivesNoWarningAndCannotBeParried()
    {
        var world=new World{Seen=false};var combat=new ContextualCombat(world);
        Assert.True(combat.TryBegin(1,PracticeModeCatalog.Deathmatch,false));
        for(int i=0;i<ContextualCombat.WindupTicks-1;i++)
        {
            combat.Step();
            Assert.Equal(0,combat.IncomingUntil(2));
            Assert.False(combat.TryParry(2));
        }
        combat.Step();
        Assert.Single(world.Resolved);
    }
    [Fact]
    public void ADropFromOutOfSightCannotBeParried()
    {
        var world=new World{Seen=false};var combat=new ContextualCombat(world);
        Assert.True(combat.TryBeginAerial(1,2,PracticeModeCatalog.Deathmatch,false,20,()=>true));
        for(int i=0;i<20+ContextualCombat.PlungeStrikeTicks-1;i++){combat.Step();Assert.False(combat.TryParry(2));}
        combat.Step();
        Assert.Single(world.Resolved);
    }
    [Fact]
    public void ReactiveParryCancelsAttackAndEnablesEscapeOrCounter()
    {
        var world=new World();var combat=new ContextualCombat(world);
        Assert.False(combat.TryParry(2));
        Assert.True(combat.TryBegin(1,PracticeModeCatalog.Deathmatch,false));
        Assert.False(combat.TryParry(2)); // cannot prebuffer on the starting tick
        combat.Step();
        Assert.True(combat.TryParry(2));
        Assert.False(combat.TryParry(2));
        Assert.True(combat.IsStunned(1));
        Assert.False(combat.TryBegin(1,PracticeModeCatalog.Deathmatch,false));
        world.Target=1;
        Assert.True(combat.TryBegin(2,PracticeModeCatalog.Deathmatch,false));
        for(int i=0;i<9;i++)combat.Step();
        Assert.Single(world.Resolved);
        Assert.Contains((2,1,ContextAction.Assassinate),world.Resolved);
    }
    [Fact]
    public void RunnerStunsInsteadOfKillingForFiveSeconds()
    {
        var world=new World();var combat=new ContextualCombat(world);
        Assert.True(combat.TryBegin(1,PracticeModeCatalog.Manhunt,false));
        for(int i=0;i<9;i++)combat.Step();
        Assert.Contains((1,2,ContextAction.Stun),world.Resolved);
        Assert.True(combat.IsStunned(2));
        Assert.DoesNotContain(2,world.Dead);
        for(int i=0;i<149;i++)combat.Step();
        Assert.True(combat.IsStunned(2));combat.Step();Assert.False(combat.IsStunned(2));
    }
    [Fact]
    public void GeometryRecheckedAndDetachOrRoundCancelsPendingActions()
    {
        var world=new World();var combat=new ContextualCombat(world);
        Assert.True(combat.TryBegin(1,PracticeModeCatalog.Deathmatch,false));
        world.Clear=false;for(int i=0;i<9;i++)combat.Step();Assert.Empty(world.Resolved);
        world.Clear=true;
        for(int i=0;i<30;i++)combat.Step();
        Assert.True(combat.TryBegin(1,PracticeModeCatalog.Deathmatch,false));combat.Detach(1);
        for(int i=0;i<39;i++)combat.Step();Assert.Empty(world.Resolved);
        Assert.True(combat.TryBegin(1,PracticeModeCatalog.Manhunt,true));combat.ResetRound();
        for(int i=0;i<9;i++)combat.Step();Assert.Empty(world.Resolved);
    }
}

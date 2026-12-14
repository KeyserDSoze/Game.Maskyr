using Game.Maskyr.Domains.Progression;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class LoadoutRulesTests
{
    private static ProgressionPolicy Policy()=>new("test",100,40,[0L,250L],
        [new("noble",UnlockKind.Character,1),new("phantom",UnlockKind.Character,2),
         new("disguise",UnlockKind.Skill,1),new("smoke",UnlockKind.Skill,1),new("blink",UnlockKind.Skill,2)]);

    [Fact]
    public void DefaultUsesStarterContentAndTwoSlots()
    {
        var policy=Policy();
        var loadout=LoadoutRules.Default(policy,policy.Evaluate(0));
        Assert.Equal("noble",loadout.CharacterId);
        Assert.Equal(new[]{"disguise","smoke"},loadout.Skills);
        Assert.True(LoadoutRules.IsAllowed(policy,policy.Evaluate(0),loadout));
    }

    [Fact]
    public void LockedUnknownRetiredDuplicateAndExcessContentAreRejected()
    {
        var policy=Policy();
        var starter=policy.Evaluate(0);
        Assert.False(LoadoutRules.IsAllowed(policy,starter,new("phantom",["smoke"])));
        Assert.False(LoadoutRules.IsAllowed(policy,starter,new("noble",["blink"])));
        Assert.False(LoadoutRules.IsAllowed(policy,starter,new("noble",["smoke","smoke"])));
        Assert.False(LoadoutRules.IsAllowed(policy,starter,new("noble",[])));
        Assert.False(LoadoutRules.IsAllowed(policy,starter,new("noble",["smoke","disguise","blink"])));
        Assert.False(LoadoutRules.IsAllowed(policy,starter with {UnlockedSkills=["retired"]},new("noble",["retired"])));
        Assert.True(LoadoutRules.IsAllowed(policy,policy.Evaluate(250),new("phantom",["blink","smoke"])));
    }
}

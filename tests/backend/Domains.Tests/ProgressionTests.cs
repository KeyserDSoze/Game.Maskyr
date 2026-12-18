using Game.Maskyr.Domains.Progression;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class ProgressionTests
{
    private static ProgressionPolicy Policy() => new(
        "alpha-v1", 100, 40, [0L, 250L, 500L, 1000L],
        [new("noble", UnlockKind.Character, 1),
         new("alchemist", UnlockKind.Character, 3),
         new("disguise", UnlockKind.Skill, 1),
         new("blink", UnlockKind.Skill, 4)]);

    [Fact]
    public void Completed_win_and_loss_both_reward_xp_with_win_greater()
    {
        var policy = Policy();
        Assert.Equal(100, policy.GetReward(MatchOutcome.Victory));
        Assert.Equal(40, policy.GetReward(MatchOutcome.Defeat));
        Assert.Throws<ArgumentOutOfRangeException>(() => policy.GetReward((MatchOutcome)99));
    }

    [Theory]
    [InlineData(0L, 1)]
    [InlineData(249L, 1)]
    [InlineData(250L, 2)]
    [InlineData(499L, 2)]
    [InlineData(500L, 3)]
    [InlineData(1000L, 4)]
    [InlineData(long.MaxValue, 4)]
    public void Level_thresholds_are_inclusive_and_final_level_is_capped(long xp, int level)
    {
        Assert.Equal(level, Policy().Evaluate(xp).Level);
    }

    [Fact]
    public void Negative_xp_is_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Policy().Evaluate(-1));
    }

    [Fact]
    public void Starter_content_and_new_unlocks_are_derived_from_level()
    {
        var policy = Policy();
        var initial = policy.Evaluate(0);
        Assert.Equal(new[] { "noble" }, initial.UnlockedCharacters);
        Assert.Equal(new[] { "disguise" }, initial.UnlockedSkills);
        var advanced = policy.Evaluate(500);
        Assert.Equal(new[] { "noble", "alchemist" }, advanced.UnlockedCharacters);
        Assert.DoesNotContain("blink", advanced.UnlockedSkills);
        Assert.Contains("blink", policy.Evaluate(1000).UnlockedSkills);
        Assert.Equal("alpha-v1", advanced.PolicyVersion);
    }

    [Fact]
    public void Settlement_crosses_multiple_thresholds_and_caps_progress_at_final_level()
    {
        var policy = new ProgressionPolicy("test-v2", 900, 20, [0L, 50L, 100L, 500L],
            [new("starter", UnlockKind.Character, 1), new("smoke", UnlockKind.Skill, 1)]);
        var change = policy.Award(0, MatchOutcome.Victory);
        Assert.Equal(900, change.AwardedXp);
        Assert.Equal(1, change.Before.Level);
        Assert.Equal(4, change.After.Level);
        Assert.Equal(900L, change.After.TotalXp);
        Assert.Null(change.After.NextLevelXp);
    }

    [Fact]
    public void Exact_next_threshold_and_overflow_are_handled()
    {
        var policy = Policy();
        var change = policy.Award(210, MatchOutcome.Defeat);
        Assert.Equal(250L, change.After.TotalXp);
        Assert.Equal(2, change.After.Level);
        Assert.Equal(500L, change.After.NextLevelXp);
        Assert.Throws<OverflowException>(() => policy.Award(long.MaxValue, MatchOutcome.Victory));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(40, 40)]
    [InlineData(39, 40)]
    [InlineData(100, 0)]
    [InlineData(100, -1)]
    public void Invalid_rewards_are_rejected(int victory, int defeat)
    {
        Assert.Throws<ArgumentException>(() => new ProgressionPolicy("v1", victory, defeat, [0L],
            [new("noble", UnlockKind.Character, 1), new("smoke", UnlockKind.Skill, 1)]));
    }

    [Fact]
    public void Policy_rejects_bad_thresholds_duplicate_content_and_missing_starter()
    {
        UnlockDefinition[] starter = [new("noble", UnlockKind.Character, 1), new("smoke", UnlockKind.Skill, 1)];
        foreach (var thresholds in new long[][] { [], [1], [0, 0], [0, 500, 250], [0, -1] })
            Assert.Throws<ArgumentException>(() => new ProgressionPolicy("v1", 100, 40, thresholds, starter));
        Assert.Throws<ArgumentException>(() => new ProgressionPolicy("v1", 100, 40, [0L],
            [.. starter, new("noble", UnlockKind.Character, 1)]));
        Assert.Throws<ArgumentException>(() => new ProgressionPolicy("v1", 100, 40, [0L],
            [.. starter, new("blink", UnlockKind.Skill, 2)]));
        Assert.Throws<ArgumentException>(() => new ProgressionPolicy("v1", 100, 40, [0L], []));
    }

    [Fact]
    public void Policy_copies_mutable_configuration()
    {
        long[] thresholds = [0, 250];
        UnlockDefinition[] content = [new("noble", UnlockKind.Character, 1), new("smoke", UnlockKind.Skill, 1)];
        var policy = new ProgressionPolicy("v1", 100, 40, thresholds, content);
        thresholds[1] = 1;
        content[0] = new("other", UnlockKind.Character, 1);
        Assert.Equal(1, policy.Evaluate(1).Level);
        Assert.Equal(new[] { "noble" }, policy.Evaluate(0).UnlockedCharacters);
    }
}

using Game.Maskyr.Domains.Progression;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Game.Maskyr.Applications.Tests;

public sealed class ProgressionConfigurationTests
{
    [Fact]
    public void Alpha_configuration_contains_four_characters_and_eight_skills()
    {
        using var factory = new WebApplicationFactory<Program>();
        var policy = factory.Services.GetRequiredService<ProgressionPolicy>();
        Assert.Equal("alpha-v1", policy.Version);
        Assert.Equal(100, policy.GetReward(MatchOutcome.Victory));
        Assert.Equal(40, policy.GetReward(MatchOutcome.Defeat));
        Assert.Single(policy.Evaluate(0).UnlockedCharacters);
        Assert.Equal(2, policy.Evaluate(0).UnlockedSkills.Count);
        var final = policy.Evaluate(long.MaxValue);
        Assert.Equal(10, final.Level);
        Assert.Equal(4, final.UnlockedCharacters.Count);
        Assert.Equal(8, final.UnlockedSkills.Count);
    }
}

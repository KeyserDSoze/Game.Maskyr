using Game.Maskyr.Domains.Players;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class ExternalIdentityTests
{
    [Theory]
    [InlineData(null, "user")]
    [InlineData("not-a-url", "user")]
    [InlineData("ftp://issuer.example", "user")]
    [InlineData("https://issuer.example", null)]
    [InlineData("https://issuer.example", " ")]
    [InlineData("https://issuer.example", "bad\nsubject")]
    public void Invalid_identity_is_rejected(string? issuer, string? subject)
    {
        Assert.False(ExternalIdentity.TryCreate(issuer, subject, out _));
    }

    [Fact]
    public void Identity_is_case_sensitive_and_not_normalized()
    {
        Assert.True(ExternalIdentity.TryCreate("https://issuer.example/", "Player", out var first));
        Assert.True(ExternalIdentity.TryCreate("https://issuer.example/", "player", out var second));
        Assert.True(ExternalIdentity.TryCreate("https://issuer.example", "Player", out var third));
        Assert.NotEqual(first, second);
        Assert.NotEqual(first, third);
        Assert.Equal("https://issuer.example/", first!.Issuer);
        Assert.Equal("Player", first!.Subject);
    }

    [Fact]
    public void Oversize_identity_is_rejected()
    {
        Assert.False(ExternalIdentity.TryCreate("https://issuer.example", new string('a', 256), out _));
        Assert.False(ExternalIdentity.TryCreate("https://issuer.example/" + new string('a', 512), "user", out _));
    }
}

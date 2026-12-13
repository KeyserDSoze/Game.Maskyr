using Game.Maskyr.Applications.Identity;
using Xunit;

namespace Game.Maskyr.Applications.Tests;

public sealed class IdentityConfigurationTests
{
    [Fact]
    public void Missing_external_identity_configuration_is_fail_closed()
    {
        var settings = IdentityConfiguration.Resolve(null, null, false, false, null);
        Assert.Null(settings.Authority);
        Assert.True(settings.RequireHttpsMetadata);
        Assert.Null(settings.MetadataAddress);
    }

    [Theory]
    [InlineData("http://provider.example", "api")]
    [InlineData("https://provider.example", null)]
    [InlineData(null, "api")]
    public void Incomplete_or_insecure_external_authority_is_rejected(string? authority, string? audience)
    {
        Assert.Throws<InvalidOperationException>(() => IdentityConfiguration.Resolve(authority, audience, false, true, null));
    }

    [Fact]
    public void External_authority_keeps_https_metadata()
    {
        var settings = IdentityConfiguration.Resolve("https://provider.example/realm", "api", false, false, null);
        Assert.Equal("https://provider.example/realm", settings.Authority);
        Assert.Equal("api", settings.Audience);
        Assert.True(settings.RequireHttpsMetadata);
    }

    [Theory]
    [InlineData(false, "http://127.0.0.1:8081/realms/maskyr")]
    [InlineData(true, "http://attacker.example/realms/maskyr")]
    [InlineData(true, "http://127.0.0.1:8081/realms/other")]
    [InlineData(true, "http://127.0.0.1:8081/realms/maskyr?extra=1")]
    [InlineData(true, null)]
    public void Local_identity_requires_development_and_exact_loopback_issuer(bool development, string? issuer)
    {
        Assert.Throws<InvalidOperationException>(() => IdentityConfiguration.Resolve(null, null, true, development, issuer));
    }

    [Fact]
    public void Local_identity_cannot_mix_external_settings()
    {
        Assert.Throws<InvalidOperationException>(() => IdentityConfiguration.Resolve(
            "https://provider.example", "api", true, true, "http://127.0.0.1:8081/realms/maskyr"));
    }

    [Fact]
    public void Local_identity_uses_fixed_private_metadata_and_dedicated_audience()
    {
        var settings = IdentityConfiguration.Resolve("", "", true, true, "http://127.0.0.1:8081/realms/maskyr");
        Assert.Equal("http://127.0.0.1:8081/realms/maskyr", settings.Authority);
        Assert.Equal("http://identity:8080/realms/maskyr/.well-known/openid-configuration", settings.MetadataAddress);
        Assert.Equal("maskyr-api", settings.Audience);
        Assert.False(settings.RequireHttpsMetadata);
    }
}

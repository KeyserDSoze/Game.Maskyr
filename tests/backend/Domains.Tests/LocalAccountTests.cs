using Game.Maskyr.Domains.Players;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class LocalAccountTests
{
    [Theory]
    [InlineData("user1", "user1")]
    [InlineData("Mario.Rossi", "mario.rossi")]
    [InlineData("a_b-c", "a_b-c")]
    public void UserNamesAreComparedWithoutCase(string name, string key)
    {
        Assert.True(LocalAccountRules.TryNormalize(name, out var actual));
        Assert.Equal(key, actual);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ab")]
    [InlineData("abcdefghijklmnopqrstu")]
    [InlineData("mario rossi")]
    [InlineData(" mario")]
    [InlineData("maríò")]
    [InlineData("mario@example")]
    public void UnusableUserNamesAreRefused(string? name) => Assert.False(LocalAccountRules.TryNormalize(name, out _));

    [Fact]
    public void PasswordsNeedEightToSixtyFourPrintableCharacters()
    {
        Assert.True(LocalAccountRules.AcceptsPassword("otto-car"));
        Assert.True(LocalAccountRules.AcceptsPassword("con spazi e àccenti"));
        Assert.True(LocalAccountRules.AcceptsPassword(new string('x', 64)));
        Assert.False(LocalAccountRules.AcceptsPassword("sette12"));
        Assert.False(LocalAccountRules.AcceptsPassword(new string('x', 65)));
        Assert.False(LocalAccountRules.AcceptsPassword("riga\nnuova"));
        Assert.False(LocalAccountRules.AcceptsPassword(null));
    }

    [Fact]
    public void OnlyASaltedHashOfThePasswordIsKept()
    {
        var first = PasswordHash.Create("parola segreta");
        var second = PasswordHash.Create("parola segreta");

        Assert.NotEqual(first, second);
        Assert.DoesNotContain("parola", first);
        Assert.StartsWith("pbkdf2-sha256$600000$", first);
        Assert.True(PasswordHash.Verify("parola segreta", first));
        Assert.True(PasswordHash.Verify("parola segreta", second));
        Assert.False(PasswordHash.Verify("parola segretA", first));
    }

    [Theory]
    [InlineData("")]
    [InlineData("parola")]
    [InlineData("pbkdf2-sha256$0$AAAA$AAAA")]
    [InlineData("pbkdf2-sha256$600000$not-base64$AAAA")]
    [InlineData("pbkdf2-sha256$600000000$AAAAAAAAAAAAAAAAAAAAAA==$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=")]
    public void ADamagedHashNeverMatches(string stored) => Assert.False(PasswordHash.Verify("parola", stored));
}

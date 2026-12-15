using Game.Maskyr.MatchHarness;
using Xunit;

namespace Game.Maskyr.Applications.Tests;
public sealed class TrainingDirectoryTests
{
    [Fact]
    public void AllocationIsBoundedAndReleasesOnlyTheMatchingSession()
    {
        var directory=new TrainingDirectory();
        Assert.Null(directory.Create("invalid",6));
        Assert.Null(directory.Create("noble",5));
        var first=directory.Create("merchant",8);
        Assert.NotNull(first);
        Assert.Null(directory.Create("noble",6));
        Assert.False(directory.TryClaim(first!.MatchId,new string('0',64),"merchant",out _));
        Assert.False(directory.TryClaim(first.MatchId,first.Ticket,"noble",out _));
        Assert.True(directory.TryClaim(first.MatchId,first.Ticket,"merchant",out var session));
        Assert.NotNull(session);
        Assert.False(directory.TryClaim(first.MatchId,first.Ticket,"merchant",out _));
        directory.Release(Guid.NewGuid());
        Assert.Null(directory.Create("noble",6));
        directory.Release(first.MatchId);
        var second=directory.Create("noble",6);
        Assert.NotNull(second);
        Assert.NotEqual(first.MatchId,second!.MatchId);
        Assert.False(directory.TryClaim(first.MatchId,first.Ticket,"merchant",out _));
    }
}

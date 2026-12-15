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

    private sealed class Clock:TimeProvider
    {
        private long ticks;
        public override long TimestampFrequency=>TimeSpan.TicksPerSecond;
        public override long GetTimestamp()=>ticks;
        public void Advance(TimeSpan span)=>ticks+=span.Ticks;
    }

    [Fact]
    public void DifficultyIsPinnedAndInvalidDoesNotOccupyCapacity()
    {
        var directory=new TrainingDirectory();
        Assert.Null(directory.Create("noble",6,"impossible"));
        var allocation=directory.Create("merchant",8,"expert");
        Assert.NotNull(allocation);
        Assert.Equal("expert",allocation!.Difficulty);
        Assert.True(directory.TryClaim(allocation.MatchId,allocation.Ticket,"merchant",out var session));
        Assert.Equal(global::Maskyr.Rules.TrainingDifficulty.Expert,session!.Difficulty);
        Assert.Null(directory.Result(allocation.MatchId,allocation.Ticket));
    }

    [Fact]
    public void UnclaimedAndAbandonedSessionsDoNotExposeResults()
    {
        var directory=new TrainingDirectory();
        var allocation=directory.Create("noble",4)!;
        Assert.Null(directory.Result(allocation.MatchId,allocation.Ticket));
        Assert.True(directory.TryClaim(allocation.MatchId,allocation.Ticket,"noble",out _));
        directory.Release(allocation.MatchId);
        Assert.Null(directory.Result(allocation.MatchId,allocation.Ticket));
        Assert.NotNull(directory.Create("noble",4));
    }

    [Fact]
    public void CompletedReceiptIsScopedRetainedBrieflyAndDoesNotBlockNextMatch()
    {
        var clock=new Clock();
        var directory=new TrainingDirectory(clock);
        var first=directory.Create("merchant",8,"beginner")!;
        Assert.True(directory.TryClaim(first.MatchId,first.Ticket,"merchant",out var session));
        for(int i=0;i<14400;i++)session!.Advance();
        var result=directory.Result(first.MatchId,first.Ticket);
        Assert.NotNull(result);
        Assert.Equal("merchant",result!.Scores[0].Character);
        Assert.Equal(4,result.Scores.Length);
        Assert.Null(directory.Result(first.MatchId,new string('0',64)));
        Assert.Null(directory.Result(Guid.NewGuid(),first.Ticket));
        directory.Release(first.MatchId);
        var second=directory.Create("noble",6)!;
        Assert.Equal("standard",second.Difficulty);
        Assert.NotNull(directory.Result(first.MatchId,first.Ticket));
        Assert.Null(directory.Result(second.MatchId,first.Ticket));
        clock.Advance(TimeSpan.FromSeconds(60));
        Assert.Null(directory.Result(first.MatchId,first.Ticket));
        Assert.NotNull(directory.Create("noble",4));
    }
}

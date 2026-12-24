using Game.Maskyr.MatchHarness;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace Game.Maskyr.Applications.Tests;
public sealed class TrainingDirectoryTests
{
    [Theory]
    [InlineData("127.0.0.1",false,null,false,false,true)]
    [InlineData("127.0.0.1",true,"1",false,false,true)]
    [InlineData("127.0.0.1",true,null,false,false,false)]
    [InlineData("127.0.0.1",true,"0",false,false,false)]
    [InlineData("127.0.0.1",true,"1",true,false,false)]
    [InlineData("127.0.0.1",true,"1",false,true,false)]
    [InlineData("localhost",false,null,false,false,false)]
    internal void NativeGuardAllowsOnlyMarkedOrigin(string host,bool origin,string? marker,bool forwarded,bool xForwarded,bool expected)
    {
        var context=new DefaultHttpContext();
        context.Request.Host=new HostString(host);
        if(origin)context.Request.Headers.Origin="http://127.0.0.1:8099";
        if(marker is not null)context.Request.Headers["X-Maskyr-Native"]=marker;
        if(forwarded)context.Request.Headers["Forwarded"]="for=127.0.0.1";
        if(xForwarded)context.Request.Headers["X-Forwarded-For"]="127.0.0.1";
        Assert.Equal(expected,NativeTrainingHost.AllowsRequest(context.Request));
    }

    [Theory]
    [InlineData("127.0.0.1",false,true)]
    [InlineData("192.168.1.20",false,false)]
    [InlineData("192.168.1.20",true,true)]
    [InlineData("10.0.0.5",true,true)]
    [InlineData("172.20.4.9",true,true)]
    [InlineData("100.101.102.103",true,true)]
    [InlineData("8.8.8.8",true,false)]
    [InlineData("172.32.0.1",true,false)]
    [InlineData("100.128.0.1",true,false)]
    [InlineData("10.1",true,false)]
    [InlineData("game.example.com",true,false)]
    internal void OnlyAHostThatOptedInIsReachedByItsNetworkAddress(string host,bool lan,bool expected)
    {
        var context=new DefaultHttpContext();
        context.Request.Host=new HostString(host,8099);
        Assert.Equal(expected,NativeTrainingHost.AllowsRequest(context.Request,lan));
    }

    [Theory]
    [InlineData("deathmatch")]
    [InlineData("contract")]
    [InlineData("wanted")]
    [InlineData("assassinate")]
    [InlineData("manhunt")]
    public void TrainingOffersEveryMode(string mode)
    {
        var directory=new TrainingDirectory();
        var allocation=directory.Create("merchant",8,mode:mode)!;
        Assert.Equal(mode,allocation.Mode);
        Assert.True(directory.TryClaim(allocation.MatchId,allocation.Ticket,"merchant",out var session));
        using var frame=System.Text.Json.JsonDocument.Parse(session!.Initial());
        Assert.Equal(mode,frame.RootElement.GetProperty("mode").GetString());
    }

    [Fact]
    public void ContractNamesATargetAndUnknownModesAreRefused()
    {
        var directory=new TrainingDirectory();
        Assert.Null(directory.Create("merchant",8,mode:"tag"));
        var allocation=directory.Create("merchant",8,mode:"contract")!;
        Assert.Equal("contract",allocation.Mode);
        Assert.True(directory.TryClaim(allocation.MatchId,allocation.Ticket,"merchant",out var session));
        using var frame=System.Text.Json.JsonDocument.Parse(session!.Initial());
        Assert.Equal("contract",frame.RootElement.GetProperty("mode").GetString());
        Assert.InRange(frame.RootElement.GetProperty("self").GetProperty("targetAppearance").GetInt32(),0,7);
        Assert.Equal("deathmatch",new TrainingDirectory().Create("merchant",8)!.Mode);
    }

    [Fact]
    public void RestartCanReplaceOnlyItsOwnUnreleasedSession()
    {
        var directory=new TrainingDirectory();
        var first=directory.Create("merchant",8)!;
        Assert.Null(directory.Create("noble",6,"standard",first.MatchId,new string('0',64)));
        Assert.Null(directory.Create("noble",6,"standard",Guid.NewGuid(),first.Ticket));
        var second=directory.Create("noble",6,"standard",first.MatchId,first.Ticket);
        Assert.NotNull(second);
        Assert.NotEqual(first.MatchId,second!.MatchId);
        directory.Release(first.MatchId);
        Assert.True(directory.TryClaim(second.MatchId,second.Ticket,"noble",out _));
    }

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

    [Fact]
    public void LeavingAnActiveOrUnclaimedTestAllowsImmediateReentry()
    {
        var directory=new TrainingDirectory();
        var first=directory.Create("merchant",8)!;
        Assert.False(directory.Leave(first.MatchId,new string('0',64)));
        Assert.True(directory.TryClaim(first.MatchId,first.Ticket,"merchant",out var session));
        Assert.False(directory.Leave(Guid.NewGuid(),first.Ticket));
        Assert.True(directory.Leave(first.MatchId,first.Ticket));
        Assert.True(session!.Cancelled.IsCancellationRequested);
        var second=directory.Create("noble",6)!;
        // A late close from the old socket must not release the new allocation.
        directory.Release(first.MatchId);
        Assert.True(directory.TryClaim(second.MatchId,second.Ticket,"noble",out _));
        Assert.True(directory.Leave(second.MatchId,second.Ticket));
        var third=directory.Create("artisan",4)!;
        Assert.True(directory.Leave(third.MatchId,third.Ticket));
        Assert.NotNull(directory.Create("pilgrim",8));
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

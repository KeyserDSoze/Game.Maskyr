using Game.Maskyr.MatchHarness;
using Maskyr.Rules;
using System.Text.Json;
using Xunit;

namespace Game.Maskyr.Applications.Tests;
public sealed class SoloTrainingTests
{
    [Fact]
    public void TrainingSessionOnlyExposesHumanFrameAndRejectsReusedTicket()
    {
        var key=new string('a',64);
        var match=Guid.NewGuid();
        var session=new SoloTrainingSession(match,key,"merchant",19,8);
        Assert.False(session.TryClaim(match,new string('b',64)));
        Assert.False(session.TryClaim(Guid.NewGuid(),key));
        Assert.True(session.TryClaim(match,key));
        Assert.False(session.TryClaim(match,key));
        using var frame=JsonDocument.Parse(session.Initial());
        var root=frame.RootElement;
        Assert.Equal(0,root.GetProperty("tick").GetInt32());
        Assert.Equal(151,root.GetProperty("entities").GetArrayLength());
        Assert.Equal(8,root.GetProperty("entities").EnumerateArray().Select(b=>b.GetProperty("appearance").GetInt32())
            .Where(a=>!global::Maskyr.Rules.VerticalAvatarCatalog.IsRoleLook(a)).Distinct().Count());
        Assert.Equal(4,root.GetProperty("entities").EnumerateArray().Single(b=>b.GetProperty("entityId").GetInt32()==root.GetProperty("self").GetProperty("entityId").GetInt32()).GetProperty("appearance").GetInt32());
        Assert.False(root.TryGetProperty("own",out _));
        Assert.Null(session.Result(key));
        Assert.True(session.Offer(new VerticalIntent(1,0,0,false)));
        using var next=JsonDocument.Parse(session.Advance());
        Assert.Equal(1,next.RootElement.GetProperty("self").GetProperty("ack").GetInt32());
        Assert.False(session.Offer(new VerticalIntent(1,0,0,false)));
    }

    [Fact]
    public void SoloMatchCompletesWithFourScoresAndNoProgression()
    {
        var key=new string('a',64);
        var session=new SoloTrainingSession(Guid.NewGuid(),key,"noble",19,6);
        Assert.True(session.TryClaim(session.MatchId,key));
        for(int i=0;i<14400;i++)session.Advance();
        Assert.True(session.Finished);
        var result=session.Result(key);
        Assert.NotNull(result);
        Assert.Equal(4,result!.Scores.Length);
        Assert.Equal(3,result.Scores.Count(s=>s.Bot));
        Assert.Single(result.Scores,s=>!s.Bot);
        Assert.Null(session.Result(new string('b',64)));
        Assert.Equal(result.Scores.Where(s=>s.Score==result.Scores.Max(x=>x.Score)).Select(s=>s.Slot),result.Winners);
    }

    [Fact]
    public void SeededMeasurementsAreRepeatableAndBounded()
    {
        var a=SoloTrainingSession.Measure(19,TrainingDifficulty.Expert,30);
        var b=SoloTrainingSession.Measure(19,TrainingDifficulty.Expert,30);
        Assert.Equal(JsonSerializer.Serialize(a),JsonSerializer.Serialize(b));
        Assert.Equal(900,a.Ticks);
        Assert.Equal("expert",a.Difficulty);
        Assert.Equal(4,a.Scores.Length);
        Assert.Equal(3,a.BotDistanceMetres.Length);
        Assert.All(a.BotDistanceMetres,x=>Assert.True(double.IsFinite(x)&&x>=0));
        Assert.All(a.BotTraversalTicks,x=>Assert.InRange(x,0,a.Ticks));
        Assert.All(a.BotElevatedTicks,x=>Assert.InRange(x,0,a.Ticks));
        Assert.True(a.Finished);
    }
}

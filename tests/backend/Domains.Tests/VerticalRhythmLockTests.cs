using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class VerticalRhythmLockTests
{
    [Fact]
    public void SameSeedProducesTheSameSequenceWithoutAdjacentRepeats()
    {
        var a=new RhythmLockSession(100,42);
        var b=new RhythmLockSession(200,42);
        for(int i=0;i<RhythmLockSession.BeatCount;i++)
        {
            Assert.Equal(a.LaneAt(i),b.LaneAt(i));
            if(i>0)Assert.NotEqual(a.LaneAt(i-1),a.LaneAt(i));
        }
        Assert.Equal(100+RhythmLockSession.LeadTicks,a.DueTick);
    }

    [Fact]
    public void CorrectInputsWithinTheWindowCompleteExactlyOnce()
    {
        var session=new RhythmLockSession(100,7);
        for(int i=0;i<RhythmLockSession.BeatCount;i++)
        {
            int due=session.DueTick;
            var result=session.Press(due+(i%2==0?-RhythmLockSession.WindowTicks:RhythmLockSession.WindowTicks),session.LaneAt(i));
            Assert.Equal(i==RhythmLockSession.BeatCount-1?RhythmLockResult.Completed:RhythmLockResult.Advanced,result);
        }
        Assert.Equal(RhythmLockState.Completed,session.State);
        Assert.Equal(RhythmLockResult.Ignored,session.Press(session.DueTick,RhythmLane.Up));
    }

    [Fact]
    public void WrongLateAndCancelledAttemptsCannotUnlock()
    {
        var wrong=new RhythmLockSession(10,1);
        var other=(RhythmLane)(((int)wrong.LaneAt(0)+1)%4);
        Assert.Equal(RhythmLockResult.Failed,wrong.Press(wrong.DueTick,other));
        Assert.Equal(RhythmLockState.Failed,wrong.State);
        var late=new RhythmLockSession(10,1);
        late.Advance(late.DueTick+RhythmLockSession.WindowTicks+1);
        Assert.Equal(RhythmLockState.Failed,late.State);
        var cancelled=new RhythmLockSession(10,1);
        cancelled.Cancel();
        Assert.Equal(RhythmLockState.Cancelled,cancelled.State);
        Assert.Equal(RhythmLockResult.Ignored,cancelled.Press(cancelled.DueTick,cancelled.LaneAt(0)));
    }

    [Fact]
    public void EarlyInputAndInvalidLanesCannotAdvanceTheSequence()
    {
        var early=new RhythmLockSession(10,1);
        Assert.Equal(RhythmLockResult.Failed,early.Press(early.DueTick-RhythmLockSession.WindowTicks-1,early.LaneAt(0)));
        var invalid=new RhythmLockSession(10,1);
        Assert.Equal(RhythmLockResult.Failed,invalid.Press(invalid.DueTick,(RhythmLane)99));
        Assert.Equal(0,invalid.Index);
    }
}

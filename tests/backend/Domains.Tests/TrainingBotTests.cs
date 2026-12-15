using Maskyr.Rules;
using Xunit;
namespace Game.Maskyr.Domains.Tests;

public sealed class TrainingBotTests
{
    private static VerticalPrivateBody Own(int ack=0,int incoming=0,bool social=false,bool alive=true,int score=0)=>
        new(1,ack,score,incoming,0,2,0,new SpatialPoint(0,-12,0),alive,false,social);
    private static VerticalPublicBody Body(int id,int look,float x,float z,bool visible=true)=>
        new(id,look,new SpatialPoint(x,z,0),0,1,0,visible,TraversalState.Grounded,false,false);

    [Fact]
    public void BotPursuesTheAppearanceNotTheHiddenParticipant()
    {
        var bot=new TrainingBot(19,2);
        var bodies=new[]{Body(1,0,0,-12),Body(4,2,0,-10.5f),Body(5,1,0,-11),Body(6,2,0,-11,false)};
        var command=bot.Decide(0,Own(),bodies);
        Assert.True(command.Valid);
        Assert.Equal(VerticalAction.Strike,command.Action);
        Assert.Equal(4,command.Target);
        Assert.False(command.Run);
        // Same public appearance and physical situation, irrespective of hidden identity.
        var other=new TrainingBot(19,2).Decide(0,Own(),bodies);
        Assert.Equal(command.Target,other.Target);
        Assert.Equal(command.Action,other.Action);
    }

    [Fact]
    public void DeadBotIsNeutralAndSequenceNeverGoesBackwards()
    {
        var bot=new TrainingBot(17,2);
        var bodies=new[]{Body(1,0,0,-12),Body(4,2,0,-10.5f)};
        var cmd=bot.Decide(0,Own(42,alive:false),bodies);
        Assert.Equal(43,cmd.Sequence);
        Assert.Equal(VerticalAction.None,cmd.Action);
        Assert.Equal(0f,cmd.X);Assert.Equal(0f,cmd.Z);
        Assert.True(bot.Decide(1,Own(43),bodies).Sequence>cmd.Sequence);
    }

    [Fact]
    public void IncomingAttackHasReactionDelayAndNoPerfectInstantParry()
    {
        var bot=new TrainingBot(17,2);
        var bodies=new[]{Body(1,0,0,-12)};
        var first=bot.Decide(100,Own(incoming:109),bodies);
        Assert.NotEqual(VerticalAction.Parry,first.Action);
        for(int tick=101;tick<109;tick++)
        {
            var next=bot.Decide(tick,Own(incoming:109),bodies);
            if(next.Action==VerticalAction.Parry)Assert.InRange(tick,103,107);
        }
    }

    [Fact]
    public void FourParticipantSoloArenaAdvancesAndBotsMoveWithoutHumanInput()
    {
        var d=VerticalDistrict.Create();
        var a=new VerticalPracticeArena(d,new SpatialBlockoutWorld(d),"deathmatch",19,
            VerticalStudyRoster.Spawns(),VerticalStudyRoster.Civilians(),movingCrowd:true,
            selectedAppearances:new[]{0,1,2,3},catalogSize:8,soloTraining:true);
        var before=Enumerable.Range(2,3).Select(a.PrivateFor).ToArray();
        Assert.False(a.Submit(2,new VerticalIntent(1,1,0,true)));
        Assert.True(a.Submit(1,new VerticalIntent(1,0,0,false)));
        for(int t=0;t<600;t++)a.Step();
        Assert.Equal(600,a.Tick);
        Assert.All(Enumerable.Range(2,3),s=>Assert.True(a.PrivateFor(s).Ack>0));
        Assert.Contains(Enumerable.Range(2,3),s=>a.PrivateFor(s).Position.Distance(before[s-2].Position)>1f);
        Assert.Equal(28,a.PublicSnapshot().Length);
    }

    [Fact]
    public void PublicAttackEvidenceOutweighsACloserIdenticalCivilian()
    {
        var bot=new TrainingBot(19,2);
        var bodies=new[]{Body(1,0,0,-12),Body(4,2,0,-10.8f),
            new VerticalPublicBody(5,2,new SpatialPoint(.2f,-10.2f,0),0,-1,0,true,TraversalState.Grounded,true,false)};
        var command=bot.Decide(0,Own(),bodies);
        Assert.Equal(VerticalAction.Strike,command.Action);
        Assert.Equal(5,command.Target);
    }

    [Fact]
    public void OwnPenaltyTriggersMemoryInsteadOfRepeatedlyAttackingSameDouble()
    {
        var bot=new TrainingBot(19,2);
        var bodies=new[]{Body(1,0,0,-12),Body(4,2,0,-10.8f),Body(5,2,.2f,-10.2f)};
        Assert.Equal(4,bot.Decide(0,Own(),bodies).Target);
        var recovery=bot.Decide(10,Own(1,score:-100),bodies);
        Assert.NotEqual(VerticalAction.Strike,recovery.Action);
        var second=bot.Decide(150,Own(2,score:-100),bodies);
        Assert.Equal(VerticalAction.Strike,second.Action);
        Assert.Equal(5,second.Target);
    }
}

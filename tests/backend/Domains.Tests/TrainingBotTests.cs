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
            if(next.Action==VerticalAction.Parry)Assert.InRange(tick,106,107);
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

    [Theory]
    [InlineData("beginner", TrainingDifficulty.Beginner)]
    [InlineData("standard", TrainingDifficulty.Standard)]
    [InlineData("expert", TrainingDifficulty.Expert)]
    public void DifficultyIdsAreExplicitAndRoundTrip(string id,TrainingDifficulty level)
    {
        Assert.True(TrainingBotPolicy.TryParse(id,out var parsed));
        Assert.Equal(level,parsed);
        Assert.Equal(id,TrainingBotPolicy.Id(level));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Expert")]
    [InlineData("4")]
    [InlineData("impossible")]
    public void UnknownDifficultyIsRejected(string id)
        =>Assert.False(TrainingBotPolicy.TryParse(id,out _));

    [Fact]
    public void DifficultyChangesReactionsWithoutInstantOrPerfectParries()
    {
        int Count(TrainingDifficulty difficulty,int min,int max)
        {
            int count=0;
            for(int seed=0;seed<256;seed++)
            {
                var bot=new TrainingBot(seed,2,difficulty);
                var bodies=new[]{Body(1,0,0,-12)};
                for(int tick=100;tick<109;tick++)
                {
                    if(bot.Decide(tick,Own(incoming:109),bodies).Action!=VerticalAction.Parry)continue;
                    Assert.InRange(tick,100+min,100+max);
                    count++;
                }
            }
            return count;
        }
        // Nobody answers faster than a person, and even the best misses often.
        int beginner=Count(TrainingDifficulty.Beginner,7,7);
        int standard=Count(TrainingDifficulty.Standard,6,7);
        int expert=Count(TrainingDifficulty.Expert,5,7);
        Assert.InRange(beginner,15,60);
        Assert.InRange(standard,55,100);
        Assert.InRange(expert,105,155);
    }

    [Fact]
    public void DefaultStandardKeepsSameDeterministicDecisions()
    {
        var implicitBot=new TrainingBot(19,2);
        var explicitBot=new TrainingBot(19,2,TrainingDifficulty.Standard);
        var bodies=new[]{Body(1,0,0,-12),Body(4,2,0,-10.8f)};
        for(int tick=0;tick<300;tick++)
        {
            var a=implicitBot.Decide(tick,Own(tick),bodies);
            var b=explicitBot.Decide(tick,Own(tick),bodies);
            Assert.Equal((a.Action,a.Target,a.X,a.Z,a.Run),(b.Action,b.Target,b.X,b.Z,b.Run));
        }
    }

    [Fact]
    public void ExpertExploresOnlyKnownPublicLinksAtTheirEntryAndDoesNotSpamFailure()
    {
        var d=VerticalDistrict.Create();
        var climb=d.Links.Single(l=>l.Id==103);
        var position=climb.Entry;
        var body=new VerticalPublicBody(1,0,position,0,1,0,true,TraversalState.Grounded,false,false);
        var own=new VerticalPrivateBody(1,0,0,0,0,2,0,position,true,false);
        var expert=new TrainingBot(19,2,TrainingDifficulty.Expert,d.Links);
        var first=expert.Decide(0,own,new[]{body});
        Assert.True(first.Valid);
        Assert.Equal(VerticalAction.Traverse,first.Action);
        Assert.Equal(climb.Id,first.Link);
        Assert.NotEqual(VerticalAction.Traverse,expert.Decide(1,own,new[]{body}).Action);
        Assert.NotEqual(VerticalAction.Traverse,expert.Decide(300,own,new[]{body}).Action); // no repeated roof loops
        Assert.Equal(VerticalAction.Traverse,expert.Decide(1801,own,new[]{body}).Action);
        Assert.NotEqual(VerticalAction.Traverse,new TrainingBot(19,2,TrainingDifficulty.Standard,d.Links).Decide(0,own,new[]{body}).Action);
        Assert.NotEqual(VerticalAction.Traverse,new TrainingBot(19,2,TrainingDifficulty.Expert).Decide(0,own,new[]{body}).Action);
    }

    [Fact]
    public void ExpertApproachesAnchorWithoutTeleportAndPrefersDescentWhenElevated()
    {
        var d=VerticalDistrict.Create();
        var climb=d.Links.Single(l=>l.Id==103);
        var start=new SpatialPoint(climb.Entry.X+1,climb.Entry.Z,climb.Entry.Height);
        VerticalPrivateBody Private(SpatialPoint pos)=>new(1,0,0,0,0,2,0,pos,true,false);
        VerticalPublicBody Public(SpatialPoint pos)=>new(1,0,pos,0,1,0,true,TraversalState.Grounded,false,false);
        var command=new TrainingBot(19,2,TrainingDifficulty.Expert,d.Links).Decide(0,Private(start),new[]{Public(start)});
        Assert.True(command.Valid);
        Assert.Equal(VerticalAction.None,command.Action);
        Assert.True(command.X<0);
        Assert.False(command.Run);
        var roof=climb.Exit;
        var down=new TrainingBot(19,2,TrainingDifficulty.Expert,d.Links).Decide(0,Private(roof),new[]{Public(roof)});
        Assert.True(down.Valid);
        Assert.Equal(VerticalAction.Traverse,down.Action);
        Assert.Equal(104,down.Link);
    }

    [Fact]
    public void IncomingWindupTakesPrecedenceOverExpertTraversal()
    {
        var d=VerticalDistrict.Create();var pos=d.Links.Single(l=>l.Id==103).Entry;
        var expert=new TrainingBot(19,2,TrainingDifficulty.Expert,d.Links);
        var own=new VerticalPrivateBody(1,0,0,9,0,2,0,pos,true,false);
        var body=new VerticalPublicBody(1,0,pos,0,1,0,true,TraversalState.Grounded,false,false);
        Assert.Equal(VerticalAction.None,expert.Decide(0,own,new[]{body}).Action);
    }

    [Theory]
    [InlineData(TrainingDifficulty.Beginner,24)]
    [InlineData(TrainingDifficulty.Standard,15)]
    [InlineData(TrainingDifficulty.Expert,9)]
    public void AfterAParryTheBotTakesAMomentBeforeStriking(TrainingDifficulty difficulty,int moment)
    {
        var bodies=new[]{Body(1,0,0,-12),Body(4,2,0,-10.8f)};
        int parried=0;
        for(int seed=0;seed<64;seed++)
        {
            var bot=new TrainingBot(seed,2,difficulty);
            int at=-1;
            for(int tick=100;tick<109&&at<0;tick++)
                if(bot.Decide(tick,Own(incoming:109),bodies).Action==VerticalAction.Parry)at=tick;
            if(at<0)continue;
            parried++;
            for(int tick=at+1;tick<at+moment;tick++)
                Assert.NotEqual(VerticalAction.Strike,bot.Decide(tick,Own(),bodies).Action);
        }
        Assert.True(parried>0);
    }
}

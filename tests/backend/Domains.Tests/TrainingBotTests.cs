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
        var earlier=new[]{bodies[0],Running(4,2,0,-6),bodies[2],bodies[3]};
        bot.Decide(0,Own(),earlier);
        var command=bot.Decide(30,Own(1),bodies);
        Assert.True(command.Valid);
        Assert.Equal(VerticalAction.Strike,command.Action);
        Assert.Equal(4,command.Target);
        Assert.False(command.Run);
        // Same public appearance and physical situation, irrespective of hidden identity.
        var twin=new TrainingBot(19,2);twin.Decide(0,Own(),earlier);
        var other=twin.Decide(30,Own(1),bodies);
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
        bot.Decide(0,Own(),new[]{bodies[0],Running(4,2,0,-6),Running(5,2,.2f,-5)});
        Assert.Equal(4,bot.Decide(30,Own(1),bodies).Target);
        var recovery=bot.Decide(40,Own(2,score:-100),bodies);
        Assert.NotEqual(VerticalAction.Strike,recovery.Action);
        var second=bot.Decide(180,Own(3,score:-100),bodies);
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

    private static VerticalPublicBody Running(int id,int look,float x,float z)=>
        new(id,look,new SpatialPoint(x,z,0),0,1,5,true,TraversalState.Grounded,false,false);

    [Theory]
    [InlineData(TrainingDifficulty.Beginner,20,60)]
    [InlineData(TrainingDifficulty.Standard,8,36)]
    [InlineData(TrainingDifficulty.Expert,1,18)]
    public void SomeoneWhoBehavesLikeATownspersonIsOnlyRarelyGuessedAt(TrainingDifficulty difficulty,int least,int most)
    {
        var bodies=new[]{Body(1,0,0,-12),Body(4,2,0,-10.8f)};
        int struck=0;
        for(int seed=0;seed<200;seed++)
        {
            var bot=new TrainingBot(seed,2,difficulty);
            // One guess per person, however long the bot keeps looking.
            for(int tick=0;tick<300;tick++)
                if(bot.Decide(tick,Own(tick),bodies).Action==VerticalAction.Strike){struck++;break;}
        }
        Assert.InRange(struck,least,most);
    }

    [Theory]
    [InlineData(TrainingDifficulty.Beginner)]
    [InlineData(TrainingDifficulty.Standard)]
    [InlineData(TrainingDifficulty.Expert)]
    public void SomeoneSeenRunningIsRememberedAndStruck(TrainingDifficulty difficulty)
    {
        for(int seed=0;seed<32;seed++)
        {
            var bot=new TrainingBot(seed,2,difficulty);
            bot.Decide(0,Own(),new[]{Body(1,0,0,-12),Running(4,2,0,-6)});
            var command=bot.Decide(60,Own(1),new[]{Body(1,0,0,-12),Body(4,2,0,-10.8f)});
            Assert.Equal((VerticalAction.Strike,4),(command.Action,command.Target));
        }
    }

    [Theory]
    [InlineData(TrainingDifficulty.Beginner,1800)]
    [InlineData(TrainingDifficulty.Standard,1350)]
    [InlineData(TrainingDifficulty.Expert,900)]
    public void StandingAloneForLongerThanTownsfolkDoDrawsAttention(TrainingDifficulty difficulty,int patience)
    {
        var alone=new[]{Body(1,0,0,-12),Body(4,2,0,-10.8f)};
        var company=new[]{Body(1,0,0,-12),Body(4,2,0,-10.8f),Body(5,1,1,-10.4f)};
        int late=0;
        for(int seed=0;seed<32;seed++)
        {
            int Strikes(VerticalPublicBody[] bodies,TrainingBot bot)
            {
                int count=0;
                for(int tick=0;tick<=patience+60;tick++)
                {
                    var command=bot.Decide(tick,Own(tick),bodies);
                    if(command.Action==VerticalAction.Strike&&command.Target==4&&tick>=patience)count++;
                }
                return count;
            }
            Assert.True(Strikes(alone,new TrainingBot(seed,2,difficulty))>0);
            late+=Strikes(company,new TrainingBot(seed,2,difficulty));
        }
        Assert.Equal(0,late);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LosingSightOrAPasserByDoesNotMakeSomeoneLessStill(bool passerBy)
    {
        var walker=new VerticalPublicBody(5,1,new SpatialPoint(.5f,-1,0),0,1,2.2f,true,TraversalState.Grounded,false,false);
        for(int seed=0;seed<16;seed++)
        {
            var bot=new TrainingBot(seed,2,TrainingDifficulty.Standard);
            // Seen standing far off, lost for a long while or passed by, then found in the same place.
            var far=new[]{Body(1,0,0,-12),Body(4,2,0,-1)};
            bot.Decide(1,Own(),far);
            bot.Decide(500,Own(1),far);
            if(passerBy)bot.Decide(750,Own(2),new[]{far[0],far[1],walker});
            bot.Decide(1000,Own(3),far);
            int struck=0;
            for(int tick=1500;tick<1800;tick++)
                if(bot.Decide(tick,Own(tick),new[]{Body(1,0,0,-2.2f),Body(4,2,0,-1)}).Action==VerticalAction.Strike)struck++;
            Assert.True(struck>0);
        }
    }

    // Townsfolk use stairs and doors all day (#290); walls and roofs are another matter.
    [Theory]
    [InlineData(.07f,.045f,false)]
    [InlineData(.07f,0f,false)]
    [InlineData(0f,.08f,true)]
    [InlineData(.02f,-.15f,true)]
    public void OnlyAWallOrADropIsRememberedNotStairsOrDoors(float along,float rise,bool telling)
    {
        var near=new[]{Body(1,0,0,-12),Body(4,2,0,-10.8f)};
        int struck=0;
        for(int seed=0;seed<64;seed++)
        {
            var bot=new TrainingBot(seed,2,TrainingDifficulty.Standard);
            for(int tick=0;tick<2;tick++)
                bot.Decide(tick,Own(tick),new[]{near[0],new VerticalPublicBody(4,2,new SpatialPoint(0,-6+tick*along,2+tick*rise),
                    0,1,2.2f,true,TraversalState.Traversing,false,false)});
            if(bot.Decide(60,Own(2),near).Action==VerticalAction.Strike)struck++;
        }
        if(telling)Assert.Equal(64,struck);
        else Assert.InRange(struck,0,16);
    }

    [Fact]
    public void BotStopsAtItsPostsLikeATownspersonBeforeWalkingOn()
    {
        var route=new[]{new SpatialPoint(0,-12,0),new SpatialPoint(10,-12,0),new SpatialPoint(10,12,0)};
        var bot=new TrainingBot(19,2,TrainingDifficulty.Standard,null,route);
        var bodies=new[]{Body(1,0,0,-12)};
        int still=0,tick=0;
        for(;tick<400;tick++)
        {
            var command=bot.Decide(tick,Own(tick),bodies);
            if(command.X!=0||command.Z!=0)break;
            if(command.Action==VerticalAction.None)still++;
        }
        Assert.InRange(still,60,180);
        Assert.InRange(tick,60,200);
    }
}

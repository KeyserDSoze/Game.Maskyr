using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class ContractModeTests
{
    private static readonly int[] Roster=[1,2,3,4];
    private static MatchSession Match(int seed=19)=>new(PracticeModeCatalog.Create(PracticeModeCatalog.Contract),Roster,600000,seed);
    private static void OneTargetOneHunter(MatchSession match)
    {
        Assert.All(Roster,slot=>Assert.NotEqual(slot,match.TargetOf(slot)));
        Assert.Equal(Roster,Roster.Select(match.TargetOf).Order());
    }
    private static long Later(MatchSession match){match.AdvanceTo(match.NowMs+4000);return match.NowMs;}

    [Fact]
    public void KillingTheTargetScoresAndNamesSomebodyElse()
    {
        var match=Match();
        int target=match.TargetOf(1);
        Assert.Equal(StrikeResult.Hit,match.Strike(1,target,true,false));
        Assert.Equal(100,match.ScoreOf(1));
        Assert.NotEqual(target,match.TargetOf(1));
        OneTargetOneHunter(match);
    }

    [Fact]
    public void StrikingACitizenCostsPointsAndChangesTheTarget()
    {
        var match=Match();
        int target=match.TargetOf(1);
        Assert.Equal(StrikeResult.Civilian,match.Strike(1,0,true,false));
        Assert.Equal(-100,match.ScoreOf(1));
        Assert.NotEqual(target,match.TargetOf(1));
        OneTargetOneHunter(match);
    }

    [Fact]
    public void StrikingAnotherPlayerIsAMistakeThatSparesThem()
    {
        var match=Match();
        int target=match.TargetOf(1),other=Roster.First(s=>s!=1&&s!=target);
        Assert.Equal(StrikeResult.WrongTarget,match.Strike(1,other,true,false));
        Assert.Equal(-50,match.ScoreOf(1));
        Assert.True(match.IsAlive(other));
        Assert.NotEqual(target,match.TargetOf(1));
        OneTargetOneHunter(match);
    }

    [Fact]
    public void OnlyThePursuerCanKill()
    {
        var match=Match();
        foreach(int slot in Roster)
            Assert.Single(Roster,hunter=>match.IsOpponent(hunter,slot));
    }

    [Fact]
    public void AChangeTouchesOneOtherHunterAtMost()
    {
        for(int seed=1;seed<=40;seed++)
        {
            var match=Match(seed);var random=new Random(seed);
            for(int i=0;i<60;i++)
            {
                Later(match);
                int actor=Roster[random.Next(4)];
                if(!match.IsAlive(actor))continue;
                var before=Roster.Select(match.TargetOf).ToArray();
                var result=match.Strike(actor,random.Next(3)==0?match.TargetOf(actor):0,true,false);
                if(result==StrikeResult.Rejected)continue;
                OneTargetOneHunter(match);
                Assert.NotEqual(before[actor-1],match.TargetOf(actor));
                Assert.InRange(Roster.Count(s=>s!=actor&&match.TargetOf(s)!=before[s-1]),0,1);
            }
        }
    }

    [Fact]
    public void TheWorkerStartCarriesTheContractMode()=>
        Assert.Equal(PracticeModeCatalog.Contract,
            SceneBridgeCodec.DecodeStart(SceneBridgeCodec.EncodeStart(1,0,60,PracticeModeCatalog.Contract)).Mode);

    [Fact]
    public void CpuOpponentsAndThePlayerCanBeSetUpInAContractMatch()
    {
        var d=VerticalDistrict.CreateV3();
        var arena=new VerticalPracticeArena(d,new SpatialBlockoutWorld(d),PracticeModeCatalog.Contract,19,d.Roster.Spawns,
            d.Roster.Civilians,seconds:60,movingCrowd:true,selectedAppearances:new[]{0,1,2,3},catalogSize:8,soloTraining:true);
        for(int i=0;i<150;i++)arena.Step();
        Assert.All(Roster,slot=>Assert.InRange(arena.PrivateFor(slot).TargetAppearance,0,7));
    }
}

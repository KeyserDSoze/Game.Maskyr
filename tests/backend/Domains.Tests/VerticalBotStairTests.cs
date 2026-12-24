using System.Reflection;
using Maskyr.Rules;
using Xunit;
namespace Game.Maskyr.Domains.Tests;

// A flight only moves under movement input, which a waiting CPU opponent does not send (#292).
public sealed class VerticalBotStairTests
{
    private static readonly VerticalDistrict District=VerticalDistrict.CreateV3();

    private static VerticalPracticeArena Arena(SpatialSpawn[] spawns,int seed)=>new(District,new SpatialBlockoutWorld(District),
        PracticeModeCatalog.Deathmatch,seed,spawns,District.Roster.Civilians,movingCrowd:true,catalogSize:8,appearanceLimit:8,
        selectedAppearances:new[]{0,1,2,3},soloTraining:true);

    [Fact]
    public void AComputerOpponentOnAFlightReachesItsEnd()
    {
        var flight=District.Links.First(l=>l.IsStair&&l.From==1&&l.Exit.Height>l.Entry.Height);
        var spawns=District.Roster.Spawns.ToArray();
        spawns[1]=new SpatialSpawn(2,flight.Entry);
        var arena=Arena(spawns,19);
        var players=(System.Collections.IDictionary)typeof(VerticalPracticeArena)
            .GetField("players",BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(arena)!;
        var motion=(TraversalBody)players[2]!.GetType().GetField("Motion")!.GetValue(players[2])!;
        Assert.True(motion.TryStart(flight.Id));
        for(int i=0;i<30*15&&motion.State==TraversalState.Traversing;i++)arena.Step();
        Assert.Equal((TraversalState.Grounded,flight.To),(motion.State,motion.SurfaceId));
    }

    [Theory]
    [InlineData(19)]
    [InlineData(7)]
    public void NoComputerOpponentSpendsTheMatchOnOneCrossing(int seed)
    {
        var arena=Arena(District.Roster.Spawns,seed);
        var ids=new[]{2,3,4}.Select(s=>arena.PrivateFor(s).EntityId).ToArray();
        var run=ids.ToDictionary(i=>i,_=>0);
        for(int tick=0;tick<8*60*30;tick++)
        {
            arena.Step();
            foreach(var b in arena.PublicSnapshot().Where(b=>run.ContainsKey(b.EntityId)))
            {
                run[b.EntityId]=b.Visible&&b.Motion==TraversalState.Traversing?run[b.EntityId]+1:0;
                Assert.True(run[b.EntityId]<=30*20,$"opponent {b.EntityId} crossing for 20 s at {b.Position.X:0.0},{b.Position.Z:0.0}, second {tick/30}");
            }
        }
    }
}

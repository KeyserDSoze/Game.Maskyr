using System.Diagnostics;
using Maskyr.Rules;
using Xunit;
using Xunit.Abstractions;

namespace Game.Maskyr.Domains.Tests;
public sealed class VerticalPiazzaLifeTests
{
    private static readonly VerticalDistrict District=VerticalDistrict.CreatePiazza();
    private readonly ITestOutputHelper output;
    public VerticalPiazzaLifeTests(ITestOutputHelper output)=>this.output=output;

    private static VerticalPracticeArena Arena(int seed,bool training=false)=>new(District,new SpatialBlockoutWorld(District),
        PracticeModeCatalog.Deathmatch,seed,District.Seats(seed),District.Roster.Civilians,movingCrowd:true,catalogSize:8,
        selectedAppearances:new[]{0,1,2,3},soloTraining:training);
    // Which body is which townsperson, by where they start.
    private static int[] Ids(VerticalPracticeArena arena)
    {
        var bodies=arena.PublicSnapshot();
        return District.Roster.Civilians.Select(p=>bodies.Single(b=>b.Position.Distance(p)<.01f&&Math.Abs(b.Position.Height-p.Height)<.01f).EntityId).ToArray();
    }
    [Fact]
    public void FourOfTheEightStartingPlacesAreUsedAndTheyRotate()
    {
        var first=District.Seats(0);var second=District.Seats(1);
        Assert.Equal(new[]{1,2,3,4},first.Select(s=>s.Slot));
        foreach(var seats in new[]{first,second})
            foreach(var a in seats)foreach(var b in seats.Where(s=>s.Slot>a.Slot))Assert.True(a.Position.Distance(b.Position)>=40);
        Assert.NotEqual(first[0].Position,second[0].Position);
    }
    [Fact]
    public void TheTownsfolkGoAboutTheirDayAndUseTheStairs()
    {
        var arena=Arena(5);var ids=Ids(arena);
        var rounds=District.Roster.Rounds.ToDictionary(r=>r.Ordinal);
        var visited=new Dictionary<int,int>();var floors=new HashSet<int>();
        var far=new float[147];
        var watch=Stopwatch.StartNew();
        const int ticks=30*120;
        for(int tick=0;tick<ticks;tick++)
        {
            arena.Step();
            if(tick%15!=14)continue;
            var now=arena.PublicSnapshot().ToDictionary(b=>b.EntityId);
            for(int i=0;i<147;i++)
            {
                var p=now[ids[i]].Position;var start=District.Roster.Civilians[i];
                far[i]=Math.Max(far[i],p.Distance(start));
                if(Math.Abs(p.Height-start.Height)>3)floors.Add(i);
                if(!rounds.TryGetValue(i,out var day))continue;
                for(int s=0;s<day.Stops.Length;s++)
                    if(p.Distance(day.Stops[s])<.3f&&Math.Abs(p.Height-day.Stops[s].Height)<.05f)
                        visited[i]=visited.GetValueOrDefault(i)|1<<s;
            }
        }
        var per=watch.Elapsed.TotalMilliseconds/ticks;
        int moved=rounds.Keys.Count(i=>far[i]>2);
        int rounded=rounds.Keys.Count(i=>System.Numerics.BitOperations.PopCount((uint)visited.GetValueOrDefault(i))>=2);
        var stuck=rounds.Keys.Where(i=>far[i]<=2).Select(i=>$"{i} at {District.Roster.Civilians[i].X},{District.Roster.Civilians[i].Z},{District.Roster.Civilians[i].Height}");
        output.WriteLine($"rounds {rounds.Count} moved {moved} reached-two-stops {rounded} changed-floor {floors.Count} tick {per:0.00} ms stuck: {string.Join("; ",stuck)}");
        Assert.True(moved>=rounds.Count*9/10,$"moved {moved} of {rounds.Count}");
        Assert.True(rounded>=rounds.Count*7/10,$"two stops {rounded} of {rounds.Count}");
        Assert.True(floors.Count>=8,$"changed floor {floors.Count}");
        Assert.True(per<10,$"tick {per} ms");
    }
    [Fact]
    public void ComputerOpponentsRoamTheQuarter()
    {
        var arena=Arena(9,true);
        var start=Enumerable.Range(2,3).ToDictionary(s=>s,s=>arena.PrivateFor(s).Position);
        var far=new Dictionary<int,float>();
        for(int tick=0;tick<30*120;tick++)
        {
            arena.Step();
            if(tick%15==0)foreach(var s in start.Keys)far[s]=Math.Max(far.GetValueOrDefault(s),arena.PrivateFor(s).Position.Distance(start[s]));
        }
        output.WriteLine(string.Join(" ",far.Select(f=>$"{f.Key}:{f.Value:0}")));
        Assert.All(far.Values,d=>Assert.True(d>25,"a computer opponent only got "+d));
    }
}

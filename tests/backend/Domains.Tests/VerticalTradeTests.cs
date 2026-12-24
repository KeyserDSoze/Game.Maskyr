using Maskyr.Rules;
using Xunit;
namespace Game.Maskyr.Domains.Tests;

// Everyone who walks the city has a trade that takes them somewhere (#287).
public sealed class VerticalTradeTests
{
    private static readonly VerticalDistrict District=VerticalDistrict.CreateV3();
    private const int Minutes=8;
    private static readonly Lazy<Walk> Day=new(()=>Walk.Record(District,11));

    [Fact]
    public void EveryoneWhoWalksHasATradeAndNobodyElseDoes()
    {
        var r=District.Roster;
        var trades=r.Trades.ToDictionary(t=>t.Ordinal,t=>t.Trade);
        var roles=r.RoleLooks.Select(l=>l.Ordinal).ToHashSet();
        var household=r.Rounds.Select(o=>o.Ordinal).ToHashSet();
        var keepers=r.Keepers.Select(k=>k.Ordinal).ToHashSet();
        for(int ordinal=0;ordinal<r.Civilians.Length;ordinal++)
            Assert.Equal(!roles.Contains(ordinal)&&!household.Contains(ordinal)&&!keepers.Contains(ordinal),trades.ContainsKey(ordinal));
        Assert.DoesNotContain(VerticalTrade.None,trades.Values);
        foreach(var trade in Enum.GetValues<VerticalTrade>().Where(t=>t!=VerticalTrade.None))
            Assert.True(trades.Values.Count(t=>t==trade)>=2,$"{trade}");
        Assert.True(trades.Count>=24,$"only {trades.Count} people walk the city");
        // The preacher's audience walks away and others take its place.
        for(int listener=2;listener<=4;listener++)
        {
            Assert.Equal(VerticalTrade.Devout,trades[listener]);
            Assert.DoesNotContain(r.SceneMembers,m=>m.Ordinal==listener);
        }
        // Players stay inside what one client can draw.
        Assert.InRange(r.Civilians.Length+4,50,64);
    }

    [Fact]
    public void TheFountainCanBeUsedFromEverySide()
    {
        var fountain=District.Props.Single(p=>p.Kind=="fountain");
        var sides=District.Activities.Where(a=>a.Surface==1&&
            a.Stand.Distance(new SpatialPoint(fountain.X,fountain.Z,0))<fountain.SizeX/2+.6f).ToArray();
        Assert.Equal(4,sides.Select(a=>(a.FaceX,a.FaceZ)).Distinct().Count());
        Assert.All(sides,a=>Assert.Equal(VerticalActivity.Drink,a.Kind));
    }

    [Fact]
    public void MostWalkersCrossTheCity()
    {
        var day=Day.Value;
        var walkers=District.Roster.Trades.Select(t=>t.Ordinal).ToArray();
        int far=walkers.Count(o=>day.Spread(o)>=20);
        Assert.True(far>=walkers.Length*3/4,$"{far} of {walkers.Length} crossed the city");
    }

    [Theory]
    [InlineData(VerticalTrade.WaterCarrier,"fountain")]
    [InlineData(VerticalTrade.Porter,"wagon")]
    [InlineData(VerticalTrade.Shopper,"stall")]
    [InlineData(VerticalTrade.Devout,"pulpit")]
    [InlineData(VerticalTrade.Messenger,"palace")]
    public void ATradeTakesPeopleToItsPlaces(VerticalTrade trade,string place)
    {
        var day=Day.Value;
        var people=District.Roster.Trades.Where(t=>t.Trade==trade).Select(t=>t.Ordinal).ToArray();
        int there=people.Count(o=>day.Stayed(o,p=>Near(place,p),45));
        Assert.True(there>=Math.Max(2,people.Length*2/3),$"{there} of {people.Length} {trade} reached the {place}");
    }

    private static bool Near(string place,SpatialPoint p)
    {
        if(Math.Abs(p.Height)>.2f)return false;
        bool By(float x,float z,float range)=>p.Distance(new SpatialPoint(x,z,0))<=range;
        if(place=="pulpit")return By(-5.6f,-10.6f,2.6f);
        if(place=="palace")return By(-9,17.4f,1.2f)||By(9,17.4f,1.2f);
        return District.Props.Where(o=>o.Kind==place).Any(o=>
            Math.Abs(p.X-o.X)<=o.SizeX/2+.9f&&Math.Abs(p.Z-o.Z)<=o.SizeZ/2+.9f);
    }

    private sealed class Walk
    {
        private readonly Dictionary<int,List<SpatialPoint>> paths=new();
        public static Walk Record(VerticalDistrict d,int seed)
        {
            var arena=new VerticalPracticeArena(d,new SpatialBlockoutWorld(d),PracticeModeCatalog.Deathmatch,seed,d.Roster.Spawns,
                d.Roster.Civilians,movingCrowd:true,catalogSize:8,appearanceLimit:8,selectedAppearances:new[]{0,1,2,3});
            var ids=d.Roster.Trades.ToDictionary(t=>t.Ordinal,
                t=>arena.PublicSnapshot().Single(b=>b.Position.Distance(d.Roster.Civilians[t.Ordinal])<.01f).EntityId);
            var walk=new Walk();
            foreach(int ordinal in ids.Keys)walk.paths.Add(ordinal,new List<SpatialPoint>());
            for(int tick=0;tick<Minutes*60*30;tick++)
            {
                arena.Step();
                var now=arena.PublicSnapshot().ToDictionary(b=>b.EntityId,b=>b.Position);
                foreach(var pair in ids)walk.paths[pair.Key].Add(now[pair.Value]);
            }
            return walk;
        }
        // The widest distance between two places someone has been.
        public float Spread(int ordinal)
        {
            var seen=paths[ordinal].Where((_,i)=>i%90==0).ToArray();
            return seen.Max(a=>seen.Max(a.Distance));
        }
        public bool Stayed(int ordinal,Func<SpatialPoint,bool> where,int ticks)
        {
            // The first minute is left out: people start wherever the roster put them.
            var path=paths[ordinal];int run=0;
            for(int i=60*30;i<path.Count;i++)
            {
                run=where(path[i])&&path[i].Distance(path[i-1])<.005f?run+1:0;
                if(run>=ticks)return true;
            }
            return false;
        }
    }
}

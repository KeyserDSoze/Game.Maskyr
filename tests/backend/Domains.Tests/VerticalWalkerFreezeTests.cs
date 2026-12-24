using Maskyr.Rules;
using Xunit;
namespace Game.Maskyr.Domains.Tests;

// A townsperson who stands like a statue for minutes is noticed at once (#291).
public sealed class VerticalWalkerFreezeTests
{
    [Theory]
    [InlineData(11)]
    [InlineData(47)]
    [InlineData(101)]
    public void NobodyWhoWalksTheCityFreezesInPlace(int seed)
    {
        var d=VerticalDistrict.CreateV3();
        var arena=new VerticalPracticeArena(d,new SpatialBlockoutWorld(d),PracticeModeCatalog.Deathmatch,seed,d.Roster.Spawns,
            d.Roster.Civilians,movingCrowd:true,catalogSize:8,appearanceLimit:8,selectedAppearances:new[]{0,1,2,3});
        var ids=new[]{5,6,7,8,9,10,13,14,15,16,17,18}.Concat(Enumerable.Range(41,d.Roster.Civilians.Length-41))
            .ToDictionary(o=>o,o=>arena.PublicSnapshot().Single(b=>b.Position.Distance(d.Roster.Civilians[o])<.01f).EntityId);
        var anchor=ids.Keys.ToDictionary(o=>o,o=>d.Roster.Civilians[o]);
        var since=ids.Keys.ToDictionary(o=>o,_=>0);
        var longest=ids.Keys.ToDictionary(o=>o,_=>0);
        for(int tick=1;tick<=8*60*30;tick++)
        {
            arena.Step();
            var now=arena.PublicSnapshot().ToDictionary(b=>b.EntityId,b=>b.Position);
            foreach(var (ordinal,id) in ids)
            {
                if(now[id].Distance(anchor[ordinal])>.6f){anchor[ordinal]=now[id];since[ordinal]=tick;}
                longest[ordinal]=Math.Max(longest[ordinal],tick-since[ordinal]);
            }
        }
        // A drink or a chat takes a while; nothing in the city takes a whole minute.
        var frozen=longest.Where(p=>p.Value>60*30).Select(p=>$"{p.Key}: {p.Value/30} s").ToArray();
        Assert.True(frozen.Length==0,$"seed {seed} stood still: {string.Join(", ",frozen)}");
    }
}

using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class VerticalRoofRunTests
{
    private static bool Wall(TraversalLink l)=>l.Kind==TraversalKind.Climb&&!l.IsStair&&l.WindowId==0&&!l.WindowExit&&
        l.Outward!=(0f,0f)&&l.Exit.Height-l.Entry.Height>=1.3f;
    // The highest point the holds above this one lead to on the same face of the building.
    private static float Top(VerticalDistrict d,TraversalLink first)
    {
        var seen=new HashSet<int>{first.To};var queue=new Queue<int>(seen);float top=first.Exit.Height;
        while(queue.Count>0)
        {
            int surface=queue.Dequeue();
            foreach(var l in d.Links.Where(l=>l.From==surface&&Wall(l)&&l.Outward==first.Outward))
                if(seen.Add(l.To)){queue.Enqueue(l.To);top=Math.Max(top,l.Exit.Height);}
        }
        return top;
    }
    private static SpatialPoint Before(TraversalLink l,float away,float aside=0)=>
        new(l.Entry.X+l.Outward.X*away-l.Outward.Z*aside,l.Entry.Z+l.Outward.Z*away+l.Outward.X*aside,l.Entry.Height);
    private static VerticalPracticeArena Arena(VerticalDistrict d,SpatialPoint start,int surface=1)
    {
        var spawns=new[]{new SpatialSpawn(1,start,surface),d.Roster.Spawns[1],d.Roster.Spawns[2],d.Roster.Spawns[3]};
        return new VerticalPracticeArena(d,new SpatialBlockoutWorld(d),PracticeModeCatalog.Deathmatch,3,spawns,Array.Empty<SpatialPoint>());
    }
    private static float Highest(VerticalPracticeArena arena,float x,float z,bool run,int ticks)
    {
        float best=0;
        for(int tick=1;tick<=ticks;tick++)
        {
            arena.Submit(1,new VerticalIntent(tick,x,z,run));
            arena.Step();
            var me=arena.PublicSnapshot().Single(b=>b.EntityId==arena.PrivateFor(1).EntityId);
            if(me.Motion==TraversalState.Grounded)best=Math.Max(best,me.Position.Height);
        }
        return best;
    }

    [Fact]
    public void HoldingRunClimbsFromTheStreetToTheTop()
    {
        var d=VerticalDistrict.CreateV3();
        var streets=d.Links.Where(l=>l.From==1&&Wall(l)&&Top(d,l)>l.Exit.Height&&d.ClearForBody(Before(l,1.3f),l.Entry)).ToArray();
        Assert.True(streets.Length>=40,$"only {streets.Length} facades");
        var failed=new List<string>();
        foreach(var l in streets)
        {
            float best=Highest(Arena(d,Before(l,1.3f)),-l.Outward.X,-l.Outward.Z,true,450);
            if(best<Top(d,l)-.05f)failed.Add($"{l.Id}:{best}/{Top(d,l)}");
        }
        Assert.True(failed.Count==0,$"{failed.Count}/{streets.Length} stop early {string.Join(" ",failed.Take(12))}");
    }

    [Fact]
    public void RunningIntoTheWallBesideAHoldStillClimbsIt()
    {
        var d=VerticalDistrict.CreateV3();
        var link=d.Links.Single(l=>l.Id==1000);
        foreach(float aside in new[]{-2f,-1.8f})
            Assert.True(Highest(Arena(d,Before(link,.6f,aside)),-link.Outward.X,-link.Outward.Z,true,90)>=link.Exit.Height-.05f,
                $"no climb {aside} m aside");
        // Two metres the other way the block has a passage: running into it walks in.
        Assert.Equal(0f,Highest(Arena(d,Before(link,.6f,2)),-link.Outward.X,-link.Outward.Z,true,45));
    }

    [Fact]
    public void JumpOnALedgeCarriesOnUpward()
    {
        var d=VerticalDistrict.CreateV3();
        var link=d.Links.Single(l=>l.Id==1000);
        var arena=Arena(d,link.Exit,link.To);
        for(int tick=1;tick<=75;tick++)
        {
            arena.Submit(1,new VerticalIntent(tick,-link.Outward.X,-link.Outward.Z,false,tick==8?VerticalAction.Jump:VerticalAction.None));
            arena.Step();
        }
        Assert.True(arena.PrivateFor(1).Position.Height>link.Exit.Height+2,$"still at {arena.PrivateFor(1).Position.Height}");
    }

    [Fact]
    public void WalkingOrSteeringAlongALedgeStaysOnIt()
    {
        var d=VerticalDistrict.CreateV3();
        var link=d.Links.Single(l=>l.Id==1000);
        Assert.Equal(link.Exit.Height,Highest(Arena(d,link.Exit,link.To),-link.Outward.X,-link.Outward.Z,false,90),2);
        var along=Arena(d,link.Exit,link.To);
        Highest(along,-link.Outward.Z,link.Outward.X,true,15);
        Assert.Equal(link.Exit.Height,along.PrivateFor(1).Position.Height,2);
    }
}

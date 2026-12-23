using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

// The model noble house on the piazza (#267).
public sealed class VerticalPalazzoTests
{
    private static SpatialPoint P(float x,float z,float h)=>new(x,z,h);
    private static bool Inside(SpatialPoint p)=>p.X>-15&&p.X<-3&&p.Z>18.9f&&p.Z<27.1f;

    private static (TraversalBody body,SpatialBlockoutWorld world) Body(VerticalDistrict d,int surface,SpatialPoint at)
    {
        var world=new SpatialBlockoutWorld(d);
        Assert.True(world.Register(1,at),$"blocked at {at.X},{at.Z},{at.Height}");
        return (new TraversalBody(1,d.Map,world,surface,at),world);
    }

    private static void Cross(VerticalDistrict d,int linkId)
    {
        var link=d.Links.Single(l=>l.Id==linkId);
        var (body,_)=Body(d,link.From,link.Entry);
        Assert.True(body.TryStart(linkId),$"link {linkId} did not start");
        for(int i=0;i<400&&body.State==TraversalState.Traversing;i++)body.Step();
        Assert.True(body.State==TraversalState.Grounded&&body.SurfaceId==link.To,
            $"link {linkId} ended {body.State} at {body.Position.X},{body.Position.Z},{body.Position.Height}");
    }

    // Walk the floor grid with a physical body, as the household does.
    private static void Walk(VerticalDistrict d,TraversalBody body,SpatialPoint goal)
    {
        var path=VerticalFloorGrid.For(d,body.SurfaceId).Path(body.Position,goal);
        Assert.True(path.Length>0,$"no route to {goal.X},{goal.Z} on {body.SurfaceId}");
        int next=0;
        for(int i=0;i<900&&body.Position.Distance(goal)>.12f;i++)
        {
            while(next<path.Length-1&&body.Position.Distance(path[next])<=.01f)next++;
            float dx=path[next].X-body.Position.X,dz=path[next].Z-body.Position.Z;
            float scale=MathF.Min(1,MathF.Sqrt(dx*dx+dz*dz)/(TraversalBody.WalkSpeed/AuthoritativeArena.TickRate))/
                MathF.Max(.0001f,MathF.Sqrt(dx*dx+dz*dz));
            body.TryWalk(dx*scale,dz*scale,false);
        }
        Assert.True(body.Position.Distance(goal)<=.12f,$"stopped at {body.Position.X},{body.Position.Z} before {goal.X},{goal.Z}");
    }

    private static void Climb(TraversalBody body,float x,float z,int destination)
    {
        for(int i=0;i<400&&body.SurfaceId!=destination;i++)body.TryDriveStair(x,z,false);
        Assert.Equal(destination,body.SurfaceId);
    }

    [Fact]
    public void TheNobleHouseHasTwoTallFloorsAndARoofTerrace()
    {
        var d=VerticalDistrict.CreateV3();
        var house=Assert.Single(d.Buildings,b=>b.Kind=="palazzo");
        Assert.Equal((-15f,-3f,7.2f),(house.MinX,house.MaxX,house.Height));
        Assert.Equal(new[]{0f,3.6f,7.2f},new[]{11,12,13}.Select(id=>d.Surfaces.Single(s=>s.Id==id).Height));
        // The street in front stays open so the whole facade can be seen.
        Assert.DoesNotContain(d.Boxes,b=>Math.Abs(b.Center.Z-17.5f)<.1f&&b.Center.X>-14&&b.Center.X<-4);
    }

    [Fact]
    public void AGuestWalksThroughEveryRoomAndUpBothStairsToTheRoof()
    {
        var d=VerticalDistrict.CreateV3();
        var (body,_)=Body(d,11,P(-9,20,0));
        Walk(d,body,P(-13,21.5f,0));      // kitchen
        Walk(d,body,P(-12.6f,25.4f,0));   // storeroom
        Walk(d,body,P(-5,21.5f,0));       // guard room
        Walk(d,body,P(-5.6f,25.7f,0));    // foot of the grand stair
        Climb(body,-1,0,12);
        Walk(d,body,P(-13,20.4f,3.6f));   // studio
        Walk(d,body,P(-9,20.6f,3.6f));    // great hall
        Walk(d,body,P(-5.2f,21.2f,3.6f)); // lord's chamber
        Walk(d,body,P(-13.5f,20.9f,3.6f));// foot of the roof stair
        Climb(body,0,1,13);
        Walk(d,body,P(-7.5f,25.3f,7.2f)); // roof terrace
    }

    [Theory]
    [InlineData(103)] // back balcony to the terrace
    [InlineData(120)] // street to the main balcony
    [InlineData(122)]
    [InlineData(124)]
    [InlineData(126)]
    [InlineData(128)]
    [InlineData(130)]
    [InlineData(140)] // side balcony to the terrace
    public void TheFacadesCanBeClimbed(int up)
    {
        var d=VerticalDistrict.CreateV3();
        Cross(d,up);
        Cross(d,up+1);
        Assert.Contains(d.Links,l=>l.From==13&&l.To==1&&l.Kind==TraversalKind.Drop);
    }

    [Fact]
    public void EveryWindowOpensOntoItsOwnBalcony()
    {
        var d=VerticalDistrict.CreateV3();
        var windows=d.Windows.Where(w=>w.Block==0).ToArray();
        Assert.True(windows.Length>=6);
        foreach(var window in windows)
        {
            var pair=d.Links.Where(l=>l.WindowId==window.Id).OrderBy(l=>l.Id).ToArray();
            Assert.Equal(2,pair.Length);
            foreach(var link in pair)
            {
                Cross(d,link.Id);
                // Stepping out onto a balcony directly below needs no second jump.
                var (body,_)=Body(d,link.From,link.Entry);
                Assert.True(body.TryStart(link.Id));
                Assert.False(body.HangingAtWindow);
            }
        }
    }

    [Fact]
    public void TheLordAndHisServantsLiveAndMoveInside()
    {
        var d=VerticalDistrict.CreateV3();
        var household=d.Roster.Civilians.Where(Inside).ToArray();
        Assert.True(household.Length>=3,$"household of {household.Length}");
        Assert.Contains(household,p=>p.Height==0);
        Assert.Contains(household,p=>p.Height==3.6f);
        var arena=new VerticalPracticeArena(d,new SpatialBlockoutWorld(d),"deathmatch",19,
            d.Roster.Spawns,d.Roster.Civilians,movingCrowd:true);
        var home=household.ToDictionary(
            p=>arena.PublicSnapshot().Single(b=>b.Position.Distance(p)<.01f).EntityId);
        var moved=new HashSet<int>();
        for(int tick=0;tick<1800;tick++)
        {
            arena.Step();
            foreach(var body in arena.PublicSnapshot().Where(b=>home.ContainsKey(b.EntityId)))
            {
                Assert.True(Inside(body.Position),$"left the house at {body.Position.X},{body.Position.Z}");
                Assert.Equal(home[body.EntityId].Height,body.Position.Height);
                if(body.Position.Distance(home[body.EntityId])>1.5f)moved.Add(body.EntityId);
            }
        }
        Assert.Equal(home.Count,moved.Count);
    }
}

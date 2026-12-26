using Maskyr.Rules;
using Xunit;
using Xunit.Abstractions;

namespace Game.Maskyr.Domains.Tests;

// Facades made to be climbed: unbroken rims, holds all the way up and leaps between them (#342).
public sealed class VerticalFacadeTests
{
    private static readonly VerticalDistrict District=VerticalDistrict.CreatePiazza();
    private readonly ITestOutputHelper output;
    public VerticalFacadeTests(ITestOutputHelper output)=>this.output=output;

    private static int Roof(int building)=>100+building*10+PiazzaAtlas.Buildings[building].Floors.Length;
    // The four outer faces: which way they look and the line they lie on.
    private static IEnumerable<(int Building,float Nx,float Nz,float Line,float From,float To)> Faces()
    {
        for(int i=0;i<District.Buildings.Count;i++)
        {
            var b=District.Buildings[i];
            yield return (i,0,1,b.MaxZ,b.MinX,b.MaxX);
            yield return (i,0,-1,b.MinZ,b.MinX,b.MaxX);
            yield return (i,-1,0,b.MinX,b.MinZ,b.MaxZ);
            yield return (i,1,0,b.MaxX,b.MinZ,b.MaxZ);
        }
    }
    private static IEnumerable<(float From,float To,HangEdge Edge)> On((int Building,float Nx,float Nz,float Line,float From,float To) face)
    {
        foreach(var e in District.HangEdges)
        {
            if(e.OutwardX!=face.Nx||e.OutwardZ!=face.Nz||Math.Abs((face.Nx!=0?e.A.X:e.A.Z)-face.Line)>.02f)continue;
            float a=face.Nx!=0?e.A.Z:e.A.X,b=face.Nx!=0?e.B.Z:e.B.X;
            if(Math.Max(a,b)<face.From||Math.Min(a,b)>face.To)continue;
            yield return (Math.Min(a,b),Math.Max(a,b),e);
        }
    }
    private static string Name((int Building,float Nx,float Nz,float Line,float From,float To) face)=>
        PiazzaAtlas.Buildings[face.Building].Id+(face.Nz>0?"N":face.Nz<0?"S":face.Nx<0?"W":"E");

    [Fact]
    public void NoWallSticksOutOfAFacade()
    {
        var out_=new List<string>();
        for(int i=0;i<District.Boxes.Count;i++)
        {
            var role=District.Piazza!.Roles[i];var parts=role.Split(':');
            if(parts.Length<2||parts[0] is not("wall" or "screen" or "parapet"))continue;
            var b=District.Buildings[Array.FindIndex(PiazzaAtlas.Buildings,x=>x.Id==parts[1][0])];
            var c=District.Boxes[i].Center;var s=District.Boxes[i].Size;
            if(c.X-s.X/2<b.MinX-.001f||c.X+s.X/2>b.MaxX+.001f||c.Z-s.Z/2<b.MinZ-.001f||c.Z+s.Z/2>b.MaxZ+.001f)
                out_.Add($"{role} at {c.X},{c.Z},{c.Height}");
        }
        Assert.True(out_.Count==0,out_.Count+": "+string.Join("; ",out_.Take(8)));
    }
    [Fact]
    public void RoofEdgesRunUnbrokenAlongEveryFacade()
    {
        var broken=new List<string>();
        foreach(var face in Faces())
        {
            var runs=On(face).Where(r=>r.Edge.Surface==Roof(face.Building)).OrderBy(r=>r.From).ToArray();
            for(int i=1;i<runs.Length;i++)
            {
                float gap=runs[i].From-runs[i-1].To;
                if(gap>.3f&&gap<1.6f)broken.Add($"{Name(face)} {gap:0.00} m at {runs[i-1].To:0.0}");
            }
        }
        Assert.True(broken.Count==0,broken.Count+": "+string.Join("; ",broken.Take(12)));
    }
    // A place along a face where the holds lead from the street to the roof, or NaN.
    private static float Way((int Building,float Nx,float Nz,float Line,float From,float To) face)
    {
        var runs=On(face).ToArray();float roof=District.Buildings[face.Building].Height;
        for(float at=face.From+1;at<face.To-1;at+=.4f)
        {
            var levels=runs.Where(r=>r.From<=at&&at<=r.To).Select(r=>r.Edge.A.Height).Where(h=>h<=roof+.01f).OrderBy(h=>h).ToArray();
            if(levels.Length>1&&levels[0]<=3.2f&&Math.Abs(levels[^1]-roof)<.01f&&
               Enumerable.Range(1,levels.Length-1).All(i=>levels[i]-levels[i-1]<=2.4f))return at;
        }
        return float.NaN;
    }
    [Fact]
    public void EveryFacadeCanBeClimbedByItsHoldsFromTheStreetToTheRoof()
    {
        var bare=Faces().Where(f=>float.IsNaN(Way(f))).Select(Name).ToArray();
        output.WriteLine($"{District.HangEdges.Count} edges, {District.HangEdges.Count(e=>e.Surface==0)} holds");
        Assert.True(bare.Length==0,string.Join(" ",bare));
    }
    [Fact]
    public void EveryHoldLeavesRoomForTheBodyHangingFromIt()
    {
        var holds=District.HangEdges.Where(e=>e.Surface==0).ToArray();
        Assert.True(holds.Length>100,"holds "+holds.Length);
        foreach(var hold in holds)
            foreach(float at in new[]{0f,hold.Length/2,hold.Length})
                Assert.True(District.ClearForBody(hold.HangAt(at),hold.HangAt(at)),$"hold {hold.Id} is blocked");
    }

    private static TraversalBody Street(SpatialPoint at)
    {
        var world=new VerticalStairWorld(District,new SpatialBlockoutWorld(District));
        Assert.True(world.Register(1,at),$"cannot stand at {at.X},{at.Z}");
        return new TraversalBody(1,District.Map,world,1,at,clear:District.ClearForBody);
    }
    private static SpatialPoint Before((int Building,float Nx,float Nz,float Line,float From,float To) face,float at,float out_)=>
        face.Nx!=0?new SpatialPoint(face.Line+face.Nx*out_,at,0):new SpatialPoint(at,face.Line+face.Nz*out_,0);

    [Fact]
    public void HoldingTowardTheWallClimbsHoldByHoldOntoTheRoof()
    {
        var failed=new List<string>();
        foreach(var face in Faces())
        {
            float at=Way(face);
            if(float.IsNaN(at)){failed.Add(Name(face)+" no way");continue;}
            var start=Before(face,at,1.1f);
            if(!District.ClearForBody(start,start))continue;
            var body=Street(start);
            if(!body.TryReachUp(-face.Nx,-face.Nz)){failed.Add(Name(face)+" no reach");continue;}
            var holds=new HashSet<int>();int tick=0;
            for(;tick<600&&body.State!=TraversalState.Grounded;tick++)
            {
                if(body.State!=TraversalState.Hanging)break;
                if(body.Hanging){holds.Add(body.Edge!.Value.Id);body.StepHanging(-face.Nx,-face.Nz,false);}
                else body.Step();
            }
            if(body.State!=TraversalState.Grounded||body.SurfaceId!=Roof(face.Building))
                failed.Add($"{Name(face)} {body.State} at {body.Position.Height:0.0} after {holds.Count} holds");
            else if(holds.Count<3)failed.Add($"{Name(face)} only {holds.Count} holds");
            // A facade is climbed in a few seconds, without standing about on the holds.
            else if(tick>150)failed.Add($"{Name(face)} took {tick} ticks");
        }
        Assert.True(failed.Count==0,string.Join("; ",failed));
    }

    // A match with the player in the street before a facade, facing a place with holds all the way up.
    private sealed class Match
    {
        private readonly VerticalPracticeArena arena;
        private int sequence;
        public readonly (int Building,float Nx,float Nz,float Line,float From,float To) Face;
        public Match(string name)
        {
            Face=Faces().Single(f=>Name(f)==name);
            var spawns=new[]{new SpatialSpawn(1,Before(Face,Way(Face),2.6f)),new SpatialSpawn(2,District.Roster.Spawns[2].Position),
                new SpatialSpawn(3,District.Roster.Spawns[4].Position),new SpatialSpawn(4,District.Roster.Spawns[6].Position)};
            arena=new VerticalPracticeArena(District,new SpatialBlockoutWorld(District),PracticeModeCatalog.Deathmatch,3,spawns,Array.Empty<SpatialPoint>());
        }
        public SpatialPoint Position=>arena.PrivateFor(1).Position;
        public TraversalState State=>arena.PublicSnapshot().Single(b=>b.EntityId==arena.PrivateFor(1).EntityId).Motion;
        public void Step(bool toward,bool run=true,VerticalAction action=VerticalAction.None)
        {
            Assert.True(arena.Submit(1,new VerticalIntent(++sequence,toward?-Face.Nx:0,toward?-Face.Nz:0,run,action)));
            arena.Step();
        }
    }
    [Fact]
    public void RunningAtAFacadeAndHoldingOnGoesUpByTheHoldsOntoTheRoof()
    {
        var match=new Match("FS");
        float roof=District.Buildings[match.Face.Building].Height;
        var states=new HashSet<TraversalState>();
        for(int tick=0;tick<240&&!(match.State==TraversalState.Grounded&&match.Position.Height>=roof-.01f);tick++)
        {match.Step(true);states.Add(match.State);}
        Assert.Equal(roof,match.Position.Height,2);
        Assert.Contains(TraversalState.Hanging,states);
        // Free climbing, not the fixed route up the stones.
        Assert.DoesNotContain(TraversalState.Traversing,states);
    }
    [Fact]
    public void AJumpPressedInTheMiddleOfALeapIsNotLost()
    {
        var match=new Match("FS");
        for(int tick=0;tick<20;tick++)match.Step(false);
        // Up to the wall on foot, then jump for the first hold.
        for(int tick=0;tick<60&&match.State!=TraversalState.Hanging;tick++)
            match.Step(true,false,tick%20==15?VerticalAction.Jump:VerticalAction.None);
        Assert.Equal(TraversalState.Hanging,match.State);
        for(int tick=0;tick<20;tick++)match.Step(false,false);
        float first=match.Position.Height;
        match.Step(false,false,VerticalAction.Jump);
        for(int tick=0;tick<3;tick++)match.Step(false,false);
        match.Step(false,false,VerticalAction.Jump);
        for(int tick=0;tick<40;tick++)match.Step(false,false);
        Assert.True(match.Position.Height>first+2.5f,$"from {first:0.0} to {match.Position.Height:0.0}: one leap only");
    }

    private sealed class Open:ISpatialTraversalWorld
    {
        public bool TrySweep(int entity,SpatialPoint from,SpatialPoint to)=>true;
        public bool HasSupport(int entity,SpatialPoint point)=>true;
    }
    // A wall facing south along z = 0: holds at three and four and a half metres, one more a
    // stride to the right of the first, and the roof rim at six.
    private static readonly HangEdge Low=new(1,0,new(0,0,3),new(6,0,3),0,-1,true);
    private static readonly HangEdge Middle=new(2,0,new(0,0,4.6f),new(6,0,4.6f),0,-1,true);
    private static readonly HangEdge Aside=new(3,0,new(7,0,3),new(9,0,3),0,-1,true);
    private static readonly HangEdge Rim=new(4,2,new(0,0,6.2f),new(6,0,6.2f),0,-1,true);
    private static readonly HangEdge East=new(5,0,new(6,0,4.6f),new(6,4,4.6f),1,0,true);
    private static TraversalBody On(HangEdge hold,float x,params HangEdge[] edges)
    {
        var map=new TraversalMap("holds",new SpatialBounds(-20,30,-20,20,-2,18),
            new[]{new WalkSurface(1,-20,30,-20,20,0),new WalkSurface(2,0,6,0,4,6.2f)},Array.Empty<TraversalLink>(),
            edges.Length>0?edges:new[]{Low,Middle,Aside,Rim});
        var body=new TraversalBody(7,map,new Open(),1,new SpatialPoint(x,-.9f,0));
        Assert.True(body.TryReachUp(0,1));
        Settle(body);
        // Up to the wanted hold, one leap at a time.
        for(int i=0;i<3&&body.Edge!.Value.Id!=hold.Id;i++){Assert.True(body.TryHop(0,1));Settle(body);}
        Assert.Equal(hold.Id,body.Edge!.Value.Id);
        return body;
    }
    private static void Settle(TraversalBody body)
    {
        for(int i=0;i<90&&body.State==TraversalState.Hanging&&!body.Hanging;i++)body.Step();
    }

    [Fact]
    public void ReachingUpFromTheStreetHangsFromTheLowestHold()
    {
        var body=On(Low,3);
        Assert.Equal(3,body.Position.X,2);
        Assert.Equal(3-HangEdge.Drop,body.Position.Height,2);
        Assert.Equal(-HangEdge.Out,body.Position.Z,2);
    }
    [Fact]
    public void ALeapGoesWhereTheStickPoints()
    {
        var up=On(Low,3);
        Assert.True(up.TryHop(0,0));Settle(up);
        Assert.Equal(Middle.Id,up.Edge!.Value.Id);
        Assert.Equal(3,up.Position.X,2);
        // Sideways along the same hold in one stride, faster than the hands could shuffle.
        var along=On(Low,2);
        Assert.True(along.TryHop(1,0));
        int ticks=0;for(;!along.Hanging;ticks++)along.Step();
        Assert.InRange(along.Position.X,3.4f,3.8f);
        Assert.InRange(ticks,6,14);
        // Across the gap onto the next hold.
        var gap=On(Low,5.6f);
        Assert.True(gap.TryHop(1,0));Settle(gap);
        Assert.Equal(Aside.Id,gap.Edge!.Value.Id);
        // Up and aside at once.
        var slant=On(Low,2);
        Assert.True(slant.TryHop(.7f,.7f));Settle(slant);
        Assert.Equal(Middle.Id,slant.Edge!.Value.Id);
        Assert.True(slant.Position.X>3);
    }
    [Fact]
    public void APressWithNothingThatWayDoesNotPullUp()
    {
        var body=On(Rim,5.9f);
        Assert.False(body.TryHop(1,0));
        Assert.True(body.Hanging);
        Assert.Equal(Rim.Id,body.Edge!.Value.Id);
        Assert.True(body.TryHop(0,0));Settle(body);
        Assert.Equal(TraversalState.Grounded,body.State);
        Assert.Equal(2,body.SurfaceId);
    }
    [Fact]
    public void ALeapRoundsTheCornerAtTheEndOfAFace()
    {
        var body=On(Middle,5.8f,Low,Middle,East,Rim);
        Assert.True(body.TryHop(1,0));Settle(body);
        Assert.Equal(East.Id,body.Edge!.Value.Id);
    }
    [Fact]
    public void HoldingAwayFromTheWallClimbsDown()
    {
        var body=On(Middle,3);
        for(int i=0;i<60&&body.Edge!.Value.Id==Middle.Id;i++)body.StepHanging(0,-1,false);
        Settle(body);
        Assert.Equal(Low.Id,body.Edge!.Value.Id);
        // Nothing below the lowest hold: the hands keep it.
        for(int i=0;i<60;i++)body.StepHanging(0,-1,false);
        Assert.True(body.Hanging);
    }
    [Fact]
    public void ARunningCatchSlidesOnAlongTheHold()
    {
        var map=new TraversalMap("swing",new SpatialBounds(-20,30,-20,20,-2,18),new[]{new WalkSurface(1,-20,30,-20,20,0)},
            Array.Empty<TraversalLink>(),new[]{new HangEdge(1,0,new(0,0,3),new(12,0,3),0,-1,true)});
        var body=new TraversalBody(7,map,new Open(),1,new SpatialPoint(2,-1.3f,0));
        Assert.True(body.TryJump(.75f,.66f,true));
        for(int i=0;i<30&&body.State==TraversalState.Airborne;i++)body.StepAirborne(.75f,.66f,true);
        Assert.Equal(TraversalState.Hanging,body.State);
        float caught=body.Position.X;
        Settle(body);
        Assert.True(body.Position.X>caught+.15f,$"stopped dead at {caught:0.00}");
    }
}

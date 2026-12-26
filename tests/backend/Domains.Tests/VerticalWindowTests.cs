using Maskyr.Rules;
using Xunit;
using Xunit.Abstractions;

namespace Game.Maskyr.Domains.Tests;

// Real windows on the upper floors: out to hang below the sill and back in from there (#343).
public sealed class VerticalWindowTests
{
    private static readonly VerticalDistrict District=VerticalDistrict.CreatePiazza();
    private readonly ITestOutputHelper output;
    public VerticalWindowTests(ITestOutputHelper output)=>this.output=output;

    private static VerticalWindow[] Windows=>District.Windows.ToArray();
    // Enough of them to meet every house and every side of one.
    private static IEnumerable<VerticalWindow> Sample=>Windows.Where((_,i)=>i%5==0);

    // The first player in a room before a window, the others far off.
    private sealed class Visit
    {
        public readonly VerticalWindow Window;
        private readonly VerticalPracticeArena arena;
        private int sequence;
        public Visit(VerticalWindow window,float inside=1f)
        {
            Window=window;
            var spawns=new[]{new SpatialSpawn(1,window.At(0,-inside,0),window.Surface),new SpatialSpawn(2,District.Roster.Spawns[2].Position),
                new SpatialSpawn(3,District.Roster.Spawns[4].Position),new SpatialSpawn(4,District.Roster.Spawns[6].Position)};
            arena=new VerticalPracticeArena(District,new SpatialBlockoutWorld(District),PracticeModeCatalog.Deathmatch,3,spawns,Array.Empty<SpatialPoint>(),
                seconds:600);
        }
        public SpatialPoint Position=>arena.PrivateFor(1).Position;
        public float Outside=>Window.Outward(Position);
        public float Above=>Position.Height-Window.Floor;
        public bool Open=>arena.OpenWindows().Contains(Window.Id);
        public int Tick=>arena.Tick;
        public int Id=>arena.PrivateFor(1).EntityId;
        public VerticalPublicMove[] Moves=>arena.PublicMoves();
        public TraversalState State=>arena.PublicSnapshot().Single(b=>b.EntityId==arena.PrivateFor(1).EntityId).Motion;
        // Toward 1 pushes toward the street, -1 into the room.
        public void Step(int toward=0,VerticalAction action=VerticalAction.None)
        {
            Assert.True(arena.Submit(1,new VerticalIntent(++sequence,Window.NormalX*toward,Window.NormalZ*toward,false,action)));
            arena.Step();
        }
        public void Wait(int ticks=45){for(int i=0;i<ticks;i++)Step();}
        // A nudge toward the window so as to face it.
        public void Face(){Step(1);Wait(8);}
        public bool HangsBelow=>State==TraversalState.Hanging&&Math.Abs(Above-(VerticalFacadeHolds.SillCourse-HangEdge.Drop))<.05f&&
            Math.Abs(Outside-HangEdge.Out)<.05f;
        public bool Stands=>State==TraversalState.Grounded&&Math.Abs(Above)<.01f&&Outside<-.6f;
        public override string ToString()=>$"window {Window.Id}: {State}, {Outside:0.00} out, {Above:0.00} up, open {Open}";
    }

    [Fact]
    public void EveryUpperHouseHasWindowsOverItsOwnCourse()
    {
        output.WriteLine($"{Windows.Length} windows");
        Assert.InRange(Windows.Length,80,512);
        Assert.Equal(Enumerable.Range(1,Windows.Length),Windows.Select(w=>w.Id));
        for(int i=0;i<District.Buildings.Count;i++)Assert.True(Windows.Count(w=>w.Block==i)>=4,"building "+PiazzaAtlas.Buildings[i].Id);
        foreach(var w in Windows)
        {
            Assert.True(w.Facade);
            // Open air through it, and a hold to hang from below it.
            Assert.True(District.ClearForBody(w.At(0,-.9f,VerticalWindow.Sill+.05f),w.At(0,HangEdge.Out,VerticalWindow.Sill+.05f)),$"window {w.Id} is walled");
            Assert.True(District.ClearForBody(w.At(0,-.9f,0),w.At(0,-.9f,VerticalWindow.Sill+.05f)),$"window {w.Id} is crowded");
            var below=w.At(0,0,VerticalFacadeHolds.SillCourse);
            Assert.True(District.HangEdges.Any(e=>e.Surface==0&&e.OutwardX==w.NormalX&&e.OutwardZ==w.NormalZ&&
                Math.Abs(e.A.Height-below.Height)<.01f&&Math.Abs(e.OutFrom(below))<.05f&&e.Project(below)>=0&&e.Project(below)<=e.Length),
                $"window {w.Id} has nothing to hang from");
        }
    }
    [Fact]
    public void OneMoveGoesOutToTheSillAndOneMoveBackInShuttingBehind()
    {
        var failed=new List<string>();
        foreach(var window in Sample)
        {
            var visit=new Visit(window);
            visit.Face();
            visit.Step(0,VerticalAction.Pass);
            visit.Wait();
            if(!visit.HangsBelow||visit.Open){failed.Add("out "+visit);continue;}
            visit.Step(0,VerticalAction.Pass);
            visit.Wait();
            if(!visit.Stands||visit.Open)failed.Add("in "+visit);
        }
        Assert.True(failed.Count==0,failed.Count+": "+string.Join("; ",failed.Take(8)));
    }
    [Fact]
    public void WhoeverMovesOnAWallIsToldUntilTheMovementEnds()
    {
        var visit=new Visit(Windows[0]);
        visit.Face();
        Assert.Empty(visit.Moves);
        visit.Step(0,VerticalAction.Pass);
        var move=Assert.Single(visit.Moves);
        Assert.Equal((visit.Id,EdgeMoveKind.Out),(move.EntityId,move.Kind));
        Assert.InRange(move.Tick,0,move.Ticks-1);
        visit.Wait();
        Assert.Empty(visit.Moves);
    }
    [Fact]
    public void AShutWindowHoldsTheBodyAndAnOpenOneIsJumpedThroughAndLeftOpen()
    {
        var failed=new List<string>();
        foreach(var window in Sample)
        {
            var visit=new Visit(window);
            visit.Face();
            visit.Step(1,VerticalAction.Jump);
            visit.Wait();
            if(visit.Outside>-.2f||visit.Open){failed.Add("shut "+visit);continue;}
            visit=new Visit(window);
            visit.Face();
            visit.Step(0,VerticalAction.Interact);
            if(!visit.Open){failed.Add("opening "+visit);continue;}
            visit.Step(0,VerticalAction.Jump);
            visit.Wait();
            if(!visit.HangsBelow||!visit.Open){failed.Add("out "+visit);continue;}
            // Shut from outside, opened again, and in by a jump with no direction.
            visit.Step(0,VerticalAction.Interact);
            bool shut=!visit.Open;
            visit.Wait(10);
            visit.Step(0,VerticalAction.Interact);
            visit.Wait(10);
            visit.Step(0,VerticalAction.Jump);
            visit.Wait();
            if(!shut||!visit.Stands||!visit.Open)failed.Add("in "+visit);
        }
        Assert.True(failed.Count==0,failed.Count+": "+string.Join("; ",failed.Take(8)));
    }
    [Fact]
    public void AtNightALockedHousesWindowsOpenOnlyFromInside()
    {
        var window=Sample.First(w=>w.LocksAtNight);
        var visit=new Visit(window);
        visit.Face();
        visit.Step(0,VerticalAction.Interact);
        Assert.True(visit.Open);
        while(visit.Tick<VerticalCityProgram.EveningTick+2)visit.Step();
        Assert.False(visit.Open,"left open for the night");
        visit.Face();
        visit.Step(0,VerticalAction.Jump);visit.Wait();
        visit.Step(0,VerticalAction.Pass);visit.Wait();
        Assert.True(visit.HangsBelow&&!visit.Open,visit.ToString());
        visit.Step(0,VerticalAction.Interact);visit.Wait(10);
        Assert.False(visit.Open,"opened from the street at night");
        visit.Step(0,VerticalAction.Pass);visit.Wait();
        Assert.True(visit.HangsBelow,visit.ToString());
        // By day, or where nothing is locked, the same hand gets in.
        Assert.Contains(Windows,w=>!w.LocksAtNight);
    }
}

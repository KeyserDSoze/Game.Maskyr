using Maskyr.Rules;
using Xunit;
using Xunit.Abstractions;

namespace Game.Maskyr.Domains.Tests;

// A balcony off every tenement kitchen, walked onto through its door and climbed to and from (#343).
public sealed class VerticalBalconyTests
{
    private static readonly VerticalDistrict District=VerticalDistrict.CreatePiazza();
    private readonly ITestOutputHelper output;
    public VerticalBalconyTests(ITestOutputHelper output)=>this.output=output;

    private static VerticalDoor[] Balconies=>District.Doors.Where(d=>d.Kind==DoorKind.Balcony).ToArray();
    private static SpatialPoint At(VerticalDoor door,float outward,float height)=>
        new(door.X+door.NormalX*outward,door.Z+door.NormalZ*outward,height);
    private static float Outward(VerticalDoor door,SpatialPoint p)=>(p.X-door.X)*door.NormalX+(p.Z-door.Z)*door.NormalZ;

    // The first player somewhere before a balcony, the others far off.
    private sealed class Visit
    {
        public readonly VerticalDoor Door;
        private readonly VerticalPracticeArena arena;
        private int sequence;
        public Visit(VerticalDoor door,float outward,float height)
        {
            Door=door;var at=At(door,outward,height);
            int surface=height<.01f?1:District.Surfaces.Single(s=>s.Contains(at)).Id;
            var spawns=new[]{new SpatialSpawn(1,at,surface),new SpatialSpawn(2,District.Roster.Spawns[2].Position),
                new SpatialSpawn(3,District.Roster.Spawns[4].Position),new SpatialSpawn(4,District.Roster.Spawns[6].Position)};
            arena=new VerticalPracticeArena(District,new SpatialBlockoutWorld(District),PracticeModeCatalog.Deathmatch,3,spawns,Array.Empty<SpatialPoint>());
        }
        public SpatialPoint Position=>arena.PrivateFor(1).Position;
        public float Outside=>Outward(Door,Position);
        public bool Open=>arena.OpenDoors().Contains(Door.Id);
        public TraversalState State=>arena.PublicSnapshot().Single(b=>b.EntityId==arena.PrivateFor(1).EntityId).Motion;
        // Toward 1 walks into the house, -1 out of it.
        public void Step(int toward=0,VerticalAction action=VerticalAction.None,bool run=false)
        {
            Assert.True(arena.Submit(1,new VerticalIntent(++sequence,-Door.NormalX*toward,-Door.NormalZ*toward,run,action)));
            arena.Step();
        }
        public void Walk(int ticks,int toward){for(int i=0;i<ticks;i++)Step(toward);}
    }

    [Fact]
    public void EveryTenementKitchenHasABalconyOffIt()
    {
        var kitchens=District.Piazza!.Rooms.Where(r=>r.Trade!=HomeTrade.None&&r.Use==RoomUse.Dwelling).ToArray();
        Assert.Equal(10,kitchens.Length);
        Assert.Equal(kitchens.Length,Balconies.Length);
        foreach(var room in kitchens)
        {
            var door=Assert.Single(Balconies,d=>d.X>room.MinX&&d.X<room.MaxX&&Math.Abs(d.Floor-room.Height)<.01f&&
                Outward(d,new SpatialPoint((room.MinX+room.MaxX)/2,(room.MinZ+room.MaxZ)/2,room.Height))<0&&
                Math.Min(Math.Abs(d.Z-room.MinZ),Math.Abs(d.Z-room.MaxZ))<.5f);
            Assert.False(door.StandsOpen);
            Assert.Contains(District.Surfaces,s=>s.Contains(At(door,.8f,door.Floor)));
        }
    }
    [Fact]
    public void OutOfTheKitchenOntoTheBalconyAndBackIn()
    {
        foreach(var door in Balconies)
        {
            var visit=new Visit(door,-1.2f,door.Floor);
            visit.Walk(40,-1);
            Assert.True(visit.Outside<0,$"door {door.Id} walked out shut at {visit.Outside:0.00}");
            visit.Step(0,VerticalAction.Interact);
            Assert.True(visit.Open,$"door {door.Id}");
            visit.Walk(60,-1);
            Assert.True(visit.Outside>.8f&&Math.Abs(visit.Position.Height-door.Floor)<.01f,
                $"door {door.Id} balcony {visit.Outside:0.00} {visit.Position.Height:0.00}");
            Assert.Equal(TraversalState.Grounded,visit.State);
            visit.Walk(60,1);
            Assert.True(visit.Outside<-.8f,$"door {door.Id} back in {visit.Outside:0.00}");
        }
    }
    [Fact]
    public void EveryBalconyIsClimbedToFromTheStreetAndLeftByItsEdge()
    {
        var failed=new List<string>();
        foreach(var door in Balconies)
        {
            var climb=new Visit(door,3.2f,0);
            // Run at the wall below and hold on: the holds lead up under the slab and onto its edge.
            for(int tick=0;tick<240&&!(climb.State==TraversalState.Grounded&&climb.Position.Height>=door.Floor-.01f);tick++)
                climb.Step(1,run:true);
            if(climb.State!=TraversalState.Grounded||Math.Abs(climb.Position.Height-door.Floor)>.01f)
                failed.Add($"door {door.Id} up: {climb.State} at {climb.Position.Height:0.00}, {climb.Outside:0.00} out");

            var leave=new Visit(door,.8f,door.Floor);
            leave.Step(-1,VerticalAction.Release);
            for(int tick=0;tick<40;tick++)leave.Step();
            if(leave.State!=TraversalState.Hanging){failed.Add($"door {door.Id} down: {leave.State} at {leave.Position.Height:0.00}");continue;}
            leave.Step(0,VerticalAction.Release);
            for(int tick=0;tick<60;tick++)leave.Step();
            if(leave.State!=TraversalState.Grounded||leave.Position.Height>.01f)
                failed.Add($"door {door.Id} drop: {leave.State} at {leave.Position.Height:0.00}");
        }
        output.WriteLine(string.Join("; ",failed));
        Assert.True(failed.Count==0,string.Join("; ",failed));
    }
}

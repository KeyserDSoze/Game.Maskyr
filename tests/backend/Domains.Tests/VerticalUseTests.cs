using Maskyr.Rules;
using Xunit;
using Xunit.Abstractions;

namespace Game.Maskyr.Domains.Tests;

// Doing what one looks at from a few steps away: the body walks there, turns and does it (#354).
public sealed class VerticalUseTests
{
    private static readonly VerticalDistrict District=VerticalDistrict.CreatePiazza();
    private readonly ITestOutputHelper output;
    public VerticalUseTests(ITestOutputHelper output)=>this.output=output;

    private static SpatialPoint At(VerticalDoor door,float along,float outward)=>
        new(door.X-door.NormalZ*along+door.NormalX*outward,door.Z+door.NormalX*along+door.NormalZ*outward,door.Floor);
    private static float Outward(VerticalDoor door,SpatialPoint p)=>(p.X-door.X)*door.NormalX+(p.Z-door.Z)*door.NormalZ;
    private static int? SurfaceAt(SpatialPoint p)=>p.Height<.01f?1:
        District.Surfaces.Where(s=>s.Contains(p)).Select(s=>(int?)s.Id).FirstOrDefault();
    private static bool Open(SpatialPoint from,SpatialPoint to)=>District.ClearForBody(from,to);

    // One player somewhere, the others far off.
    private sealed class Visit
    {
        private readonly VerticalPracticeArena arena;
        private int sequence;
        public Visit(SpatialPoint at,int surface,bool solo=false)
        {
            var spawns=new[]{new SpatialSpawn(1,at,surface),new SpatialSpawn(2,District.Roster.Spawns[2].Position),
                new SpatialSpawn(3,District.Roster.Spawns[4].Position),new SpatialSpawn(4,District.Roster.Spawns[6].Position)};
            arena=new VerticalPracticeArena(District,new SpatialBlockoutWorld(District),PracticeModeCatalog.Deathmatch,3,spawns,
                Array.Empty<SpatialPoint>(),seconds:600,soloTraining:solo);
        }
        public SpatialPoint Position=>arena.PrivateFor(1).Position;
        public TraversalState State=>arena.PublicSnapshot().Single(b=>b.EntityId==arena.PrivateFor(1).EntityId).Motion;
        public (float X,float Z) Facing
        {
            get{var b=arena.PublicSnapshot().Single(x=>x.EntityId==arena.PrivateFor(1).EntityId);return (b.FacingX,b.FacingZ);}
        }
        public bool DoorOpen(int id)=>arena.OpenDoors().Contains(id);
        public bool WindowOpen(int id)=>arena.OpenWindows().Contains(id);
        public VerticalMovable Thing(int id)=>arena.PublicMovables().Single(m=>m.Id==id);
        public int Id=>arena.PrivateFor(1).EntityId;
        public void Step(float x=0,float z=0,VerticalAction action=VerticalAction.None,VerticalUse use=default,int target=0)
        {
            Assert.True(arena.Submit(1,new VerticalIntent(++sequence,x,z,false,action,target,(int)use)));
            arena.Step();
        }
        public void Use(VerticalUse use,int target,float x=0,float z=0)=>Step(x,z,VerticalAction.Use,use,target);
        public void Wait(int ticks=150,float x=0,float z=0){for(int i=0;i<ticks;i++)Step(x,z);}
        public override string ToString()=>$"{State} at {Position.X:0.00},{Position.Z:0.00},{Position.Height:0.00}";
    }

    // Doors with a free way to them from a few steps out and a step to the side.
    private static IEnumerable<(VerticalDoor Door,SpatialPoint From,int Surface)> Approaches(float out_,float along,DoorKind? kind=null)
    {
        foreach(var door in District.Doors.Where(d=>!d.IsHatch&&!d.StandsOpen&&(kind==null||d.Kind==kind)))
        {
            var from=At(door,along,out_);
            if(SurfaceAt(from) is {} surface&&Open(from,At(door,0,1f))&&Open(At(door,0,1f),At(door,0,.9f)))yield return (door,from,surface);
        }
    }

    [Fact]
    public void AThingLookedAtIsNamedOnTheWireWithItsKind()
    {
        Assert.True(new VerticalIntent(1,0,0,false,VerticalAction.Use,7,(int)VerticalUse.Window).Valid);
        Assert.False(new VerticalIntent(1,0,0,false,VerticalAction.Use,0,(int)VerticalUse.Window).Valid);
        Assert.False(new VerticalIntent(1,0,0,false,VerticalAction.Use,7,0).Valid);
        Assert.False(new VerticalIntent(1,0,0,false,VerticalAction.Use,7,(int)VerticalUse.Hold+1).Valid);
        Assert.False(new VerticalIntent(1,0,0,false,VerticalAction.Interact,7,1).Valid);
    }
    [Fact]
    public void ADoorSeenFromAFewStepsIsWalkedToAndOpened()
    {
        var cases=Approaches(2.8f,.6f).ToArray();
        output.WriteLine($"{cases.Length} doors");
        Assert.True(cases.Length>=10);
        var failed=new List<string>();
        foreach(var (door,from,surface) in cases)
        {
            var visit=new Visit(from,surface);
            visit.Use(VerticalUse.Door,door.Id);
            visit.Wait();
            var (fx,fz)=visit.Facing;
            if(!visit.DoorOpen(door.Id)||Outward(door,visit.Position) is <.5f or >1.4f||fx*door.NormalX+fz*door.NormalZ>-.9f)
                failed.Add($"{door.Id} {door.Kind} open {visit.DoorOpen(door.Id)} {visit}");
        }
        Assert.True(failed.Count==0,failed.Count+": "+string.Join("; ",failed.Take(8)));
    }
    [Fact]
    public void PassingThroughFromAFewStepsEndsOnTheOtherSideWithTheDoorShut()
    {
        var cases=Approaches(3f,0,DoorKind.House).Take(6).ToArray();
        Assert.NotEmpty(cases);
        var failed=new List<string>();
        foreach(var (door,from,surface) in cases)
        {
            var visit=new Visit(from,surface);
            visit.Use(VerticalUse.DoorThrough,door.Id);
            visit.Wait(210);
            if(visit.DoorOpen(door.Id)||Outward(door,visit.Position)>-.5f)failed.Add($"{door.Id} open {visit.DoorOpen(door.Id)} {visit}");
        }
        Assert.True(failed.Count==0,failed.Count+": "+string.Join("; ",failed.Take(8)));
    }
    [Fact]
    public void PushingAwayTakesControlBack()
    {
        var (door,from,surface)=Approaches(3f,0).First();
        var visit=new Visit(from,surface);
        visit.Use(VerticalUse.Door,door.Id);
        visit.Wait(12);
        float near=Outward(door,visit.Position);
        Assert.True(near<2.95f,visit.ToString());
        visit.Wait(30,door.NormalX,door.NormalZ);
        Assert.False(visit.DoorOpen(door.Id));
        Assert.True(Outward(door,visit.Position)>near+.5f,visit.ToString());
    }
    [Fact]
    public void WhatIsTooFarIsLeftAlone()
    {
        var (door,from,surface)=Approaches(6f,0).First();
        var visit=new Visit(from,surface);
        visit.Use(VerticalUse.Door,door.Id);
        visit.Wait();
        Assert.False(visit.DoorOpen(door.Id));
        Assert.InRange(Outward(door,visit.Position),5.95f,6.05f);
    }
    // The reported trap: close under a window, or turned from it, nothing was offered or answered.
    // A negative distance means as close to the wall as a body gets.
    [Theory]
    [InlineData(-1f,0f)]
    [InlineData(2.4f,.7f)]
    public void AWindowAnswersFromAgainstTheWallAndFromAcrossTheRoom(float inside,float aside)
    {
        var failed=new List<string>();
        int tried=0;
        foreach(var window in District.Windows.Where((_,i)=>i%5==0))
        {
            float off=inside;
            if(off<0)for(off=.4f;off<.9f&&!District.ClearForBody(window.At(0,-off,0),window.At(0,-.9f,0));off+=.02f){}
            var from=window.At(aside,-off,0);
            if(!District.ClearForBody(from,window.At(0,-.9f,0)))continue;
            tried++;
            var visit=new Visit(from,window.Surface);
            visit.Use(VerticalUse.Window,window.Id);
            visit.Wait(90);
            if(!visit.WindowOpen(window.Id)){failed.Add($"{window.Id} shut {visit}");continue;}
            visit.Use(VerticalUse.WindowThrough,window.Id);
            visit.Wait(120);
            if(visit.State!=TraversalState.Hanging||visit.WindowOpen(window.Id))failed.Add($"{window.Id} in {visit} open {visit.WindowOpen(window.Id)}");
        }
        output.WriteLine($"{tried} windows");
        Assert.True(tried>=8,tried+" tried");
        Assert.True(failed.Count==0,failed.Count+": "+string.Join("; ",failed.Take(8)));
    }
    [Fact]
    public void AnOpenWindowSeenFromTheRoomIsLeaptThroughAndLeftOpen()
    {
        var window=District.Windows.First(w=>District.ClearForBody(w.At(0,-2f,0),w.At(0,-.9f,0)));
        var visit=new Visit(window.At(0,-2f,0),window.Surface);
        visit.Use(VerticalUse.Window,window.Id);
        visit.Wait(90);
        visit.Use(VerticalUse.WindowLeap,window.Id);
        visit.Wait(120);
        Assert.True(visit.State==TraversalState.Hanging&&visit.WindowOpen(window.Id),visit.ToString());
    }
    [Fact]
    public void ARimSeenFromAFewStepsIsWalkedToAndClimbedDownFrom()
    {
        var failed=new List<string>();
        int tried=0;
        for(int i=0;i<District.HangEdges.Count&&tried<12;i++)
        {
            var edge=District.HangEdges[i];
            if(edge.Surface==0||edge.Length<2.5f||edge.A.Height<3f)continue;
            var from=edge.TopAt(edge.Length/2,2.2f);
            var rim=edge.TopAt(edge.Length/2,.5f);
            var world=new SpatialBlockoutWorld(District);
            var surface=District.Surfaces.Where(s=>Math.Abs(s.Height-from.Height)<.01f&&s.Contains(from)&&s.Contains(rim))
                .Select(s=>(int?)s.Id).FirstOrDefault();
            if(surface==null||!Open(from,rim)||!world.HasSupport(1,from))continue;
            tried++;
            var visit=new Visit(from,surface.Value);
            visit.Use(VerticalUse.Rim,i+1);
            visit.Wait(120);
            if(visit.State!=TraversalState.Hanging||Math.Abs(edge.OutFrom(visit.Position)-HangEdge.Out)>.05f)
                failed.Add($"edge {edge.Id} {visit}");
        }
        output.WriteLine($"{tried} rims");
        Assert.True(tried>=6,tried+" tried");
        Assert.True(failed.Count==0,failed.Count+": "+string.Join("; ",failed.Take(8)));
    }
    [Fact]
    public void AHoldOverheadSeenFromAFewStepsIsWalkedUnderAndReached()
    {
        var failed=new List<string>();
        int tried=0;
        for(int i=0;i<District.HangEdges.Count&&tried<12;i++)
        {
            var edge=District.HangEdges[i];
            if(edge.Surface!=0||edge.Length<1f||edge.A.Height is <2.1f or >3.5f)continue;
            var middle=edge.EdgeAt(edge.Length/2);
            SpatialPoint Ground(float out_)=>new(middle.X+edge.OutwardX*out_,middle.Z+edge.OutwardZ*out_,0);
            if(!Open(Ground(2.6f),Ground(.75f)))continue;
            tried++;
            var visit=new Visit(Ground(2.6f),1);
            visit.Use(VerticalUse.Hold,i+1);
            visit.Wait(120);
            if(visit.State!=TraversalState.Hanging||visit.Position.Height<.05f)failed.Add($"hold {edge.Id} at {edge.A.Height:0.00} {visit}");
        }
        output.WriteLine($"{tried} holds");
        Assert.True(tried>=6,tried+" tried");
        Assert.True(failed.Count==0,failed.Count+": "+string.Join("; ",failed.Take(8)));
    }
    [Fact]
    public void APulleyAndAThingOnTheGroundAreReachedTheSameWay()
    {
        var pulley=District.Pulleys[0];
        var foot=pulley.Ride.Entry;
        var from=new SpatialPoint(foot.X+2.5f,foot.Z,0);
        Assert.True(Open(from,foot));
        var visit=new Visit(from,1);
        visit.Use(VerticalUse.Pulley,pulley.Id);
        visit.Wait(40);
        Assert.NotEqual(TraversalState.Grounded,visit.State);

        var things=new Visit(District.Roster.Spawns[0].Position,1,solo:true);
        foreach(var thing in Enumerable.Range(1,District.Movables.Count).Select(things.Thing).Where(t=>t.State==MovableState.Resting))
        {
            var near=new[]{(2.4f,0f),(-2.4f,0f),(0f,2.4f),(0f,-2.4f)}
                .Select(d=>new SpatialPoint(thing.Position.X+d.Item1,thing.Position.Z+d.Item2,0))
                .FirstOrDefault(p=>Open(p,thing.Position));
            if(near.Equals(default(SpatialPoint)))continue;
            var taker=new Visit(near,1,solo:true);
            if(taker.Thing(thing.Id).State!=MovableState.Resting)continue;
            taker.Use(VerticalUse.Thing,thing.Id);
            taker.Wait(90);
            Assert.Equal((MovableState.Carried,taker.Id),(taker.Thing(thing.Id).State,taker.Thing(thing.Id).Holder));
            return;
        }
        Assert.Fail("Nothing lies where it can be walked to.");
    }
}

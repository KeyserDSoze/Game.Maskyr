using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class VerticalFluidMovementTests
{
    private static (VerticalDistrict District,VerticalProp Crate) Crate()
    {
        var d=VerticalDistrict.CreateV3();
        return (d,d.Props.First(p=>p.Kind=="crate"&&p.Id==2));
    }
    private static TraversalBody Body(VerticalDistrict d,SpatialBlockoutWorld w,SpatialPoint p,int surface=1,
        Func<SpatialPoint,SpatialPoint,bool>? clear=null)
    {
        Assert.True(w.Register(1,p),"spawn");
        return new TraversalBody(1,d.Map,w,surface,p,clear:clear);
    }
    private static Func<SpatialPoint,SpatialPoint,bool> Boxes(VerticalDistrict d)=>
        (a,b)=>!d.Boxes.Any(box=>SpatialBlockoutWorld.Segment(a,b,box,SpatialBlockoutWorld.Radius,SpatialBlockoutWorld.Height));

    [Theory]
    [InlineData(1,0)]
    [InlineData(-1,0)]
    [InlineData(0,1)]
    [InlineData(0,-1)]
    [InlineData(.7f,.7f)]
    [InlineData(-.7f,.7f)]
    public void RunningBesideFurnitureNeverClimbsIt(float x,float z)
    {
        var d=VerticalDistrict.CreateV3();
        var low=d.Links.Where(l=>l.Kind==TraversalKind.Climb&&l.From==1&&!l.IsStair&&l.Exit.Height<1.5f).ToArray();
        Assert.NotEmpty(low);
        foreach(var link in low)
        {
            var w=new SpatialBlockoutWorld(d);
            if(!w.Register(1,link.Entry))continue;
            var body=new TraversalBody(1,d.Map,w,1,link.Entry);
            Assert.False(body.TryAutoClimb(x,z,true),$"link {link.Id}");
        }
    }

    [Fact]
    public void LowFurnitureNeedsAJumpAimedAtIt()
    {
        var (d,crate)=Crate();
        var link=d.Links.First(l=>l.To==crate.SurfaceId&&l.Kind==TraversalKind.Climb);
        float dx=link.Exit.X-link.Entry.X,dz=link.Exit.Z-link.Entry.Z,len=MathF.Sqrt(dx*dx+dz*dz);
        dx/=len;dz/=len;
        TraversalBody At()=>Body(d,new SpatialBlockoutWorld(d),link.Entry);
        Assert.False(At().TryGrab(0,0),"a standing jump stays a jump");
        Assert.False(At().TryGrab(-dz,dx),"turning past it stays a jump");
        Assert.False(At().TryGrab(-dx,-dz),"leaving it stays a jump");
        Assert.True(At().TryGrab(dx,dz),"aimed jump mounts it");
    }

    [Fact]
    public void ClippingAnObstacleCornerFlowsAroundItInsteadOfStopping()
    {
        var d=VerticalDistrict.CreateV3();
        // Arcade column at (-12,17.5): an almost head-on approach from the piazza.
        var w=new SpatialBlockoutWorld(d);
        var body=Body(d,w,new SpatialPoint(-11.9f,14.5f,0),clear:Boxes(d));
        for(int i=0;i<45&&body.Position.Z<18.2f;i++)
        {
            Assert.True(body.TryDrive(0,1,true),$"stopped at {body.Position.X},{body.Position.Z}");
        }
        Assert.True(body.Position.Z>=18.2f,$"reached {body.Position.X},{body.Position.Z}");
        Assert.True(body.HorizontalSpeed>TraversalBody.RunSpeed*.9f,"momentum kept");
    }

    [Fact]
    public void AWideWallStillStopsTheRunner()
    {
        var d=VerticalDistrict.CreateV3();
        var w=new SpatialBlockoutWorld(d);
        var body=Body(d,w,new SpatialPoint(-58,0,0),clear:Boxes(d));
        for(int i=0;i<90;i++)body.TryDrive(-1,0,true);
        Assert.InRange(body.Position.X,-59.5f,-58.9f);
        Assert.InRange(body.Position.Z,-.01f,.01f);
    }

    [Fact]
    public void WalkingOffLowFurnitureHopsDownWithoutAKey()
    {
        var (d,crate)=Crate();
        var w=new SpatialBlockoutWorld(d);
        var body=Body(d,w,new SpatialPoint(crate.X,crate.Z,crate.Height),crate.SurfaceId);
        for(int i=0;i<90&&body.SurfaceId!=1;i++)
        {
            if(body.State==TraversalState.Airborne)body.StepAirborne(1,0,false);
            else if(!body.TryStepDown(1,0))body.TryDrive(1,0,false);
        }
        Assert.Equal(1,body.SurfaceId);
        Assert.Equal(0f,body.Position.Height);
        Assert.True(body.Position.X>crate.X+crate.SizeX/2);
    }

    [Fact]
    public void ARoofEdgeIsNeverSteppedOffByAccident()
    {
        var d=VerticalDistrict.CreateV3();
        var roof=d.Surfaces.First(s=>s.Id==40);
        var p=new SpatialPoint(roof.MaxX-.45f,roof.MinZ+.5f,roof.Height);
        var w=new SpatialBlockoutWorld(d);
        var body=Body(d,w,p,roof.Id);
        Assert.False(body.TryStepDown(1,0));
        Assert.False(body.TryStepDown(0,-1));
    }

    [Fact]
    public void AJumpCatchesABalconyWithinReach()
    {
        var d=VerticalDistrict.CreateV3();
        var link=d.Links.First(l=>l.Kind==TraversalKind.Climb&&l.From==1&&l.Outward!=(0f,0f)&&l.Exit.Height<3f);
        float nx=link.Outward.X,nz=link.Outward.Z;
        var start=new SpatialPoint(link.Entry.X+nx*2.3f,link.Entry.Z+nz*2.3f,0);
        var w=new SpatialBlockoutWorld(d);
        var body=Body(d,w,start);
        Assert.True(body.TryJump(-nx,-nz,true));
        for(int i=0;i<90&&body.State!=TraversalState.Grounded;i++)
        {
            if(body.State==TraversalState.Airborne)body.StepAirborne(-nx,-nz,true);
            else body.Step();
        }
        Assert.Equal(TraversalState.Grounded,body.State);
        Assert.Equal(link.To,body.SurfaceId);
    }

    [Fact]
    public void TheJumpRisesAboutAMetreAndLandsInUnderASecond()
    {
        var jump=new JumpArc(new SpatialPoint(0,0,0),1,0,TraversalBody.RunSpeed);
        float peak=Enumerable.Range(0,31).Max(t=>jump.AtTick(t).Height);
        Assert.InRange(peak,1f,1.1f);
        Assert.True(jump.AtTick(26).Height>0);
        Assert.True(jump.AtTick(28).Height<0);
    }

    private static VerticalPracticeArena Arena(VerticalDistrict d,SpatialPoint player,SpatialPoint other,params SpatialPoint[] civilians)
    {
        var spawns=new[]{new SpatialSpawn(1,player),new SpatialSpawn(2,other),
            new SpatialSpawn(3,new SpatialPoint(-30,0,0)),new SpatialSpawn(4,new SpatialPoint(30,0,0))};
        return new VerticalPracticeArena(d,new SpatialBlockoutWorld(d),"deathmatch",19,spawns,civilians);
    }
    private static (SpatialPoint Start,SpatialPoint End,bool Complained) Push(VerticalPracticeArena arena,bool run,int blockerSlot,int ticks)
    {
        SpatialPoint Blocker()=>blockerSlot>0?arena.PrivateFor(blockerSlot).Position:
            arena.PublicSnapshot().Single(b=>Enumerable.Range(1,4).All(s=>arena.PrivateFor(s).EntityId!=b.EntityId)).Position;
        var start=Blocker();bool complained=false;
        for(int tick=1;tick<=ticks;tick++)
        {
            arena.Submit(1,new VerticalIntent(tick,1,0,run));
            arena.Step();
            complained|=arena.PublicStairCues().Any(c=>c.Kind==StairCueKind.Complaint);
        }
        return (start,Blocker(),complained);
    }

    [Theory]
    [InlineData(true,0)]
    [InlineData(false,0)]
    [InlineData(true,2)]
    public void WalkingIntoAPersonShovesThemAsideAndKeepsMoving(bool run,int blockerSlot)
    {
        var d=VerticalDistrict.CreateV3();
        var player=new SpatialPoint(-3,-12,0);var person=new SpatialPoint(0,-12,0);
        var arena=blockerSlot>0?Arena(d,player,person):Arena(d,player,new SpatialPoint(0,20,0),person);
        var result=Push(arena,run,blockerSlot,run?36:66);
        Assert.True(arena.PrivateFor(1).Position.X>.8f,$"player stuck at {arena.PrivateFor(1).Position.X}");
        Assert.True(Math.Abs(result.End.Z-result.Start.Z)>.5f,"moved aside");
        Assert.True(result.Complained);
    }

    [Fact]
    public void TurningWhileRunningNeverStartsAWallClimb()
    {
        var d=VerticalDistrict.CreateV3();
        var link=d.Links.First(l=>l.Kind==TraversalKind.Climb&&l.From==1&&l.Outward!=(0f,0f));
        float nx=link.Outward.X,nz=link.Outward.Z;
        var start=new SpatialPoint(link.Entry.X+nx*1.3f,link.Entry.Z+nz*1.3f,0);
        var arena=Arena(d,start,new SpatialPoint(0,20,0));
        // The heading sweeps through the wall direction without settling on it.
        for(int tick=1;tick<=8;tick++)
        {
            double a=(tick-4)*.35;
            float x=(float)(-nx*Math.Cos(a)-nz*Math.Sin(a)),z=(float)(-nz*Math.Cos(a)+nx*Math.Sin(a));
            arena.Submit(1,new VerticalIntent(tick,Math.Clamp(x,-1,1),Math.Clamp(z,-1,1),true));
            arena.Step();
            Assert.NotEqual(TraversalState.Traversing,arena.PublicSnapshot().Single(b=>b.EntityId==arena.PrivateFor(1).EntityId).Motion);
        }
    }

    [Fact]
    public void ASteadyRunAtAWallStillClimbsIt()
    {
        var d=VerticalDistrict.CreateV3();
        var link=d.Links.First(l=>l.Kind==TraversalKind.Climb&&l.From==1&&l.Outward!=(0f,0f));
        float nx=link.Outward.X,nz=link.Outward.Z;
        var start=new SpatialPoint(link.Entry.X+nx*1.3f,link.Entry.Z+nz*1.3f,0);
        var arena=Arena(d,start,new SpatialPoint(0,20,0));
        bool climbed=false;
        for(int tick=1;tick<=20&&!climbed;tick++)
        {
            arena.Submit(1,new VerticalIntent(tick,-nx,-nz,true));
            arena.Step();
            climbed=arena.PublicSnapshot().Single(b=>b.EntityId==arena.PrivateFor(1).EntityId).Motion==TraversalState.Traversing;
        }
        Assert.True(climbed);
    }
}

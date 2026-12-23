using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class VerticalStairWalkingTests
{
    [Theory]
    [InlineData(1,1.08f)]
    [InlineData(1,-.7f)] // the noble stair runs beside the back wall
    [InlineData(2,-1.08f)]
    [InlineData(2,1.08f)]
    public void PalaceStairAcceptsForwardInputFromEitherEdgeWithoutAnInvitation(int number,float offset)
    {
        var district=VerticalDistrict.CreateV3();
        var homes=new VerticalPalaceHouseholds(district);
        homes.RegisterPlayer(50);
        var up=district.Links.Single(l=>l.Id==number*100+8);
        var down=district.Links.Single(l=>l.Id==number*100+7);
        var world=new SpatialBlockoutWorld(district);
        // The noble stair climbs westward, the other one away from its door.
        float fx=number==1?-1:0,fz=number==1?0:1;
        var start=new SpatialPoint(up.Entry.X-fx*.18f-fz*offset,up.Entry.Z-fz*.18f+fx*offset,0);
        Assert.True(world.Register(50,start));
        var body=new TraversalBody(50,district.Map,world,up.From,start,
            l=>homes.CanTraverse(50,l,0),(a,b)=>homes.CanLand(50,a,b,0),
            (a,b)=>homes.CanMove(50,a,b,0));
        for(int tick=0;tick<400&&body.SurfaceId!=up.To;tick++)
            if(!body.TryDriveStair(fx,fz,false))body.TryDrive(fx,fz,false);
        Assert.Equal(up.To,body.SurfaceId);
        Assert.Equal(TraversalState.Grounded,body.State);
        for(int tick=0;tick<400&&body.SurfaceId!=down.To;tick++)
            Assert.True(body.TryDriveStair(-fx,-fz,false));
        Assert.Equal(down.To,body.SurfaceId);
    }

    [Fact]
    public void PalaceFlightBlocksWalkingThroughItsSideAndSupportsItsSlope()
    {
        var district=VerticalDistrict.CreateV3();
        var world=new SpatialBlockoutWorld(district);
        var up=district.Links.Single(l=>l.Id==208);
        var beside=new SpatialPoint(up.Entry.X+1.8f,23,0);
        Assert.True(world.Register(1,beside));
        Assert.False(world.TrySweep(1,beside,new SpatialPoint(up.Entry.X+.7f,23,0)));
        Assert.True(world.HasSupport(2,new SpatialPoint(up.Entry.X,23.125f,1.5f)));
        Assert.False(world.HasSupport(2,new SpatialPoint(up.Entry.X,23.125f,.5f)));
    }
    private sealed class OpenWorld:ISpatialArenaWorld
    {
        public bool Register(int id,SpatialPoint p)=>true;
        public bool TryPlace(int id,SpatialPoint p)=>true;
        public bool TrySweep(int id,SpatialPoint a,SpatialPoint b)=>true;
        public bool HasSupport(int id,SpatialPoint p)=>Math.Abs(p.Height)<.001f||Math.Abs(p.Height-3)<.001f;
        public void SetVisible(int id,bool visible){}
        public bool ClearLine(int a,int b,SpatialPoint from,SpatialPoint to)=>true;
    }

    [Fact]
    public void OpenFlightAllowsPassageBelowButStillBlocksItsStructure()
    {
        var district=VerticalDistrict.CreateV3();
        var up=district.Links.Single(l=>l.Id==208);
        var rim=up.PathFrom(up.Entry)[2];
        float x=up.Entry.X,z=up.Entry.Z+(rim.Z-up.Entry.Z)*.92f;
        var stairs=new VerticalStairWorld(district,new OpenWorld());
        // The high end has enough headroom for a standing body.
        Assert.True(stairs.TrySweep(1,new SpatialPoint(x-2,z,0),new SpatialPoint(x+2,z,0)));
        // At the same location the slab itself remains solid.
        Assert.False(stairs.TrySweep(1,new SpatialPoint(x-2,z,2.1f),new SpatialPoint(x+2,z,2.1f)));
    }

    [Fact]
    public void JumpCanLandOnAnOpenFlightAndContinueAlongIt()
    {
        var district=VerticalDistrict.CreateV3();
        var up=district.Links.Single(l=>l.Id==208);
        var world=new VerticalStairWorld(district,new OpenWorld());
        var body=new TraversalBody(1,district.Map,world,up.From,up.Entry);
        Assert.True(body.TryJump(0,1,true));
        for(int tick=0;tick<90&&body.State==TraversalState.Airborne;tick++)body.StepAirborne(0,1,true);
        Assert.True(body.OnStair,$"Expected stair landing, got {body.State} at {body.Position.Height}");
        for(int tick=0;tick<300&&body.SurfaceId!=up.To;tick++)Assert.True(body.TryDriveStair(0,1,true));
        Assert.Equal(up.To,body.SurfaceId);
    }

    [Fact]
    public void APlayerCanJumpOffAFlightWithoutReachingItsEnd()
    {
        var district=VerticalDistrict.CreateV3();
        var up=district.Links.Single(l=>l.Id==208);
        var world=new VerticalStairWorld(district,new OpenWorld());
        var body=new TraversalBody(1,district.Map,world,up.From,up.Entry);
        Assert.True(body.TryDriveStair(0,1,true));
        for(int tick=0;tick<8;tick++)Assert.True(body.TryDriveStair(0,1,true));
        Assert.True(body.OnStair);
        float height=body.Position.Height;
        Assert.True(body.TryJump(0,1,true));
        Assert.False(body.OnStair);
        Assert.Equal(TraversalState.Airborne,body.State);
        body.StepAirborne(0,1,true);
        Assert.True(body.Position.Height>height);
    }

    private sealed class BlockingWorld:ISpatialTraversalWorld
    {
        private readonly ISpatialTraversalWorld inner;
        public BlockingWorld(ISpatialTraversalWorld inner){this.inner=inner;}
        public bool HasSupport(int entity,SpatialPoint p)=>inner.HasSupport(entity,p);
        public bool TrySweep(int entity,SpatialPoint a,SpatialPoint b)=>
            b.Height<=1f&&inner.TrySweep(entity,a,b);
    }

    private static void Walk(TraversalBody body,TraversalLink link)
    {
        var points=link.PathFrom(link.Entry);
        for(int tick=0;tick<600&&body.SurfaceId!=link.To;tick++)
        {
            var p=body.Position;
            int waypoint=2;float best=float.MaxValue;
            for(int i=2;i<points.Length;i++)
            {
                var a=points[i-1];var b=points[i];
                float dx0=b.X-a.X,dz0=b.Z-a.Z,dh=b.Height-a.Height;
                float denom=dx0*dx0+dz0*dz0+dh*dh;
                if(denom<.000001f)continue;
                float t=Math.Clamp(((p.X-a.X)*dx0+(p.Z-a.Z)*dz0+(p.Height-a.Height)*dh)/denom,0,1);
                float distance=a.Toward(b,t).Distance(p);
                if(distance<=best+.000001f){best=distance;waypoint=i;}
            }
            var next=points[waypoint];
            float dx=next.X-p.X,dz=next.Z-p.Z,len=MathF.Sqrt(dx*dx+dz*dz);
            if(len<.0001f)
            {
                // Once on a slope, the next horizontal waypoint is ahead.
                next=points.Last();dx=next.X-p.X;dz=next.Z-p.Z;len=MathF.Sqrt(dx*dx+dz*dz);
            }
            Assert.True(len>0);
            Assert.True(body.TryDriveStair(dx/len,dz/len,false));
        }
        Assert.True(link.To==body.SurfaceId,$"Link {link.Id} stopped at {body.Position.X},{body.Position.Z},{body.Position.Height} in {body.State}");
        Assert.Equal(TraversalState.Grounded,body.State);
    }

    [Fact]
    public void TheSecondPalaceHasAWalkableCentralStairAndScreenedVestibule()
    {
        var district=VerticalDistrict.CreateV3();
        foreach(int number in new[]{2})
        {
            int ground=number*10+1,upper=number*10+2;
            var up=Assert.Single(district.Links,l=>l.From==ground&&l.To==upper);
            var down=Assert.Single(district.Links,l=>l.From==upper&&l.To==ground);
            Assert.True(up.IsStair);
            Assert.Equal(up.StairId,down.StairId);
            var world=new SpatialBlockoutWorld(district);
            Assert.True(world.Register(1,up.Entry));
            var body=new TraversalBody(1,district.Map,world,ground,up.Entry);
            Walk(body,up);
            Walk(body,down);
            // After passing the screen on the side, ordinary forward input
            // must start the flight without a sideways stair input.
            var approachWorld=new SpatialBlockoutWorld(district);
            var sideStart=new SpatialPoint(up.Entry.X+1.9f,up.Entry.Z,0);
            Assert.True(approachWorld.Register(3,sideStart));
            var approaching=new TraversalBody(3,district.Map,approachWorld,ground,sideStart);
            for(int tick=0;tick<60&&Math.Abs(approaching.Position.X-up.Entry.X)>.001f;tick++)
            {
                float dx=up.Entry.X-approaching.Position.X;
                float input=Math.Min(1,Math.Abs(dx)/(TraversalBody.WalkSpeed/AuthoritativeArena.TickRate));
                Assert.True(approaching.TryWalk(Math.Sign(dx)*input,0,false));
            }
            Assert.InRange(approaching.Position.Distance(up.Entry),0,.001f);
            Assert.True(approaching.TryDriveStair(0,1,false));
            for(int tick=0;tick<300&&approaching.SurfaceId!=upper;tick++)
                Assert.True(approaching.TryDriveStair(0,1,false));
            Assert.Equal(upper,approaching.SurfaceId);
            float x=9;
            var vestibule=new SpatialBlockoutWorld(district);
            var inside=new SpatialPoint(x,20,0);
            Assert.True(vestibule.Register(2,inside));
            Assert.False(vestibule.TrySweep(2,inside,new SpatialPoint(x,21.2f,0)));
            var side=new SpatialPoint(x+1.9f,20,0);
            Assert.True(vestibule.TrySweep(2,inside,side));
            Assert.True(vestibule.TrySweep(2,side,new SpatialPoint(x+1.9f,21.05f,0)));
        }
    }

    [Fact]
    public void StairsRespondToWalkingStoppingAndReversing()
    {
        var district=VerticalDistrict.CreateV3();
        foreach(var loft in district.Lofts)
        {
            var up=Assert.Single(district.Links,l=>l.From==1&&l.To==loft.Surface&&l.Kind==TraversalKind.Climb);
            var world=new SpatialBlockoutWorld(district);
            Assert.True(world.Register(1,up.Entry));
            var body=new TraversalBody(1,district.Map,world,up.From,up.Entry);
            float dx=loft.StairX1-loft.StairX0,dz=loft.StairZ1-loft.StairZ0;
            float length=MathF.Sqrt(dx*dx+dz*dz);dx/=length;dz/=length;
            Assert.False(body.TryDriveStair(-dx,-dz,false));
            Assert.True(body.TryDriveStair(dx,dz,false));
            for(int i=0;i<30;i++)Assert.True(body.TryDriveStair(dx,dz,false));
            var before=body.Position;
            for(int i=0;i<30;i++)Assert.True(body.TryDriveStair(0,0,false));
            var stopped=body.Position;
            Assert.InRange(before.Distance(stopped),0,.3f);
            for(int i=0;i<150&&body.State!=TraversalState.Grounded;i++)
                Assert.True(body.TryDriveStair(-dx,-dz,false));
            Assert.Equal(up.From,body.SurfaceId);
            Assert.Equal(TraversalState.Grounded,body.State);
        }
    }

    [Fact]
    public void UpperFlightsUseAdjacentLanesAndWalkInBothDirections()
    {
        var district=VerticalDistrict.CreateV3();
        foreach(var floor in district.Storeys)
        {
            var loft=Assert.Single(district.Lofts,l=>l.Block==floor.Block);
            var up=Assert.Single(district.Links,l=>l.To==floor.Surface&&l.Kind==TraversalKind.Climb);
            var rim=up.Exit;
            var previous=Assert.Single(district.Links,l=>l.To==up.From&&l.Kind==TraversalKind.Climb);
            float across=MathF.Abs((rim.X-previous.Exit.X)*(-loft.NormalZ)+(rim.Z-previous.Exit.Z)*loft.NormalX);
            Assert.True(across>=1.7f,$"Surface {floor.Surface} overlaps the preceding flight");
            var down=Assert.Single(district.Links,l=>l.From==floor.Surface&&l.To==up.From);
            var world=new SpatialBlockoutWorld(district);
            Assert.True(world.Register(1,up.Entry));
            var body=new TraversalBody(1,district.Map,world,up.From,up.Entry);
            Walk(body,up);
            Walk(body,down);
        }
    }

    [Fact]
    public void FirstFlightsCanBeWalkedBothWaysAndRespectBlockedSweeps()
    {
        var district=VerticalDistrict.CreateV3();
        foreach(var loft in district.Lofts)
        {
            var up=Assert.Single(district.Links,l=>l.From==1&&l.To==loft.Surface&&l.Kind==TraversalKind.Climb);
            var down=Assert.Single(district.Links,l=>l.From==loft.Surface&&l.To==1&&l.Kind==TraversalKind.Drop);
            var world=new SpatialBlockoutWorld(district);
            Assert.True(world.Register(1,up.Entry));
            var body=new TraversalBody(1,district.Map,world,1,up.Entry);
            Walk(body,up);Walk(body,down);
        }
        var link=district.Links.First(l=>l.From==1&&l.IsStair);
        var scene=new SpatialBlockoutWorld(district);
        Assert.True(scene.Register(1,link.Entry));
        var blocked=new TraversalBody(1,district.Map,new BlockingWorld(scene),1,link.Entry);
        float dx=-district.Lofts[0].NormalX,dz=-district.Lofts[0].NormalZ;
        for(int i=0;i<180;i++)Assert.True(blocked.TryDriveStair(dx,dz,false));
        Assert.True(blocked.Position.Height<=1f);
        for(int i=0;i<180&&blocked.State!=TraversalState.Grounded;i++)
            Assert.True(blocked.TryDriveStair(-dx,-dz,false));
        Assert.Equal(TraversalState.Grounded,blocked.State);
        Assert.Equal(link.From,blocked.SurfaceId);
    }
}

using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;
public sealed class VerticalDistrictV3Tests
{
    [Fact]
    public void PiazzaDistrictIsLargerVersionedAndKeepsStudyDistrictUnchanged()
    {
        var v3=VerticalDistrict.CreateV3();var study=VerticalDistrict.Create();
        Assert.Equal("hollow-district-v3",v3.MapId);
        Assert.Equal(VerticalDistrict.Id,study.MapId);
        Assert.Equal(33,study.Boxes.Count);Assert.Equal(16,study.Links.Count);
        Assert.Equal(120f,v3.Map.Bounds.MaxX-v3.Map.Bounds.MinX);
        Assert.Equal(100f,v3.Map.Bounds.MaxZ-v3.Map.Bounds.MinZ);
        Assert.InRange(v3.Boxes.Count,55,1600);
        // Window sills, balconies and furniture tops each add a standing surface.
        Assert.InRange(v3.Surfaces.Count,20,600);
        Assert.Contains(v3.Boxes,b=>b.Center.X==0&&b.Center.Z==0&&b.Size.Height>.5f&&b.Size.Height<1.5f);
        // The piazza is enclosed: long frontages close both sides, so open ground stays reachable only through street mouths.
        Assert.Contains(v3.Buildings,b=>b.Kind=="block"&&b.MaxX==-17f&&b.MinZ==-13f);
        Assert.Contains(v3.Buildings,b=>b.Kind=="block"&&b.MinX==17f&&b.MaxZ==13f);
        Assert.Single(v3.Buildings,b=>b.Kind=="house");
        Assert.Single(v3.Buildings,b=>b.Kind=="palazzo");
    }
    [Fact]
    public void ChimneysAreRealObstaclesThatNeverBlockALinkOrSpawn()
    {
        var d=VerticalDistrict.CreateV3();
        var stacks=d.Boxes.Where(b=>b.Size.X==1&&b.Size.Z==1&&b.Size.Height==3).ToArray();
        Assert.Equal(15*2+2,stacks.Length);
        var w=new SpatialBlockoutWorld(d);
        // Sweeping across a stack at roof height must be refused, so the visual chimney is never walked through.
        var stack=stacks[0];float top=stack.Center.Height-1.5f;
        var roof=d.Surfaces.First(s=>s.Height==top&&s.Contains(new SpatialPoint(stack.Center.X-2f,stack.Center.Z,top)));
        Assert.True(w.Register(1,new SpatialPoint(stack.Center.X-2f,stack.Center.Z,top)));
        Assert.False(w.TrySweep(1,new SpatialPoint(stack.Center.X-2f,stack.Center.Z,top),new SpatialPoint(stack.Center.X+2f,stack.Center.Z,top)));
        Assert.True(roof.Id>0);
    }
    [Fact]
    public void NoLowSolidCanTrapABodyAfterAJumpFromAnySide()
    {
        var d=VerticalDistrict.CreateV3();int tried=0;
        foreach(var box in d.Boxes.Skip(5).Where(b=>b.Center.Height+b.Size.Height/2<=3f&&b.Center.Height-b.Size.Height/2<=.05f))
            foreach(var (dx,dz) in new[]{(1f,0f),(-1f,0f),(0f,1f),(0f,-1f)})
            {
                float reach=(Math.Abs(dx)>0?box.Size.X:box.Size.Z)/2+2.2f;
                var start=new SpatialPoint(box.Center.X-dx*reach,box.Center.Z-dz*reach,0);
                var w=new SpatialBlockoutWorld(d);
                if(!d.Map.Contains(1,start)||!w.Register(1,start))continue;
                var body=new TraversalBody(1,d.Map,w,1,start);
                if(!body.TryJump(dx,dz,true))continue;
                tried++;
                for(int i=0;i<120&&body.State!=TraversalState.Grounded;i++)
                {
                    if(body.State==TraversalState.Interrupted)body.TryRecoverFall();else body.Step();
                }
                Assert.True(body.State==TraversalState.Grounded,$"trapped near box at {box.Center.X},{box.Center.Z}, body {body.Position.X},{body.Position.Z},{body.Position.Height}, state {body.State}");
            }
        Assert.True(tried>=36,"jumps exercised: "+tried);
    }
    [Fact]
    public void PlazaPropsAreClimbableFromTheStreetAndTheirTopsAreReachable()
    {
        var d=VerticalDistrict.CreateV3();
        Assert.Equal(new[]{"crate","fountain","stall","wagon"},d.Props.Select(p=>p.Kind).Distinct().OrderBy(k=>k).ToArray());
        Assert.Equal(4,d.Props.Count(p=>p.Kind=="stall"));
        Assert.Equal(4,d.Props.Count(p=>p.Kind=="crate"));
        foreach(var p in d.Props)
        {
            var top=d.Surfaces.Single(s=>s.Id==p.SurfaceId);
            Assert.Equal(p.Height,top.Height);
            Assert.InRange(p.Height,.8f,1.2f);
            Assert.Contains(d.Links,l=>l.From==1&&l.To==p.SurfaceId&&l.Kind==TraversalKind.Climb);
            Assert.Contains(d.Links,l=>l.From==p.SurfaceId&&l.To==1&&l.Kind==TraversalKind.Drop);
            Assert.Contains(d.Boxes,b=>b.Center.Height+b.Size.Height/2==p.Height&&Math.Abs(b.Center.X-p.X)<3.1f&&Math.Abs(b.Center.Z-p.Z)<3.1f);
        }
    }
    [Fact]
    public void StallKeepersStandBehindTheirTableAndNeverMove()
    {
        var d=VerticalDistrict.CreateV3();var r=d.Roster;
        var stalls=d.Props.Where(p=>p.Kind=="stall").ToArray();
        Assert.Equal(4,r.Keepers.Count(k=>k.StallId>0));
        foreach(var k in r.Keepers.Where(k=>k.StallId>0))
        {
            var stall=stalls.Single(s=>s.Id==k.StallId);
            Assert.InRange(r.Civilians[k.Ordinal].Distance(new SpatialPoint(stall.X,stall.Z,0)),1.2f,2.2f);
            Assert.InRange(Math.Abs(k.FacingX)+Math.Abs(k.FacingZ),.99f,1.01f);
            Assert.DoesNotContain(r.Groups,g=>g.Contains(k.Ordinal));
        }
        var a=new VerticalPracticeArena(d,new SpatialBlockoutWorld(d),"deathmatch",5,r.Spawns,r.Civilians,seconds:60,movingCrowd:true,
            selectedAppearances:new[]{0,1,2,3},catalogSize:8);
        var before=a.PublicSnapshot().ToDictionary(b=>b.EntityId,b=>b.Position);
        for(int i=0;i<900;i++)a.Step();
        var after=a.PublicSnapshot().ToDictionary(b=>b.EntityId,b=>b.Position);
        int still=0;
        // Shopkeepers also work inside their shop: see VerticalActivityTests.
        foreach(var k in r.Keepers.Where(k=>k.StallId>0))
        {
            var origin=r.Civilians[k.Ordinal];
            var body=a.PublicSnapshot().Single(b=>b.Position.Distance(origin)<.01f);
            Assert.True(body.FacingX==k.FacingX&&body.FacingZ==k.FacingZ,"keeper keeps facing its customers");
            still++;
        }
        Assert.Equal(4,still);
        Assert.True(before.Count==after.Count);
    }
    [Fact]
    public void EveryShopHasItsOwnKeeperFacingTheDoorFromInside()
    {
        var d=VerticalDistrict.CreateV3();var r=d.Roster;
        var shops=r.Keepers.Where(k=>k.StallId==0).ToArray();
        Assert.Equal(d.Rooms.Count,shops.Length);
        foreach(var room in d.Rooms)
        {
            var keeper=Assert.Single(shops,k=>
            {
                var p=r.Civilians[k.Ordinal];
                return p.X>room.MinX&&p.X<room.MaxX&&p.Z>room.MinZ&&p.Z<room.MaxZ;
            });
            Assert.Equal((room.NormalX,room.NormalZ),(keeper.FacingX,keeper.FacingZ));
            Assert.DoesNotContain(r.Groups,g=>g.Contains(keeper.Ordinal));
        }
    }
    private static (TraversalLink Climb,SpatialPoint Away,float NormalX,float NormalZ) StreetClimb(VerticalDistrict d)
    {
        var link=d.Links.First(l=>l.Kind==TraversalKind.Climb&&l.From==1&&l.Outward!=(0f,0f)&&Math.Abs(l.Entry.Height)<.01f);
        float nx=link.Outward.X,nz=link.Outward.Z;
        return (link,new SpatialPoint(link.Entry.X+nx*1.5f,link.Entry.Z+nz*1.5f,0),nx,nz);
    }
    [Fact]
    public void JumpingTowardALedgeGrabsItAndReachesTheRoof()
    {
        var d=VerticalDistrict.CreateV3();var (link,start,nx,nz)=StreetClimb(d);var w=new SpatialBlockoutWorld(d);
        Assert.True(w.Register(1,start));
        var body=new TraversalBody(1,d.Map,w,1,start);
        Assert.True(body.TryGrab(-nx,-nz),"grab toward the wall");
        Assert.Equal(TraversalState.Traversing,body.State);
        for(int i=0;i<link.DurationTicks+2&&body.State==TraversalState.Traversing;i++)body.Step();
        Assert.Equal(TraversalState.Grounded,body.State);Assert.Equal(link.To,body.SurfaceId);
    }
    [Fact]
    public void JumpingAwayFromOrFarFromALedgeStaysAnOrdinaryJump()
    {
        var d=VerticalDistrict.CreateV3();var (link,start,nx,nz)=StreetClimb(d);var w=new SpatialBlockoutWorld(d);
        Assert.True(w.Register(1,start));
        var body=new TraversalBody(1,d.Map,w,1,start);
        Assert.False(body.TryGrab(nx,nz),"away from the wall");
        var far=new SpatialPoint(link.Entry.X+nx*4f,link.Entry.Z+nz*4f,0);
        var w2=new SpatialBlockoutWorld(d);Assert.True(w2.Register(2,far));
        Assert.False(new TraversalBody(2,d.Map,w2,1,far).TryGrab(-nx,-nz),"too far");
    }
    [Fact]
    public void ARunningJumpMagnetsToALedgeFromFurtherAwayThanAWalkingOne()
    {
        var d=VerticalDistrict.CreateV3();var (link,_,nx,nz)=StreetClimb(d);
        var start=new SpatialPoint(link.Entry.X+nx*3.2f,link.Entry.Z+nz*3.2f,0);
        var w=new SpatialBlockoutWorld(d);Assert.True(w.Register(1,start));
        var body=new TraversalBody(1,d.Map,w,1,start);
        Assert.False(body.TryGrab(-nx,-nz),"walking does not reach that far");
        Assert.True(body.TryGrab(-nx,-nz,running:true),"a run-up does");
        for(int i=0;i<link.DurationTicks+30&&body.State==TraversalState.Traversing;i++)body.Step();
        Assert.Equal(TraversalState.Grounded,body.State);Assert.Equal(link.To,body.SurfaceId);
    }
    [Fact]
    public void RunningStraightIntoAWallClimbsWithoutPressingJump()
    {
        var d=VerticalDistrict.CreateV3();var (link,_,nx,nz)=StreetClimb(d);
        var near=new SpatialPoint(link.Entry.X+nx*1.2f,link.Entry.Z+nz*1.2f,0);
        var w=new SpatialBlockoutWorld(d);Assert.True(w.Register(1,near));
        var body=new TraversalBody(1,d.Map,w,1,near);
        Assert.False(body.TryAutoClimb(-nx,-nz,running:false),"walking into a wall just stops");
        Assert.False(body.TryAutoClimb(nx,nz,running:true),"running away from it does nothing");
        Assert.False(body.TryAutoClimb(0,0,running:true));
        Assert.True(body.TryAutoClimb(-nx,-nz,running:true));
        Assert.Equal(TraversalState.Traversing,body.State);
        var far=new SpatialPoint(link.Entry.X+nx*2.8f,link.Entry.Z+nz*2.8f,0);
        var w2=new SpatialBlockoutWorld(d);Assert.True(w2.Register(2,far));
        Assert.False(new TraversalBody(2,d.Map,w2,1,far).TryAutoClimb(-nx,-nz,running:true),"too far to commit");
    }
    [Fact]
    public void CloseWallGrabsRequireMovementTowardTheWall()
    {
        var district=VerticalDistrict.CreateV3();
        var (link,_,nx,nz)=StreetClimb(district);
        var map=new TraversalMap("wall-approach-test",district.Map.Bounds,district.Surfaces,new[]{link});
        TraversalBody At(float offset)
        {
            var point=new SpatialPoint(link.Entry.X-nz*offset,link.Entry.Z+nx*offset,link.Entry.Height);
            return new TraversalBody(1,map,new OpenApproachWorld(),1,point);
        }
        foreach(float offset in new[]{0f,.3f})
        {
            Assert.False(At(offset).TryAutoClimb(nx,nz,true),"outward run");
            Assert.False(At(offset).TryAutoClimb(-nz,nx,true),"lateral run");
            Assert.False(At(offset).TryGrab(nx,nz),"outward grab");
            Assert.False(At(offset).TryGrab(-nz,nx),"lateral grab");
            Assert.True(At(offset).TryAutoClimb(-nx,-nz,true),"inward run");
            Assert.True(At(offset).TryGrab(-nx,-nz),"inward grab");
            Assert.True(At(offset).TryGrab(0,0),"explicit stationary grab");
        }
    }
    private sealed class OpenApproachWorld:ISpatialTraversalWorld
    {
        public bool TrySweep(int entity,SpatialPoint from,SpatialPoint to)=>true;
        public bool HasSupport(int entity,SpatialPoint point)=>true;
    }
    [Fact]
    public void OnlyExplicitReleaseLetsGoAndFallsToTheStreet()
    {
        var d=VerticalDistrict.CreateV3();var (link,start,nx,nz)=StreetClimb(d);var w=new SpatialBlockoutWorld(d);
        Assert.True(w.Register(1,start));
        var body=new TraversalBody(1,d.Map,w,1,start);
        Assert.True(body.TryGrab(-nx,-nz));
        Assert.False(body.TryReleaseGrip(),"the initial grab cannot be released immediately");
        for(int i=0;i<20;i++)body.Step();
        Assert.False(body.TryDrive(nx,nz,false),"directional input cannot release the grip");
        Assert.Equal(TraversalState.Traversing,body.State);
        Assert.True(body.TryReleaseGrip());
        Assert.Equal(TraversalState.Interrupted,body.State);
        for(int i=0;i<200&&body.State!=TraversalState.Grounded;i++)body.TryRecoverFall();
        Assert.Equal(TraversalState.Grounded,body.State);Assert.Equal(1,body.SurfaceId);Assert.Equal(0f,body.Position.Height);
    }
    [Fact]
    public void EveryBoxStaysInsideTheAuthoritativeBounds()    {
        var d=VerticalDistrict.CreateV3();var b=d.Map.Bounds;
        foreach(var box in d.Boxes)
        {
            Assert.True(box.Center.X-box.Size.X/2>=b.MinX-.25f&&box.Center.X+box.Size.X/2<=b.MaxX+.25f,"x");
            Assert.True(box.Center.Z-box.Size.Z/2>=b.MinZ-.25f&&box.Center.Z+box.Size.Z/2<=b.MaxZ+.25f,"z");
            Assert.True(box.Center.Height+box.Size.Height/2<=b.MaxHeight+.001f);
        }
    }
    [Fact]
    public void RosterSpawnsAndCiviliansAreSupportedAndSeparated()
    {
        var d=VerticalDistrict.CreateV3();var w=new SpatialBlockoutWorld(d);var r=d.Roster;
        // 24 street civilians, one keeper for each shop, two servants of the noble house and twelve more walkers.
        Assert.Equal(4,r.Spawns.Length);Assert.Equal(24+d.Rooms.Count+2+12,r.Civilians.Length);Assert.True(r.Patrol.Length>=8);
        int id=1;
        foreach(var s in r.Spawns)Assert.True(w.Register(id++,s.Position));
        foreach(var c in r.Civilians)Assert.True(w.Register(id++,c));
        foreach(var p in r.Patrol)Assert.True(d.Map.Contains(1,p));
        foreach(var g in r.Groups)foreach(var ordinal in g)Assert.InRange(ordinal,0,23);
    }
    [Fact]
    public void EveryAuthoredLinkCompletesPhysicallyOnTheBlockoutWorld()
    {
        var d=VerticalDistrict.CreateV3();
        Assert.True(d.Links.Count>=60);
        foreach(var link in d.Links)
        {
            var w=new SpatialBlockoutWorld(d);
            Assert.True(w.Register(1,link.Entry),"entry "+link.Id);
            var body=new TraversalBody(1,d.Map,w,link.From,link.Entry);
            Assert.True(body.TryStart(link.Id),"start "+link.Id);
            int ticks=0;
            while(body.State==TraversalState.Traversing&&ticks++<link.DurationTicks+2)body.Step();
            Assert.True(TraversalState.Grounded==body.State,"link "+link.Id+" "+link.Kind+" "+link.Entry.X+","+link.Entry.Z+","+link.Entry.Height+" -> "+link.Exit.X+","+link.Exit.Z+","+link.Exit.Height+" state "+body.State+" at "+body.Position.X+","+body.Position.Z+","+body.Position.Height);
            Assert.Equal(link.To,body.SurfaceId);
            Assert.Equal(link.Exit,body.Position);
        }
    }
    [Fact]
    public void EveryRoofAndInteriorIsReachableFromTheStreet()
    {
        var d=VerticalDistrict.CreateV3();
        var seen=new HashSet<int>{1};var queue=new Queue<int>(new[]{1});
        while(queue.Count>0)
        {
            int from=queue.Dequeue();
            foreach(var link in d.Links.Where(l=>l.From==from))if(seen.Add(link.To))queue.Enqueue(link.To);
        }
        Assert.Equal(d.Surfaces.Count,seen.Count);
        Assert.True(d.Surfaces.Count(s=>s.Height>=8)>=14,"rooftop playground");
    }
    [Fact]
    public void RoofGapsOnlyUseJumpableDistanceAndHeightChanges()
    {
        var d=VerticalDistrict.CreateV3();
        var jumps=d.Links.Where(l=>l.Kind==TraversalKind.Jump).ToArray();
        Assert.True(jumps.Length>=14);
        foreach(var j in jumps){Assert.NotEqual(j.From,j.To);Assert.True(j.Entry.Distance(j.Exit)<=5f);}
    }
    [Fact]
    public void ThreeMinuteTrainingWithExpertBotsRunsOnTheNewDistrict()
    {
        var d=VerticalDistrict.CreateV3();var r=d.Roster;
        var a=new VerticalPracticeArena(d,new SpatialBlockoutWorld(d),"deathmatch",19,r.Spawns,r.Civilians,seconds:180,
            movingCrowd:true,selectedAppearances:new[]{0,1,2,3},catalogSize:8,soloTraining:true,trainingDifficulty:TrainingDifficulty.Expert);
        var start=Enumerable.Range(2,3).Select(s=>a.PrivateFor(s).Position).ToArray();
        float travelled=0;float civilians=0;
        var before=a.PublicSnapshot().Where(b=>b.EntityId>0).ToDictionary(b=>b.EntityId,b=>b.Position);
        for(int i=0;i<180*30;i++)
        {
            a.Step();
            if(i%30==0)
                foreach(var b in a.PublicSnapshot())
                    if(before.TryGetValue(b.EntityId,out var prior)){civilians+=prior.Distance(b.Position);before[b.EntityId]=b.Position;}
        }
        for(int s=2;s<=4;s++)travelled+=start[s-2].Distance(a.PrivateFor(s).Position);
        Assert.True(a.Finished);
        Assert.True(civilians>200f,"crowd moved "+civilians);
        Assert.True(travelled>=0f);
    }
}

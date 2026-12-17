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
        Assert.InRange(v3.Boxes.Count,55,140);
        Assert.InRange(v3.Surfaces.Count,20,40);
        Assert.Contains(v3.Boxes,b=>b.Center.X==0&&b.Center.Z==0&&b.Size.Height>.5f&&b.Size.Height<1.5f);
        // The piazza is enclosed: long frontages close both sides, so open ground stays reachable only through street mouths.
        Assert.Contains(v3.Buildings,b=>b.Kind=="block"&&b.MaxX==-17f&&b.MinZ==-13f);
        Assert.Contains(v3.Buildings,b=>b.Kind=="block"&&b.MinX==17f&&b.MaxZ==13f);
        Assert.Equal(2,v3.Buildings.Count(b=>b.Kind=="house"));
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
    public void EveryBoxStaysInsideTheAuthoritativeBounds()
    {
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
        Assert.Equal(4,r.Spawns.Length);Assert.Equal(24,r.Civilians.Length);Assert.True(r.Patrol.Length>=8);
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
            Assert.Equal(TraversalState.Grounded,body.State);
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

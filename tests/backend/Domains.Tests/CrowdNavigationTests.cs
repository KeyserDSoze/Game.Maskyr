using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class CrowdNavigationTests
{
    [Fact]
    public void ThreeHundredInitialPointsAreUniqueClearAndDeterministic()
    {
        var grid=new CrowdNavigationGrid();
        var a=grid.PlanSpawns(300,42);
        Assert.Equal(a,grid.PlanSpawns(300,42));
        Assert.Equal(300,a.Distinct().Count());
        Assert.All(a,p=>Assert.DoesNotContain(ArenaLayout.Obstacles,o=>o.Contains(p,.5f)));
        Assert.All(a,p=>Assert.DoesNotContain(ArenaLayout.Spawns,s=>Distance(p,s)<1.1));
        Assert.NotEqual(a[0],grid.PlanSpawns(300,43)[0]);
    }

    [Fact]
    public void NeighbourStepsAreOrthogonalAndAvoidExpandedObstacles()
    {
        var grid=new CrowdNavigationGrid();
        var points=grid.PlanSpawns(300,9);
        foreach(var point in points)
        {
            foreach(var neighbour in grid.Neighbours(point))
            {
                Assert.Equal(1d,Distance(point,neighbour),6);
                var midpoint=new ArenaPoint((point.X+neighbour.X)/2,(point.Z+neighbour.Z)/2);
                Assert.DoesNotContain(ArenaLayout.Obstacles,o=>o.Contains(midpoint,.45f));
            }
        }
    }

    [Fact]
    public void NavigationPrefersAlternativeToPreviouslyBlockedCell()
    {
        var grid=new CrowdNavigationGrid();
        var point=new ArenaPoint(0,-5);
        var previous=new ArenaPoint(0,-6);
        for(int i=0;i<20;i++)
            Assert.NotEqual(previous,grid.Next(point,previous,new Random(i)));
    }

    [Fact]
    public void ArenaUsesSafeNonOverlappingInitialCrowdPositions()
    {
        var a=new AuthoritativeArena(new[]{1,2,3,4},300,5,30);
        var all=a.PublicSnapshot();
        Assert.Equal(304,all.Length);
        Assert.All(all,e=>Assert.DoesNotContain(ArenaLayout.Obstacles,o=>o.Contains(new ArenaPoint(e.X,e.Z),.4f)));
        for(int i=0;i<all.Length;i++)
            for(int j=i+1;j<all.Length;j++)
                Assert.True(Distance(new ArenaPoint(all[i].X,all[i].Z),new ArenaPoint(all[j].X,all[j].Z))>=.8);
    }

    [Fact]
    public void LandmarkRoutesUseOnlyClearEdgesAndStrictlyReduceRemainingDistance()
    {
        var grid=new CrowdNavigationGrid();
        Assert.InRange(grid.LandmarkCount,4,12);
        foreach(var start in grid.PlanSpawns(300,42))
        for(int goal=0;goal<grid.LandmarkCount;goal++)
        {
            var point=start;var random=new Random(goal);
            int remaining=grid.DistanceToLandmark(point,goal);
            Assert.InRange(remaining,0,100);
            int steps=0;
            while(remaining>0)
            {
                var next=grid.NextToward(point,goal,random);
                Assert.Contains(next,grid.Neighbours(point));
                Assert.Equal(remaining-1,grid.DistanceToLandmark(next,goal));
                point=next;remaining--;steps++;
                Assert.InRange(steps,1,100);
            }
            Assert.Equal(grid.Landmark(goal),point);
            Assert.Equal(point,grid.NextToward(point,goal,random));
        }
    }

    [Fact]
    public void InvalidLandmarkIndicesAndUnreachableCellsAreExplicit()
    {
        var grid=new CrowdNavigationGrid();
        Assert.Throws<ArgumentOutOfRangeException>(()=>grid.Landmark(-1));
        Assert.Throws<ArgumentOutOfRangeException>(()=>grid.DistanceToLandmark(new ArenaPoint(0,3),grid.LandmarkCount));
        Assert.Equal(-1,grid.DistanceToLandmark(new ArenaPoint(0,0),0));
        Assert.Throws<ArgumentException>(()=>grid.NextToward(new ArenaPoint(0,0),0,new Random(1)));
    }

    [Fact]
    public void CongestionBreaksOnlyEqualProgressRouteTies()
    {
        var grid=new CrowdNavigationGrid();
        var occupancy=new CrowdCongestion();
        var start=new ArenaPoint(3,5);
        int goal=0;
        var point=grid.PlanSpawns(300,42).First(p=>grid.DistanceToLandmark(p,goal)>0&&
            grid.Neighbours(p).Count(n=>grid.DistanceToLandmark(n,goal)==grid.DistanceToLandmark(p,goal)-1)>1);
        var alternatives=grid.Neighbours(point).Where(n=>grid.DistanceToLandmark(n,goal)==grid.DistanceToLandmark(point,goal)-1).ToArray();
        foreach(var crowded in alternatives.Skip(1))
            occupancy.Add(new ArenaEntity(1,0,crowded.X,crowded.Z,0,1,0,true));
        for(int seed=0;seed<20;seed++)
            Assert.Equal(alternatives[0],grid.NextToward(point,goal,new Random(seed),occupancy));
        Assert.Equal(grid.DistanceToLandmark(point,goal)-1,grid.DistanceToLandmark(alternatives[0],goal));
        Assert.True(grid.DistanceToLandmark(start,goal)>0);
    }

    private static double Distance(ArenaPoint a,ArenaPoint b)=>Math.Sqrt(Math.Pow(a.X-b.X,2)+Math.Pow(a.Z-b.Z,2));

    [Fact]
    public void LivePublicSmokePrefersSafeAdjacentEdgeAndExpiredSmokeDoesNotDetour()
    {
        var grid=new CrowdNavigationGrid();
        var point=new ArenaPoint(0,-5);var preferred=new ArenaPoint(0,-4);
        var previous=new ArenaPoint(0,-6);
        ArenaSmoke[] clouds=[new(1,0,-3.5f,1,1000)];
        var alternative=grid.NextAvoidingSmoke(point,preferred,previous,clouds,999);
        Assert.Contains(alternative,grid.Neighbours(point));
        Assert.NotEqual(preferred,alternative);
        Assert.False(ArenaLayout.SegmentTouchesCircle(point,alternative,new ArenaPoint(0,-3.5f),1));
        Assert.Equal(preferred,grid.NextAvoidingSmoke(point,preferred,previous,clouds,1000));
        Assert.Equal(preferred,grid.NextAvoidingSmoke(point,preferred,previous,[],999));
    }

    [Fact]
    public void WithinSmokeDetourReducesExposureAndIsDeterministic()
    {
        var grid=new CrowdNavigationGrid();
        var point=new ArenaPoint(0,-5);var preferred=new ArenaPoint(0,-4);
        ArenaSmoke[] clouds=[new(1,0,-4.75f,2,1000)];
        var result=grid.NextAvoidingSmoke(point,preferred,point,clouds,10);
        Assert.Equal(new ArenaPoint(0,-6),result);
        Assert.Equal(result,grid.NextAvoidingSmoke(point,preferred,point,clouds,10));
        Assert.Throws<ArgumentException>(()=>grid.NextAvoidingSmoke(point,new ArenaPoint(8,8),point,clouds,10));
    }


    [Fact]
    public void AllocationFreeRouteChoiceMatchesOrderedReferenceWithIdenticalSeed()
    {
        var grid=new CrowdNavigationGrid();var occupancy=new CrowdCongestion();
        var points=grid.PlanSpawns(300,9);
        foreach(var p in points.Take(120))occupancy.Add(p,true);
        var actualRandom=new Random(104);var referenceRandom=new Random(104);
        foreach(var point in points)
        for(int goal=0;goal<grid.LandmarkCount;goal++)
        {
            int distance=grid.DistanceToLandmark(point,goal);
            if(distance==0){Assert.Equal(point,grid.NextToward(point,goal,actualRandom,occupancy));continue;}
            var options=grid.Neighbours(point).Where(p=>grid.DistanceToLandmark(p,goal)==distance-1).ToArray();
            int least=options.Min(occupancy.Count);
            options=options.Where(p=>occupancy.Count(p)==least).ToArray();
            Assert.Equal(options[referenceRandom.Next(options.Length)],grid.NextToward(point,goal,actualRandom,occupancy));
        }
    }

    [Fact]
    public void NearestClearCellUsesStableTieOrderingAndRejectsNonFiniteInput()
    {
        var grid=new CrowdNavigationGrid();
        Assert.Equal(new ArenaPoint(0,-5),grid.Nearest(new ArenaPoint(.5f,-5)));
        Assert.Equal(new ArenaPoint(-1,-5),grid.Nearest(new ArenaPoint(-.5f,-5)));
        Assert.Equal(new ArenaPoint(0,-5),grid.Nearest(new ArenaPoint(.2f,-5.1f)));
        var aroundFountain=grid.Nearest(new ArenaPoint(0,0));
        Assert.DoesNotContain(ArenaLayout.Obstacles,o=>o.Contains(aroundFountain,.5f));
        Assert.NotEmpty(grid.Neighbours(aroundFountain));
        Assert.Throws<ArgumentOutOfRangeException>(()=>grid.Nearest(new ArenaPoint(float.NaN,0)));
        Assert.Throws<ArgumentOutOfRangeException>(()=>grid.Nearest(new ArenaPoint(0,float.PositiveInfinity)));
        Assert.Equal(new ArenaPoint(0f,-0f),new ArenaPoint(-0f,0f));
        Assert.Equal(new ArenaPoint(0f,-0f).GetHashCode(),new ArenaPoint(-0f,0f).GetHashCode());
    }

}

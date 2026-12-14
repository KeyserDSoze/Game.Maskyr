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

    private static double Distance(ArenaPoint a,ArenaPoint b)=>Math.Sqrt(Math.Pow(a.X-b.X,2)+Math.Pow(a.Z-b.Z,2));
}

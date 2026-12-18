using Game.Maskyr.UnrealWorker;
using Maskyr.Rules;
using Xunit;

namespace Game.Maskyr.Domains.Tests;

public sealed class UnrealArenaWorldTests
{
    [Fact]
    public void SharedLayoutIsPassedInMetresAndActualNativeMovementIsAuthoritative()
    {
        var native=new Fake();
        using var world=new UnrealArenaWorld(native);
        Assert.Equal(ArenaLayout.Obstacles.Length,native.Boxes.Count);
        Assert.Equal(2.8f,native.Boxes[0].Width);
        world.Register(1,new ArenaPoint(0,5));
        native.Actual=new ArenaPoint(.25f,5);
        Assert.Equal(native.Actual,world.Move(1,new ArenaPoint(0,5),new ArenaPoint(.5f,5)));
        Assert.Equal(new ArenaPoint(.5f,5),native.Desired);
    }

    [Fact]
    public void NativeBlockedAndFailureAreDistinctAndNeverFallBack()
    {
        var native=new Fake();
        using var world=new UnrealArenaWorld(native);
        world.Register(1,new ArenaPoint(0,5));
        native.Status=1;
        Assert.False(world.TryPlace(1,new ArenaPoint(1,5)));
        Assert.False(world.ClearLine(1,1,new ArenaPoint(0,5),new ArenaPoint(1,5)));
        native.Status=-1;
        Assert.Throws<InvalidOperationException>(()=>world.TryPlace(1,new ArenaPoint(1,5)));
        Assert.Throws<InvalidOperationException>(()=>world.ClearLine(1,1,new ArenaPoint(0,5),new ArenaPoint(1,5)));
    }

    [Fact]
    public void RejectsUnknownIdsInvalidCoordinatesAndInvalidNativePositions()
    {
        var native=new Fake();
        using var world=new UnrealArenaWorld(native);
        world.Register(1,new ArenaPoint(0,5));
        Assert.Throws<InvalidOperationException>(()=>world.Register(1,new ArenaPoint(0,5)));
        Assert.Throws<ArgumentOutOfRangeException>(()=>world.TryPlace(1,new ArenaPoint(float.NaN,0)));
        Assert.Throws<InvalidOperationException>(()=>world.SetVisible(2,false));
        native.Actual=new ArenaPoint(float.PositiveInfinity,5);
        Assert.Throws<InvalidOperationException>(()=>world.Move(1,new ArenaPoint(0,5),new ArenaPoint(1,5)));
    }

    [Fact]
    public void VersionAndLifetimeAreChecked()
    {
        var wrong=new Fake {Version=3};
        Assert.Throws<NotSupportedException>(()=>new UnrealArenaWorld(wrong));
        Assert.Equal(0,wrong.Begins);
        var native=new Fake();
        var world=new UnrealArenaWorld(native);
        world.Dispose();world.Dispose();
        Assert.Equal(1,native.Ends);
        Assert.Throws<ObjectDisposedException>(()=>world.Register(1,new ArenaPoint(0,5)));
    }

    [Fact]
    public void NativeCallsCannotMoveToAnotherManagedThread()
    {
        var native=new Fake();
        using var world=new UnrealArenaWorld(native);
        Exception? error=null;
        var thread=new Thread(()=>error=Record.Exception(()=>world.Register(1,new ArenaPoint(0,5))));
        thread.Start();thread.Join();
        Assert.IsType<InvalidOperationException>(error);
    }

    [Fact]
    public void NativeWorldAuditsEveryAuthoredCellAndUndirectedEdgeBeforeAnyActor()
    {
        var native=new Fake();
        using var world=new UnrealArenaWorld(native);
        var grid=new CrowdNavigationGrid();
        var cells=grid.Cells();
        int edges=cells.Sum(p=>grid.Neighbours(p).Length)/2;
        Assert.Equal(cells.Length+edges,native.StaticQueries.Count);
        Assert.Equal(cells.Length,world.NavigationAudit.Cells);
        Assert.Equal(edges,world.NavigationAudit.Edges);
        Assert.Equal(native.StaticQueries.Count,native.StaticQueries.Distinct().Count());
        foreach(var cell in cells)Assert.Contains((cell,cell),native.StaticQueries);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void DisagreementOrNativeFaultStopsStartupAndReleasesWorld(int status)
    {
        var native=new Fake {StaticStatus=status};
        Assert.Throws<InvalidOperationException>(()=>new UnrealArenaWorld(native));
        Assert.Equal(1,native.Ends);
        Assert.Single(native.StaticQueries);
    }

    private sealed class Fake:IUnrealWorldApi
    {
        public int Version{get;set;}=2;
        public int Begins,Ends,Status,StaticStatus;
        public readonly List<(ArenaPoint From,ArenaPoint To)> StaticQueries=new();
        public readonly List<ArenaObstacle> Boxes=new();
        public ArenaPoint Actual,Desired;
        public int StaticClear(ArenaPoint from,ArenaPoint to)
        {StaticQueries.Add((from,to));return StaticStatus;}
        public int Begin(){Begins++;return 0;}
        public int End(){Ends++;return 0;}
        public int AddBox(ArenaObstacle box){Boxes.Add(box);return 0;}
        public int Register(int id,ArenaPoint point)=>0;
        public int Move(int id,ArenaPoint from,ArenaPoint desired,out ArenaPoint actual)
        {Desired=desired;actual=Actual;return Status;}
        public int Place(int id,ArenaPoint point)=>Status;
        public int Visible(int id,bool visible)=>Status;
        public int Line(int actor,int victim,ArenaPoint from,ArenaPoint to)=>Status;
    }
}

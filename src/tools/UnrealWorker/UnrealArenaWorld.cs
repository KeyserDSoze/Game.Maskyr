using Maskyr.Rules;

namespace Game.Maskyr.UnrealWorker;

// Engine-neutral port. Protocol metres; native code converts to centimetres.
// Status 0=success, 1=blocked, negative=fault.
internal interface IUnrealWorldApi
{
    int Version{get;}
    int Begin();
    int End();
    int AddBox(ArenaObstacle box);
    int StaticClear(ArenaPoint from,ArenaPoint to);
    int Register(int id,ArenaPoint point);
    int Move(int id,ArenaPoint from,ArenaPoint desired,out ArenaPoint actual);
    int Place(int id,ArenaPoint point);
    int Visible(int id,bool visible);
    int Line(int actor,int victim,ArenaPoint from,ArenaPoint to);
}

internal sealed class UnrealArenaWorld:IArenaWorld,IDisposable
{
    private readonly IUnrealWorldApi api;
    private readonly int thread=Environment.CurrentManagedThreadId;
    private readonly HashSet<int> ids=new();
    private bool disposed;
    public (int Cells,int Edges) NavigationAudit{get;}

    public UnrealArenaWorld(IUnrealWorldApi api)
    {
        this.api=api;
        if(api.Version!=2)throw new NotSupportedException("Unreal world ABI mismatch.");
        Require(api.Begin());
        try
        {
            foreach(var box in ArenaLayout.Obstacles)Require(api.AddBox(box));
            NavigationAudit=AuditStaticGraph();
        }
        catch {api.End();throw;}
    }

    private (int Cells,int Edges) AuditStaticGraph()
    {
        var grid=new CrowdNavigationGrid();
        var cells=grid.Cells();int edges=0;
        foreach(var cell in cells)
        {
            Require(api.StaticClear(cell,cell));
            foreach(var next in grid.Neighbours(cell))
            {
                if(next.X<cell.X||(next.X==cell.X&&next.Z<=cell.Z))continue;
                Require(api.StaticClear(cell,next));edges++;
            }
        }
        return (cells.Length,edges);
    }

    private void Check()
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        if(Environment.CurrentManagedThreadId!=thread)throw new InvalidOperationException("Unreal world thread mismatch.");
    }
    private void Known(int id)
    {
        Check();
        if(!ids.Contains(id))throw new InvalidOperationException("Unknown native actor.");
    }
    private static bool Valid(ArenaPoint p)=>p.X>=-12.01f&&p.X<=12.01f&&p.Z>=-10.01f&&p.Z<=10.01f;
    private static void Point(ArenaPoint p)
    {
        if(!Valid(p))throw new ArgumentOutOfRangeException(nameof(p));
    }
    private static void Require(int status)
    {
        if(status!=0)throw new InvalidOperationException("Native world operation failed.");
    }
    private static bool Allowed(int status)=>status switch
    {
        0=>true,1=>false,_=>throw new InvalidOperationException("Native world query failed.")
    };

    public void Register(int id,ArenaPoint point)
    {
        Check();Point(point);
        if(id<=0||ids.Count>=SceneBridgeCodec.MaxCrowd+8||ids.Contains(id))
            throw new InvalidOperationException("Invalid native actor registration.");
        Require(api.Register(id,point));ids.Add(id);
    }
    public ArenaPoint Move(int id,ArenaPoint from,ArenaPoint desired)
    {
        Known(id);Point(from);Point(desired);
        Require(api.Move(id,from,desired,out var actual));
        if(!Valid(actual))throw new InvalidOperationException("Invalid native movement result.");
        return actual;
    }
    public bool TryPlace(int id,ArenaPoint point)
    {Known(id);Point(point);return Allowed(api.Place(id,point));}
    public void SetVisible(int id,bool visible)
    {Known(id);Require(api.Visible(id,visible));}
    public bool ClearLine(int actor,int victim,ArenaPoint from,ArenaPoint to)
    {Known(actor);Known(victim);Point(from);Point(to);return Allowed(api.Line(actor,victim,from,to));}

    public void Dispose()
    {
        if(disposed)return;
        Check();disposed=true;ids.Clear();Require(api.End());
    }
}

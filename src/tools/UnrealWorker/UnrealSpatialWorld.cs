using Maskyr.Rules;

namespace Game.Maskyr.UnrealWorker;

// Independent ABI version; status 0=success, 1=blocked, negative=fault.
internal interface IUnrealSpatialApi
{
    int Version{get;}
    int Begin();
    int End();
    int AddBox(SpatialBox box);
    int Register(int id,SpatialPoint p);
    int Place(int id,SpatialPoint p);
    int Sweep(int id,SpatialPoint a,SpatialPoint b);
    int Support(int id,SpatialPoint p);
    int Visible(int id,bool v);
    int Line(int a,int b,SpatialPoint p,SpatialPoint q);
}
internal sealed class UnrealSpatialWorld:ISpatialArenaWorld,IDisposable
{
    private readonly IUnrealSpatialApi api;
    private readonly SpatialBounds bounds;
    private readonly int owner=Environment.CurrentManagedThreadId;
    private readonly HashSet<int> ids=new();
    private bool disposed;
    public UnrealSpatialWorld(IUnrealSpatialApi api,VerticalDistrict district)
    {
        this.api=api;
        bounds=district.Map.Bounds;
        if(api.Version!=1)throw new NotSupportedException("Unreal spatial ABI mismatch.");
        Require(api.Begin());
        try{foreach(var box in district.Boxes)Require(api.AddBox(box));}
        catch{api.End();throw;}
    }
    private void Check()
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        if(owner!=Environment.CurrentManagedThreadId)throw new InvalidOperationException("Native spatial thread mismatch.");
    }
    private void Known(int id)
    {Check();if(!ids.Contains(id))throw new InvalidOperationException("Unknown spatial body.");}
    private void Point(SpatialPoint p)
    {if(!bounds.Contains(p))throw new ArgumentOutOfRangeException(nameof(p));}
    private static void Require(int status)
    {if(status!=0)throw new InvalidOperationException("Native spatial operation failed.");}
    private static bool Allowed(int status)=>status switch
    {0=>true,1=>false,_=>throw new InvalidOperationException("Native spatial query failed.")};
    public bool Register(int entity,SpatialPoint p)
    {
        Check();Point(p);
        if(entity<=0||ids.Count>=308||ids.Contains(entity))throw new ArgumentException("Invalid body registration.");
        if(!Allowed(api.Register(entity,p)))return false;
        ids.Add(entity);return true;
    }
    public bool TryPlace(int entity,SpatialPoint p){Known(entity);Point(p);return Allowed(api.Place(entity,p));}
    public bool TrySweep(int entity,SpatialPoint a,SpatialPoint b)
    {Known(entity);Point(a);Point(b);return Allowed(api.Sweep(entity,a,b));}
    public bool HasSupport(int entity,SpatialPoint p)
    {Known(entity);Point(p);return Allowed(api.Support(entity,p));}
    public void SetVisible(int entity,bool v){Known(entity);Require(api.Visible(entity,v));}
    public bool ClearLine(int actor,int candidate,SpatialPoint a,SpatialPoint b)
    {Known(actor);Known(candidate);Point(a);Point(b);return Allowed(api.Line(actor,candidate,a,b));}
    public void Dispose()
    {if(disposed)return;Check();disposed=true;ids.Clear();Require(api.End());}
}

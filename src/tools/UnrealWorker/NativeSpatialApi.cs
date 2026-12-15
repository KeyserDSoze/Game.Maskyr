using System.Runtime.InteropServices;
using Maskyr.Rules;
namespace Game.Maskyr.UnrealWorker;

internal sealed class NativeSpatialApi:IUnrealSpatialApi
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int Simple();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int Box(float x,float z,float h,float w,float d,float height);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int Point(int id,float x,float z,float h);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int Motion(int id,float x,float z,float h,float tx,float tz,float th);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int Trace(int id,int target,float x,float z,float h,float tx,float tz,float th);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int Visibility(int id,int visible);
    private readonly Simple abi,begin,end;
    private readonly Box box;
    private readonly Point register,place,support;
    private readonly Motion sweep;
    private readonly Trace line;
    private readonly Visibility visible;
    public NativeSpatialApi(nint module)
    {
        T Bind<T>(string name) where T:Delegate=>Marshal.GetDelegateForFunctionPointer<T>(NativeLibrary.GetExport(module,name));
        abi=Bind<Simple>("Maskyr_SpatialABI");
        if(abi()!=1)throw new NotSupportedException("Spatial ABI mismatch.");
        begin=Bind<Simple>("Maskyr_SpatialBegin");end=Bind<Simple>("Maskyr_End");
        box=Bind<Box>("Maskyr_SpatialAddBox");register=Bind<Point>("Maskyr_SpatialRegister");
        place=Bind<Point>("Maskyr_SpatialPlace");support=Bind<Point>("Maskyr_SpatialSupport");
        sweep=Bind<Motion>("Maskyr_SpatialSweep");line=Bind<Trace>("Maskyr_SpatialLine");visible=Bind<Visibility>("Maskyr_SpatialVisible");
    }
    public int Version=>abi();
    public int Begin()=>begin();
    public int End()=>end();
    public int AddBox(SpatialBox b)=>box(b.Center.X,b.Center.Z,b.Center.Height,b.Size.X,b.Size.Z,b.Size.Height);
    public int Register(int id,SpatialPoint p)=>register(id,p.X,p.Z,p.Height);
    public int Place(int id,SpatialPoint p)=>place(id,p.X,p.Z,p.Height);
    public int Support(int id,SpatialPoint p)=>support(id,p.X,p.Z,p.Height);
    public int Sweep(int id,SpatialPoint a,SpatialPoint b)=>sweep(id,a.X,a.Z,a.Height,b.X,b.Z,b.Height);
    public int Line(int a,int b,SpatialPoint p,SpatialPoint q)=>line(a,b,p.X,p.Z,p.Height,q.X,q.Z,q.Height);
    public int Visible(int id,bool v)=>visible(id,v?1:0);
}

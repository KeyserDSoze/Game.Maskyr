using System.Runtime.InteropServices;
using Maskyr.Rules;

namespace Game.Maskyr.UnrealWorker;

// Experimental Windows host for a source-built UE-as-a-library target.
// Main thread owns initialization, world calls, tick and shutdown.
// Never unload/reinitialize an engine after initialization was attempted.
internal sealed class NativeUnrealApi:IUnrealWorldApi,IDisposable
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int Simple();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int Box(float x,float z,float width,float depth,float height);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int Position(int id,float x,float z);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int Movement(int id,float x,float z,float dx,float dz,out float ax,out float az);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int Visibility(int id,int visible);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int Trace(int actor,int victim,float x,float z,float tx,float tz);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl,CharSet=CharSet.Unicode)]
    private delegate int Init(nint instance,nint window,[MarshalAs(UnmanagedType.LPWStr)] string commandLine);

    private readonly Simple version,begin,end,tick,shutdown;
    private readonly Box box;
    private readonly Position register,place;
    private readonly Movement move;
    private readonly Visibility visible;
    private readonly Trace line;
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int StaticQuery(float x,float z,float tx,float tz);
    private readonly StaticQuery staticClear;
    private readonly nint window;
    private bool disposed;
    public NativeSpatialApi? Spatial{get;}

    public NativeUnrealApi(string library,string project,bool spatial=false)
    {
        if(!OperatingSystem.IsWindows()||!Environment.Is64BitProcess)
            throw new PlatformNotSupportedException("Embedded Unreal requires Win64.");
        library=Path.GetFullPath(library);project=Path.GetFullPath(project);
        if(!File.Exists(library)||!File.Exists(project)||!project.EndsWith(".uproject",StringComparison.OrdinalIgnoreCase))
            throw new FileNotFoundException("Unreal library or project missing.");
        if(project.Contains('"'))throw new ArgumentException("Invalid project path.");
        nint module=NativeLibrary.Load(library);
        T Bind<T>(string name) where T:Delegate=>Marshal.GetDelegateForFunctionPointer<T>(NativeLibrary.GetExport(module,name));
        Init init;
        try
        {
            version=Bind<Simple>("Maskyr_ABI");
            begin=Bind<Simple>("Maskyr_Begin");end=Bind<Simple>("Maskyr_End");
            box=Bind<Box>("Maskyr_AddBox");register=Bind<Position>("Maskyr_Register");
            move=Bind<Movement>("Maskyr_Move");place=Bind<Position>("Maskyr_Place");
            visible=Bind<Visibility>("Maskyr_Visible");line=Bind<Trace>("Maskyr_Line");
            init=Bind<Init>("UELibrary_InitW");tick=Bind<Simple>("UELibrary_Tick");shutdown=Bind<Simple>("UELibrary_Shutdown");
            staticClear=Bind<StaticQuery>("Maskyr_StaticClear");
            if(version()!=2)throw new NotSupportedException("Unreal world ABI mismatch.");
            if(spatial)Spatial=new NativeSpatialApi(module);
        }
        catch {NativeLibrary.Free(module);throw;}
        var instance=GetModuleHandleW(null);
        window=CreateWindowExW(0,"STATIC","Maskyr embedded worker",0,0,0,1,1,0,0,instance,0);
        if(window==0){NativeLibrary.Free(module);throw new InvalidOperationException("Native host window creation failed.");}
        try
        {
            if(init(instance,window,"\""+project+"\" /Engine/Maps/Entry -game -nullrhi -nosound -unattended -NoSplash")!=0)
                throw new InvalidOperationException("Unreal library initialization failed.");
            Pump();
        }
        catch {DestroyWindow(window);throw;}
    }

    public int Version=>version();
    public int Begin()=>begin();
    public int End()=>end();
    public int AddBox(ArenaObstacle b)=>box(b.X,b.Z,b.Width,b.Depth,b.Height);
    public int StaticClear(ArenaPoint p,ArenaPoint t)=>staticClear(p.X,p.Z,t.X,t.Z);
    public int Register(int id,ArenaPoint p)=>register(id,p.X,p.Z);
    public int Move(int id,ArenaPoint p,ArenaPoint d,out ArenaPoint actual)
    {
        int result=move(id,p.X,p.Z,d.X,d.Z,out float x,out float z);
        actual=new ArenaPoint(x,z);return result;
    }
    public int Place(int id,ArenaPoint p)=>place(id,p.X,p.Z);
    public int Visible(int id,bool v)=>visible(id,v?1:0);
    public int Line(int a,int v,ArenaPoint p,ArenaPoint t)=>line(a,v,p.X,p.Z,t.X,t.Z);
    public void Pump()
    {
        if(tick()!=0)throw new InvalidOperationException("Unreal engine tick failed.");
    }
    public void Dispose()
    {
        if(disposed)return;
        disposed=true;
        try {if(shutdown()!=0)throw new InvalidOperationException("Unreal shutdown failed.");}
        finally {DestroyWindow(window);}
    }
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    private static extern nint GetModuleHandleW(string? module);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    private static extern nint CreateWindowExW(uint exStyle,string cls,string name,uint style,int x,int y,int width,int height,nint parent,nint menu,nint instance,nint param);
    [DllImport("user32.dll",ExactSpelling=true)]
    [return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyWindow(nint hwnd);
}

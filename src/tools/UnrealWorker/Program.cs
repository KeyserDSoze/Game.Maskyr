using System.Net;
using System.Net.Sockets;
using System.Text;
using Game.Maskyr.UnrealWorker;
using Maskyr.Rules;

// One OS process per match. Intentionally synchronous on the entry thread:
// awaiting socket IO must never move engine calls to a thread-pool thread.
try
{
    static string Required(string name)=>Environment.GetEnvironmentVariable(name)
        ??throw new InvalidOperationException("Missing worker configuration.");
    if(args.Length>0)
    {
        if(args is ["--vertical-worker",var mode,var seedText]&&int.TryParse(seedText,out int seed)&&int.TryParse(Required("MASKYR_SCENE_PORT"),out int verticalPort))
        {
            VerticalWorker.Run(Required("MASKYR_UNREAL_LIBRARY"),Required("MASKYR_UNREAL_PROJECT"),verticalPort,Required("MASKYR_SCENE_KEY"),mode,seed,
                Required("MASKYR_VERTICAL_APPEARANCES").Split(',').Select(v=>int.Parse(v,System.Globalization.CultureInfo.InvariantCulture)).ToArray(),
                int.Parse(Required("MASKYR_VERTICAL_APPEARANCE_LIMIT"),System.Globalization.CultureInfo.InvariantCulture),
                int.Parse(Required("MASKYR_VERTICAL_CATALOG_SIZE"),System.Globalization.CultureInfo.InvariantCulture));
            return 0;
        }
        if(args is ["--spatial-match-probe"])
        {
            using var engine=new NativeUnrealApi(Required("MASKYR_UNREAL_LIBRARY"),Required("MASKYR_UNREAL_PROJECT"),spatial:true);
            var district=VerticalDistrict.Create();
            using var spatialWorld=new UnrealSpatialWorld(engine.Spatial??throw new InvalidOperationException("Missing spatial ABI."),district);
            var evidence=VerticalStudyScenario.Run(district,spatialWorld,engine.Pump);
            Console.WriteLine($"MASKYR_SPATIAL_MATCH_PROBE_OK ticks={evidence.Ticks} jumpPeak={evidence.JumpPeak:F3}");
            return 0;
        }
        if(args is ["--spatial-probe"])
        {
            using var engine=new NativeUnrealApi(Required("MASKYR_UNREAL_LIBRARY"),Required("MASKYR_UNREAL_PROJECT"),spatial:true);
            var district=VerticalDistrict.Create();
            using var spatialWorld=new UnrealSpatialWorld(engine.Spatial??throw new InvalidOperationException("Missing spatial ABI."),district);
            foreach(int house in new[]{1,2})
            {
                var links=district.Links.Where(l=>l.Id/100==house).ToArray();
                var climb=links.Single(l=>l.Id%100==3);
                if(!spatialWorld.Register(house,climb.Entry))throw new InvalidOperationException("Spatial spawn blocked.");
                var body=new TraversalBody(house,district.Map,spatialWorld,climb.From,climb.Entry);
                foreach(int routeKind in new[]{3,5,7})
                {
                    var link=links.Single(l=>l.Id%100==routeKind);
                    if(!body.TryStart(link.Id))throw new InvalidOperationException("Spatial link unavailable.");
                    for(int i=0;i<link.DurationTicks;i++){engine.Pump();body.Step();}
                    if(body.State!=TraversalState.Grounded||!body.Position.Equals(link.Exit))
                        throw new InvalidOperationException("Spatial route obstructed.");
                }
                for(int i=0;i<60;i++){engine.Pump();if(!body.TryWalk(0,-1,false))throw new InvalidOperationException("Interior route blocked.");}
                var door=links.Single(l=>l.Id%100==2);
                if(!body.TryStart(door.Id))throw new InvalidOperationException("Exit unavailable.");
                for(int i=0;i<door.DurationTicks;i++){engine.Pump();body.Step();}
                if(body.State!=TraversalState.Grounded||body.SurfaceId!=1)throw new InvalidOperationException("Exit blocked.");
                spatialWorld.SetVisible(house,false);
            }
            Console.WriteLine("MASKYR_SPATIAL_PROBE_OK houses=2 routes=8");
            return 0;
        }
        if(args.Length==1&&args[0]=="--probe")
        {
            using var engine=new NativeUnrealApi(Required("MASKYR_UNREAL_LIBRARY"),Required("MASKYR_UNREAL_PROJECT"));
            UnrealProbe.Collision(engine);
            return 0;
        }
        if(args.Length==2&&args[0]=="--benchmark"&&int.TryParse(args[1],out int count)&&count is 100 or 200 or 300)
        {
            using var engine=new NativeUnrealApi(Required("MASKYR_UNREAL_LIBRARY"),Required("MASKYR_UNREAL_PROJECT"));
            UnrealProbe.Benchmark(engine,count);
            return 0;
        }
        throw new ArgumentException("Unsupported worker arguments.");
    }
    if(!int.TryParse(Required("MASKYR_SCENE_PORT"),out int port)||port is <1 or >65535)
        throw new InvalidOperationException("Invalid private scene endpoint.");
    string key=Required("MASKYR_SCENE_KEY");
    if(key.Length!=64||!key.All(Uri.IsHexDigit))throw new InvalidOperationException("Invalid handshake.");
    using var client=new TcpClient {NoDelay=true};
    client.Connect(IPAddress.Loopback,port);
    using var stream=client.GetStream();
    void Send(byte[] packet)=>SceneBridgeCodec.WritePacketAsync(stream,packet,CancellationToken.None).GetAwaiter().GetResult();
    byte[] Receive()=>SceneBridgeCodec.ReadPacketAsync(stream,CancellationToken.None).GetAwaiter().GetResult();
    Send(Encoding.ASCII.GetBytes(key));
    var start=SceneBridgeCodec.DecodeStart(Receive());
    using var native=new NativeUnrealApi(Required("MASKYR_UNREAL_LIBRARY"),Required("MASKYR_UNREAL_PROJECT"));
    using var world=new UnrealArenaWorld(native);
    var arena=new AuthoritativeArena(new[]{1,2,3,4},start.Crowd,start.Seed,start.Seconds,world,start.Mode,start.Loadouts);
    Send(SceneBridgeCodec.EncodeSnapshot(SceneBridgeFrame.Capture(arena)));
    while(!arena.Finished)
    {
        foreach(var input in SceneBridgeCodec.DecodeInputs(Receive()))arena.Submit(input.Slot,input.Input);
        native.Pump();
        arena.Step();
        Send(SceneBridgeCodec.EncodeSnapshot(SceneBridgeFrame.Capture(arena)));
    }
    return 0;
}
catch(Exception)
{
    Console.Error.WriteLine("Maskyr embedded Unreal worker stopped on a transport or native simulation error.");
    return 1;
}

using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Maskyr.Rules;

namespace Game.Maskyr.UnrealWorker;

// Explicitly selected experimental native process; no managed fallback.
internal static class VerticalWorker
{
    internal static void Run(string library,string project,int port,string key,string mode,int seed,int[] selected,int appearanceLimit,int catalogSize=4)
    {
        if(port<1||port>65535||key.Length!=64||!key.All(Uri.IsHexDigit)||!PracticeModeCatalog.Supports(mode))
            throw new ArgumentException("Invalid vertical worker configuration.");
        using var socket=new TcpClient{NoDelay=true};
        socket.Connect(IPAddress.Loopback,port);
        using var stream=socket.GetStream();
        void Send(byte[] packet)=>SceneBridgeCodec.WritePacketAsync(stream,packet,CancellationToken.None).GetAwaiter().GetResult();
        byte[] Receive()=>SceneBridgeCodec.ReadPacketAsync(stream,CancellationToken.None).GetAwaiter().GetResult();
        Send(Encoding.ASCII.GetBytes(key));
        using var engine=new NativeUnrealApi(library,project,spatial:true);
        var district=VerticalDistrict.CreatePiazza();
        using var world=new UnrealSpatialWorld(engine.Spatial??throw new InvalidOperationException("Missing spatial ABI."),district);
        var arena=new VerticalPracticeArena(district,world,mode,seed,
            district.Seats(seed),district.Roster.Civilians,movingCrowd:true,selectedAppearances:selected,appearanceLimit:appearanceLimit,catalogSize:catalogSize);
        var options=new JsonSerializerOptions{IncludeFields=true,IgnoreReadOnlyProperties=true};
        void Snapshot()=>Send(JsonSerializer.SerializeToUtf8Bytes(new {version=1,tick=arena.Tick,remainingMs=arena.RemainingMs,
            entities=arena.PublicSnapshot(),cues=arena.PublicStairCues(),movables=arena.PublicMovables(),doors=arena.OpenDoors(),moves=arena.PublicMoves(),own=Enumerable.Range(1,4).Select(arena.PrivateFor).ToArray(),
            city=arena.PublicCityEvent() is { } city?new{kind=city.Kind,since=city.Since,line=city.Line,x=city.At.X,z=city.At.Z}:null},options));
        Snapshot();
        var detached=new HashSet<int>();
        while(!arena.Finished)
        {
            foreach(var command in VerticalBridge.Decode(Receive()))
            {
                if(command.Detach){detached.Add(command.Slot);arena.Detach(command.Slot);}
                else if(!detached.Contains(command.Slot))arena.Submit(command.Slot,command.Intent);
            }
            engine.Pump();arena.Step();Snapshot();
        }
    }
}

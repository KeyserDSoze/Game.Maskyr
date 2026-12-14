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

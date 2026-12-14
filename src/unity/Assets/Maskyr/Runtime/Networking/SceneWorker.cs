using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Maskyr.Rules;
using UnityEngine;

namespace Maskyr.Networking
{
    // Dedicated scene only. Connects outward to a private per-match loopback endpoint.
    // All Unity calls execute on the captured Unity synchronization context.
    public sealed class SceneWorker:MonoBehaviour
    {
        private CancellationTokenSource lifetime;
        private TcpClient connection;
        private async void Start()
        {
            Application.runInBackground=true;
            Application.targetFrameRate=120;
            lifetime=new CancellationTokenSource();
            int exit=0;
            try {await Run(lifetime.Token);}
            catch(OperationCanceledException) when(lifetime.IsCancellationRequested){}
            catch(Exception){exit=1;Debug.LogError("Maskyr scene worker stopped on a transport or simulation error.");}
            finally
            {
                connection?.Dispose();
                if(Application.isBatchMode)Application.Quit(exit);
                else enabled=false;
            }
        }
        private async Task Run(CancellationToken ct)
        {
            if(!int.TryParse(Environment.GetEnvironmentVariable("MASKYR_SCENE_PORT"),out int port)||port<1||port>65535)
                throw new InvalidOperationException("Missing private scene endpoint.");
            string key=Environment.GetEnvironmentVariable("MASKYR_SCENE_KEY");
            if(string.IsNullOrEmpty(key)||key.Length!=64)throw new InvalidOperationException("Missing scene handshake.");
            connection=new TcpClient {NoDelay=true};
            using(ct.Register(()=>connection.Close()))
            {
                await connection.ConnectAsync(IPAddress.Loopback,port);
                var stream=connection.GetStream();
                await SceneBridgeCodec.WritePacketAsync(stream,System.Text.Encoding.ASCII.GetBytes(key),ct);
                var start=SceneBridgeCodec.DecodeStart(await SceneBridgeCodec.ReadPacketAsync(stream,ct));
                using(var world=new UnityArenaWorld(transform))
                {
                    var arena=new AuthoritativeArena(new[]{1,2,3,4},start.Crowd,start.Seed,start.Seconds,world,start.Mode,start.Loadouts);
                    await SceneBridgeCodec.WritePacketAsync(stream,SceneBridgeCodec.EncodeSnapshot(SceneBridgeFrame.Capture(arena)),ct);
                    while(!arena.Finished&&!ct.IsCancellationRequested)
                    {
                        var inputs=SceneBridgeCodec.DecodeInputs(await SceneBridgeCodec.ReadPacketAsync(stream,ct));
                        foreach(var input in inputs)arena.Submit(input.Slot,input.Input);
                        arena.Step();
                        await SceneBridgeCodec.WritePacketAsync(stream,SceneBridgeCodec.EncodeSnapshot(SceneBridgeFrame.Capture(arena)),ct);
                    }
                }
            }
        }
        private void OnDestroy(){lifetime?.Cancel();connection?.Close();}
    }
}

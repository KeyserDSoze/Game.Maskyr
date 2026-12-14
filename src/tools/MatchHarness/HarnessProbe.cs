using System.Net.WebSockets;
using System.Text.Json;

namespace Game.Maskyr.MatchHarness;

// Local process-level smoke client. Tickets arrive through stdin, never argv or logs.
internal static class HarnessProbe
{
    private sealed record Request(Guid MatchId,string[] Tickets,string Mode="deathmatch");
    private static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web);

    public static async Task RunAsync()
    {
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(100));
        var ct=timeout.Token;
        var request=JsonSerializer.Deserialize<Request>(await Console.In.ReadToEndAsync(ct),Json);
        if(request is null||request.MatchId==Guid.Empty||request.Tickets.Length!=4)
            throw new InvalidOperationException("Invalid probe input.");
        var port=int.TryParse(Environment.GetEnvironmentVariable("Harness__Port"),out var value)?value:8090;
        var url=new Uri($"ws://127.0.0.1:{port}/match/{request.MatchId}");
        var sockets=new List<ClientWebSocket>();
        try
        {
            for(int i=0;i<4;i++)
            {
                var socket=new ClientWebSocket();
                sockets.Add(socket);
                await socket.ConnectAsync(url,ct);
                await Send(socket,new{version=1,ticket=request.Tickets[i]},ct);
                if(i==0)
                {
                    await Until(socket,f=>State(f)=="waiting",ct);
                    using var replay=new ClientWebSocket();
                    await replay.ConnectAsync(url,ct);
                    await Send(replay,new{version=1,ticket=request.Tickets[0]},ct);
                    var close=await replay.ReceiveAsync(new ArraySegment<byte>(new byte[4096]),ct);
                    Require(close.MessageType==WebSocketMessageType.Close,"Consumed ticket was replayed.");
                }
            }
            var frames=await Task.WhenAll(sockets.Select(s=>Until(s,f=>State(f)=="running",ct)));
            var identities=frames.Select(f=>f.GetProperty("self").GetProperty("entityId").GetInt32()).ToArray();
            Require(identities.Distinct().Count()==4,"Private identities must be distinct.");
            foreach(var frame in frames)
            {
                Require(frame.GetProperty("mode").GetString()==request.Mode,"Mode not pinned to allocation.");
                var self=frame.GetProperty("self");
                int target=self.GetProperty("targetAppearance").GetInt32();
                Require((request.Mode=="assassinate"||request.Mode=="manhunt")?target==-1:target>=0&&target<4,"Invalid mode target hint.");
                long contract=self.GetProperty("contractRemainingMs").GetInt64();
                Require(request.Mode=="wanted"?contract>0&&contract<=30000:contract==0,"Invalid contract timer.");
                if(request.Mode=="manhunt")
                {
                    int team=self.GetProperty("team").GetInt32();
                    Require(team>=1&&team<=2&&self.GetProperty("round").GetInt32()==1&&
                        self.GetProperty("hunter").GetBoolean()==(team==1),"Invalid initial team role.");
                }
                var entities=frame.GetProperty("entities");
                Require(entities.GetArrayLength()==28,"Unexpected crowd size.");
                foreach(var e in entities.EnumerateArray())
                    Require(!e.TryGetProperty("slot",out _)&&!e.TryGetProperty("role",out _)&&
                        !e.TryGetProperty("playerId",out _)&&!e.TryGetProperty("targetAppearance",out _)&&
                        !e.TryGetProperty("team",out _)&&!e.TryGetProperty("hunter",out _),
                        "Public snapshot exposed private fields.");
            }
            var before=frames[0].GetProperty("self").GetProperty("x").GetSingle();
            await Send(sockets[0],new{version=1,sequence=1,x=1,z=0,strike=false},ct);
            await Until(sockets[0],f=>State(f)=="running"&&
                f.GetProperty("self").GetProperty("acknowledgedSequence").GetInt32()==1&&
                f.GetProperty("self").GetProperty("x").GetSingle()>before,ct);
            await Send(sockets[0],new{version=1,sequence=2,x=0,z=0,strike=false,ability=2},ct);
            var cast=await Until(sockets[0],f=>State(f)=="running"&&
                f.GetProperty("self").GetProperty("smokeCooldownMs").GetInt64()>0&&
                f.GetProperty("smoke").GetArrayLength()==1,ct);
            int effect=cast.GetProperty("smoke")[0].GetProperty("effectId").GetInt32();
            var observer=await Until(sockets[1],f=>State(f)=="running"&&
                f.GetProperty("smoke").GetArrayLength()==1&&f.GetProperty("smoke")[0].GetProperty("effectId").GetInt32()==effect,ct);
            Require(observer.GetProperty("self").GetProperty("smokeCooldownMs").GetInt64()==0,
                "Another player received the caster's cooldown.");
            Require(!observer.GetProperty("smoke")[0].TryGetProperty("owner",out _),"Smoke exposed its owner.");
            await sockets[0].CloseOutputAsync(WebSocketCloseStatus.NormalClosure,"probe",ct);
            await Until(sockets[1],f=>State(f)=="aborted",ct);
            var terminalClose=await sockets[1].ReceiveAsync(new ArraySegment<byte>(new byte[4096]),ct);
            Require(terminalClose.MessageType==WebSocketMessageType.Close,"Expected close after terminal snapshot.");
            await sockets[1].CloseOutputAsync(WebSocketCloseStatus.NormalClosure,"ack",ct);
            Console.WriteLine("Four real sockets: admission, consumed-ticket replay rejection, private state, movement, ownerless smoke and disconnect passed.");
        }
        finally
        {
            foreach(var socket in sockets){socket.Abort();socket.Dispose();}
        }
    }

    private static void Require(bool condition,string error)
    {if(!condition)throw new InvalidOperationException(error);}
    private static string? State(JsonElement frame)=>frame.GetProperty("state").GetString();
    private static Task Send(ClientWebSocket socket,object message,CancellationToken ct)=>
        socket.SendAsync(new ArraySegment<byte>(JsonSerializer.SerializeToUtf8Bytes(message)),WebSocketMessageType.Text,true,ct);
    private static async Task<JsonElement> Until(ClientWebSocket socket,Func<JsonElement,bool> predicate,CancellationToken ct)
    {
        var buffer=new byte[65536];
        while(true)
        {
            int used=0;WebSocketReceiveResult result;
            do
            {
                Require(used<buffer.Length,"Snapshot too large.");
                result=await socket.ReceiveAsync(new ArraySegment<byte>(buffer,used,buffer.Length-used),ct);
                Require(result.MessageType==WebSocketMessageType.Text,"Socket closed unexpectedly.");
                used+=result.Count;
            }while(!result.EndOfMessage);
            using var json=JsonDocument.Parse(buffer.AsMemory(0,used));
            if(predicate(json.RootElement))return json.RootElement.Clone();
        }
    }
}

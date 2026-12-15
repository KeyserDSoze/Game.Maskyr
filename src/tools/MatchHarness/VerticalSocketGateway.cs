using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Game.Maskyr.MatchHarness;
internal sealed class VerticalSocketGateway(IMatchAdmissionClient admission,VerticalDirectory directory)
{
    private readonly SemaphoreSlim capacity=new(64,64);
    private sealed record Hello(int Version,string Ticket,string? Catalog=null,string? Character=null);
    private static readonly JsonSerializerOptions Wire=new(JsonSerializerDefaults.Web)
    {PropertyNameCaseInsensitive=false,UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow,
        MaxDepth=4,RespectRequiredConstructorParameters=true,AllowDuplicateProperties=false};
    private static readonly UTF8Encoding Utf8=new(false,true);
    internal async Task RunAsync(HttpContext context,Guid matchId)
    {
        if(!capacity.Wait(0)){context.Response.StatusCode=503;return;}
        try
        {
            using var socket=await context.WebSockets.AcceptWebSocketAsync();
            using var stop=CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted);
            (VerticalRoom Room,VerticalPeer Peer)? attached=null;
            Task? read=null,write=null;
            try
            {
                var buffer=new byte[2048];
                using(var handshake=CancellationTokenSource.CreateLinkedTokenSource(stop.Token))
                {
                    handshake.CancelAfter(TimeSpan.FromSeconds(10));
                    var size=await SocketGateway.Receive(socket,buffer,handshake.Token);
                    var hello=size is null?null:JsonSerializer.Deserialize<Hello>(buffer.AsSpan(0,size.Value),Wire);
                    if(hello?.Version==2&&hello.Ticket is {Length:64} token&&token.All(Uri.IsHexDigit)&&directory.AcceptsCatalog(hello.Catalog,hello.Character))
                    {
                        var accepted=await admission.AdmitVerticalAsync(matchId,token,handshake.Token);
                        if(accepted is not null&&accepted.MatchId==matchId)attached=directory.Attach(accepted,hello.Catalog,hello.Character);
                    }
                }
                if(attached is not { } pair)
                {
                    using var reject=new CancellationTokenSource(TimeSpan.FromSeconds(1));
                    await socket.CloseOutputAsync(WebSocketCloseStatus.PolicyViolation,"admission rejected",reject.Token);
                    return;
                }
                read=Read(socket,pair.Room,pair.Peer,buffer,stop.Token);
                write=Write(socket,pair.Peer,stop.Token);
                var first=await Task.WhenAny(read,write);
                await first;
                if(first==read){pair.Room.Detach(pair.Peer);await write.WaitAsync(TimeSpan.FromSeconds(3),stop.Token);}
                if(socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
                {
                    using var closing=new CancellationTokenSource(TimeSpan.FromSeconds(1));
                    await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure,"closed",closing.Token);
                }
                if(first==write)
                {
                    try{await read.WaitAsync(TimeSpan.FromSeconds(3),stop.Token);}
                    catch(TimeoutException){socket.Abort();}
                }
            }
            catch(Exception e) when(e is IOException or WebSocketException or JsonException or InvalidDataException or OperationCanceledException or TimeoutException or HttpRequestException or DecoderFallbackException){}
            finally
            {
                if(attached is { } pair)pair.Room.Detach(pair.Peer);
                stop.Cancel();socket.Abort();
                try{await Task.WhenAll(read??Task.CompletedTask,write??Task.CompletedTask);}
                catch(Exception e) when(e is IOException or WebSocketException or JsonException or InvalidDataException or OperationCanceledException or DecoderFallbackException){}
            }
        }
        finally{capacity.Release();}
    }
    private static async Task Read(WebSocket socket,VerticalRoom room,VerticalPeer peer,byte[] buffer,CancellationToken ct)
    {
        var window=System.Diagnostics.Stopwatch.StartNew();int count=0;
        while(true)
        {
            var size=await SocketGateway.Receive(socket,buffer,ct);if(size is null)return;
            if(window.ElapsedMilliseconds>=1000){window.Restart();count=0;}
            if(++count>90||!VerticalIntentWire.TryDecode(Utf8.GetString(buffer,0,size.Value),out var input))
                throw new InvalidDataException("Invalid vertical input.");
            room.Submit(peer,input);
        }
    }
    private static async Task Write(WebSocket socket,VerticalPeer peer,CancellationToken ct)
    {
        await foreach(var frame in peer.Frames.Reader.ReadAllAsync(ct))
        {
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(3));
            await socket.SendAsync(new ArraySegment<byte>(frame),WebSocketMessageType.Text,true,timeout.Token);
        }
    }
}

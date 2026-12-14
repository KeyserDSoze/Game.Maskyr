using System.Net.WebSockets;
using System.Text.Json;
using System.Text.Json.Serialization;
using Maskyr.Rules;

namespace Game.Maskyr.MatchHarness;

internal sealed class SocketGateway(IMatchAdmissionClient admission,MatchDirectory directory)
{
    private readonly SemaphoreSlim capacity=new(64,64);
    private static readonly JsonSerializerOptions Wire=new(JsonSerializerDefaults.Web)
    {
        IncludeFields=true,PropertyNameCaseInsensitive=false,
        UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow,MaxDepth=8
    };
    private sealed record Hello(int Version,string? Ticket);
    private sealed record Input(int Version,int Sequence,float X,float Z,bool Strike);

    public async Task RunAsync(HttpContext context,Guid matchId)
    {
        if(!capacity.Wait(0)){context.Response.StatusCode=503;return;}
        try
        {
            using var socket=await context.WebSockets.AcceptWebSocketAsync();
            using var linked=CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted);
            (MatchRoom Room,MatchPeer Peer)? attached=null;
            try
            {
                using(var handshake=CancellationTokenSource.CreateLinkedTokenSource(linked.Token))
                {
                    handshake.CancelAfter(TimeSpan.FromSeconds(10));
                    var message=await Receive(socket,handshake.Token);
                    var hello=message is null?null:JsonSerializer.Deserialize<Hello>(message,Wire);
                    if(hello?.Version==1&&hello.Ticket is {Length:64} token&&token.All(Uri.IsHexDigit))
                    {
                        var accepted=await admission.AdmitAsync(matchId,token,handshake.Token);
                        if(accepted is not null&&accepted.MatchId==matchId)
                            attached=directory.Attach(accepted);
                    }
                }
                if(attached is not { } pair)
                {
                    await socket.CloseOutputAsync(WebSocketCloseStatus.PolicyViolation,"admission rejected",linked.Token);
                    return;
                }
                var read=ReadInputs(socket,pair.Room,pair.Peer,linked.Token);
                var write=WriteFrames(socket,pair.Peer,linked.Token);
                await Task.WhenAny(read,write);
                pair.Room.Detach(pair.Peer);
                linked.Cancel();
                await Task.WhenAll(read,write);
            }
            catch(Exception error) when(error is OperationCanceledException or WebSocketException or JsonException or
                InvalidDataException or HttpRequestException)
            {
                // No token, request payload or exception detail is logged.
            }
            finally
            {
                if(attached is { } pair)pair.Room.Detach(pair.Peer);
                if(socket.State==WebSocketState.Open||socket.State==WebSocketState.CloseReceived)
                {
                    using var closing=new CancellationTokenSource(TimeSpan.FromSeconds(1));
                    try{await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure,"closed",closing.Token);}
                    catch(Exception error) when(error is OperationCanceledException or WebSocketException){socket.Abort();}
                }
            }
        }
        finally{capacity.Release();}
    }

    private static async Task ReadInputs(WebSocket socket,MatchRoom room,MatchPeer peer,CancellationToken ct)
    {
        var window=System.Diagnostics.Stopwatch.StartNew();
        int count=0;
        while(!ct.IsCancellationRequested)
        {
            var data=await Receive(socket,ct);
            if(data is null)return;
            if(window.ElapsedMilliseconds>=1000){window.Restart();count=0;}
            if(++count>90)throw new InvalidDataException("Input rate exceeded.");
            var input=JsonSerializer.Deserialize<Input>(data,Wire);
            if(input is null||input.Version!=1)throw new InvalidDataException("Invalid input protocol.");
            room.Submit(peer,new ArenaInput(input.Sequence,input.X,input.Z,input.Strike));
        }
    }

    private static async Task WriteFrames(WebSocket socket,MatchPeer peer,CancellationToken ct)
    {
        await foreach(var frame in peer.Frames.Reader.ReadAllAsync(ct))
        {
            var bytes=JsonSerializer.SerializeToUtf8Bytes(frame,Wire);
            using var send=CancellationTokenSource.CreateLinkedTokenSource(ct);
            send.CancelAfter(TimeSpan.FromSeconds(3));
            await socket.SendAsync(new ArraySegment<byte>(bytes),WebSocketMessageType.Text,true,send.Token);
        }
    }

    private static async Task<byte[]?> Receive(WebSocket socket,CancellationToken ct)
    {
        var buffer=new byte[2048];
        int used=0;
        while(true)
        {
            if(used==buffer.Length)throw new InvalidDataException("Frame too large.");
            var result=await socket.ReceiveAsync(new ArraySegment<byte>(buffer,used,buffer.Length-used),ct);
            if(result.MessageType==WebSocketMessageType.Close)return null;
            if(result.MessageType!=WebSocketMessageType.Text)throw new InvalidDataException("Text frames required.");
            used+=result.Count;
            if(result.EndOfMessage)return buffer[..used];
        }
    }
}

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
        UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow,MaxDepth=8,
        RespectRequiredConstructorParameters=true,AllowDuplicateProperties=false
    };
    private const int MessageLimit=2048,FragmentLimit=32;
    private sealed record Hello(int Version,string? Ticket);
    private sealed record Input(int Version,int Sequence,float X,float Z,bool Strike,int Ability=0);

    public Task RunAsync(HttpContext context,Guid matchId)=>RunAsync(context,matchId,async(id,ticket,ct)=>
    {
        var accepted=await admission.AdmitAsync(id,ticket,ct);
        if(accepted is null||accepted.MatchId!=id)return null;
        var attached=directory.Attach(accepted);
        return attached is { } pair?((ISocketRoom)pair.Room,pair.Peer):null;
    });

    public Task RunRankedAsync(HttpContext context,Guid matchId,RankedMatchDirectory ranked)=>
        RunAsync(context,matchId,ranked.AttachAsync);

    private async Task RunAsync(HttpContext context,Guid matchId,
        Func<Guid,string,CancellationToken,Task<(ISocketRoom Room,MatchPeer Peer)?>> attach)
    {
        if(!capacity.Wait(0)){context.Response.StatusCode=503;return;}
        try
        {
            using var socket=await context.WebSockets.AcceptWebSocketAsync();
            using var linked=CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted);
            (ISocketRoom Room,MatchPeer Peer)? attached=null;
            Task? read=null,write=null;
            var receiveBuffer=new byte[MessageLimit];
            try
            {
                using(var handshake=CancellationTokenSource.CreateLinkedTokenSource(linked.Token))
                {
                    handshake.CancelAfter(TimeSpan.FromSeconds(10));
                    var length=await Receive(socket,receiveBuffer,handshake.Token);
                    var hello=length is null?null:JsonSerializer.Deserialize<Hello>(receiveBuffer.AsSpan(0,length.Value),Wire);
                    if(hello?.Version==1&&hello.Ticket is {Length:64} token&&token.All(Uri.IsHexDigit))
                        attached=await attach(matchId,token,handshake.Token);
                }
                if(attached is not { } pair)
                {
                    await socket.CloseOutputAsync(WebSocketCloseStatus.PolicyViolation,"admission rejected",linked.Token);
                    return;
                }
                read=ReadInputs(socket,pair.Room,pair.Peer,receiveBuffer,linked.Token);
                write=WriteFrames(socket,pair.Peer,linked.Token);
                var first=await Task.WhenAny(read,write);
                if(first==read)
                {
                    // A client close releases the room and completes its outbound channel.
                    await read;
                    pair.Room.Detach(pair.Peer);
                    await write.WaitAsync(TimeSpan.FromSeconds(3),linked.Token);
                    await CloseOutput(socket);
                }
                else
                {
                    // Writer completion means the terminal snapshot has been sent.
                    // Do not cancel ReceiveAsync yet: cancellation aborts ManagedWebSocket
                    // and can reset TCP before the terminal frame/close arrives.
                    await write;
                    pair.Room.Detach(pair.Peer);
                    await CloseOutput(socket);
                    try {await read.WaitAsync(TimeSpan.FromSeconds(3),linked.Token);}
                    catch(TimeoutException){socket.Abort();}
                }
            }
            catch(Exception error) when(error is OperationCanceledException or WebSocketException or JsonException or
                InvalidDataException or HttpRequestException or TimeoutException or IOException)
            {
                // No token, request payload or exception detail is logged.
            }
            finally
            {
                if(attached is { } pair)pair.Room.Detach(pair.Peer);
                if(write is null||write.IsCompleted)await CloseOutput(socket);
                linked.Cancel();
                if((read is not null&&!read.IsCompleted)||(write is not null&&!write.IsCompleted))socket.Abort();
                try {await Task.WhenAll(read??Task.CompletedTask,write??Task.CompletedTask);}
                catch(Exception error) when(error is OperationCanceledException or WebSocketException or JsonException or
                    InvalidDataException or HttpRequestException or IOException){ }
            }
        }
        finally{capacity.Release();}
    }

    private static async Task CloseOutput(WebSocket socket)
    {
        if(socket.State!=WebSocketState.Open&&socket.State!=WebSocketState.CloseReceived)return;
        using var closing=new CancellationTokenSource(TimeSpan.FromSeconds(1));
        try{await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure,"closed",closing.Token);}
        catch(Exception error) when(error is OperationCanceledException or WebSocketException or IOException){socket.Abort();}
    }

    private static async Task ReadInputs(WebSocket socket,ISocketRoom room,MatchPeer peer,byte[] buffer,CancellationToken ct)
    {
        var window=System.Diagnostics.Stopwatch.StartNew();
        int count=0;
        while(!ct.IsCancellationRequested)
        {
            var length=await Receive(socket,buffer,ct);
            if(length is null)return;
            if(window.ElapsedMilliseconds>=1000){window.Restart();count=0;}
            if(++count>90)throw new InvalidDataException("Input rate exceeded.");
            var input=JsonSerializer.Deserialize<Input>(buffer.AsSpan(0,length.Value),Wire);
            if(input is null||input.Version!=1)throw new InvalidDataException("Invalid input protocol.");
            room.Submit(peer,new ArenaInput(input.Sequence,input.X,input.Z,input.Strike,input.Ability));
        }
    }

    internal static string EncodeFrame(SnapshotFrame frame)=>JsonSerializer.Serialize(frame,Wire);

    private static async Task WriteFrames(WebSocket socket,MatchPeer peer,CancellationToken ct)
    {
        await foreach(var frame in peer.Frames.Reader.ReadAllAsync(ct))
        {
            if(socket.State!=WebSocketState.Open)return;
            var bytes=System.Text.Encoding.UTF8.GetBytes(EncodeFrame(frame));
            using var send=CancellationTokenSource.CreateLinkedTokenSource(ct);
            send.CancelAfter(TimeSpan.FromSeconds(3));
            await socket.SendAsync(new ArraySegment<byte>(bytes),WebSocketMessageType.Text,true,send.Token);
        }
    }

    private static async Task<int?> Receive(WebSocket socket,byte[] buffer,CancellationToken ct)
    {
        int used=0,fragments=0;
        CancellationTokenSource? deadline=null;
        try
        {
            while(true)
            {
                if(used==buffer.Length||fragments>=FragmentLimit)
                    throw new InvalidDataException("Message limit exceeded.");
                var result=await socket.ReceiveAsync(new ArraySegment<byte>(buffer,used,buffer.Length-used),deadline?.Token??ct);
                fragments++;
                if(result.MessageType==WebSocketMessageType.Close)return null;
                if(result.MessageType!=WebSocketMessageType.Text)throw new InvalidDataException("Text frames required.");
                used+=result.Count;
                if(result.EndOfMessage)
                {
                    if(used==0)throw new InvalidDataException("Empty message.");
                    return used;
                }
                // Idle connections may wait for a new message. Once a partial
                // message arrives, bound completion time including empty fragments.
                if(deadline is null)
                {
                    deadline=CancellationTokenSource.CreateLinkedTokenSource(ct);
                    deadline.CancelAfter(TimeSpan.FromSeconds(2));
                }
            }
        }
        finally{deadline?.Dispose();}
    }
}

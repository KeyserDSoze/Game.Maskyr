using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Maskyr.Rules;

namespace Game.Maskyr.MatchHarness;

// An exclusive offline-development host: no admission API, database, progression, or ranked services.
internal static class SoloTrainingHost
{
    internal sealed record Hello(int Version,string Ticket,string? Catalog=null,string? Character=null,bool Delta=false);
    internal static readonly JsonSerializerOptions Wire=new(JsonSerializerDefaults.Web)
    {PropertyNameCaseInsensitive=false,UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow,
        MaxDepth=4,RespectRequiredConstructorParameters=true,AllowDuplicateProperties=false};
    private static readonly UTF8Encoding Utf8=new(false,true);
    internal static async Task RunAsync(string[] args)
    {
        if(args.Length!=6||!int.TryParse(args[1],out int port)||port is <1024 or >65535||
           !Guid.TryParseExact(args[2],"D",out var match)||!int.TryParse(args[4],out int seed)||
           !int.TryParse(args[5],out int limit))throw new ArgumentException("Invalid solo training arguments.");
        string key=Environment.GetEnvironmentVariable("MASKYR_TRAINING_KEY")??"";
        Environment.SetEnvironmentVariable("MASKYR_TRAINING_KEY",null);
        var session=new SoloTrainingSession(match,key,args[3],seed,limit);
        var builder=WebApplication.CreateBuilder(Array.Empty<string>());
        builder.WebHost.ConfigureKestrel(o=>o.Listen(IPAddress.Loopback,port));
        var app=builder.Build();
        string origin=$"http://127.0.0.1:{port}";
        app.Use(async(context,next)=>
        {
            if(context.Connection.RemoteIpAddress is not { } address||!IPAddress.IsLoopback(address)||
                !string.Equals(context.Request.Host.Value,$"127.0.0.1:{port}",StringComparison.Ordinal))
            {context.Response.StatusCode=400;return;}
            context.Response.Headers.CacheControl="no-store";
            context.Response.Headers["Referrer-Policy"]="no-referrer";
            context.Response.Headers["X-Content-Type-Options"]="nosniff";
            context.Response.Headers["Content-Security-Policy"]="default-src 'self'; connect-src 'self' ws://127.0.0.1:"+port+"; frame-ancestors 'none'; base-uri 'none'";
            await next();
        });
        app.UseWebSockets(new WebSocketOptions{KeepAliveInterval=TimeSpan.FromSeconds(15)});
        app.MapGet("/health/training",()=>Results.Ok(new{matchId=match,mode=session.Mode,catalog="social-v2"}));
        app.MapGet("/training/layout",()=>Results.Bytes(VerticalStudyExport.LayoutPiazza(),"application/json"));
        app.MapGet("/training/result",(HttpContext context)=>
        {
            var auth=context.Request.Headers.Authorization.ToString();
            var result=auth.StartsWith("Bearer ",StringComparison.Ordinal)?session.Result(auth[7..]):null;
            return result is null?Results.NotFound():Results.Ok(result);
        });
        app.MapGet("/",()=>Asset("index.html","text/html; charset=utf-8"));
        app.MapGet("/training.js",()=>Asset("training.js","text/javascript; charset=utf-8"));
        app.MapGet("/training.css",()=>Asset("training.css","text/css; charset=utf-8"));
        app.MapGet("/vertical/match/{matchId:guid}",async(HttpContext context,Guid matchId)=>
        {
            if(!context.WebSockets.IsWebSocketRequest||
               (context.Request.Headers.TryGetValue("Origin",out var actual)&&actual.ToString()!=origin))
            {context.Response.StatusCode=400;return;}
            await ServeAsync(context,hello=>(hello.Character==null||hello.Character==session.Character)&&session.TryClaim(matchId,hello.Ticket)?session:null);
        });
        await app.RunAsync();
    }
    internal static async Task ServeAsync(HttpContext context,Func<Hello,SoloTrainingSession?> claim,Action<Guid>? release=null)
    {
            using var socket=await context.WebSockets.AcceptWebSocketAsync();
            using var stop=CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted);
            Task? reader=null;
            SoloTrainingSession? session=null;
            VerticalFrameDelta? delta=null;
            try
            {
                var buffer=new byte[2048];
                using(var handshake=CancellationTokenSource.CreateLinkedTokenSource(stop.Token))
                {
                    handshake.CancelAfter(TimeSpan.FromSeconds(10));
                    var size=await SocketGateway.Receive(socket,buffer,handshake.Token);
                    var hello=size is null?null:JsonSerializer.Deserialize<Hello>(buffer.AsSpan(0,size.Value),Wire);
                    if(hello?.Version!=2||hello.Catalog!="social-v2"||(session=claim(hello)) is null)
                    {
                        await socket.CloseOutputAsync(WebSocketCloseStatus.PolicyViolation,"training admission rejected",handshake.Token);
                        return;
                    }
                    if(hello.Delta)delta=new();
                }
                using var sessionStop=session.Cancelled.Register(stop.Cancel);
                stop.Token.ThrowIfCancellationRequested();
                var initial=session.Initial();
                await Send(socket,delta?.Next(initial)??initial,stop.Token);
                var playing=session;
                reader=Read(socket,intent=>playing.Offer(intent),buffer,stop.Token);
                using var timer=new PeriodicTimer(TimeSpan.FromSeconds(1d/30));
                while(!reader.IsCompleted&&!session.Finished&&await timer.WaitForNextTickAsync(stop.Token))
                {
                    var frame=session.Advance();
                    await Send(socket,delta?.Next(frame)??frame,stop.Token);
                }
                if(socket.State==WebSocketState.Open||socket.State==WebSocketState.CloseReceived)
                {
                    using var closing=new CancellationTokenSource(TimeSpan.FromSeconds(2));
                    await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure,"training ended",closing.Token);
                    // Aborting now can reset the connection while the client still has the final frame unread.
                    await reader.WaitAsync(closing.Token);
                }
            }
            catch(Exception e) when(e is IOException or WebSocketException or JsonException or InvalidDataException or OperationCanceledException or DecoderFallbackException){}
            finally
            {
                stop.Cancel();socket.Abort();
                if(reader is not null)try{await reader;}catch(Exception e) when(e is IOException or WebSocketException or InvalidDataException or OperationCanceledException or DecoderFallbackException){}
                if(session!=null)release?.Invoke(session.MatchId);
            }
    }
    // A seat in a room match: the room keeps the clock, the socket carries this player's frames and commands.
    internal static async Task ServeRoomAsync(HttpContext context,TrainingRooms rooms,Guid match)
    {
        using var socket=await context.WebSockets.AcceptWebSocketAsync();
        using var stop=CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted);
        Task? reader=null;
        RoomSeat? seat=null;
        VerticalFrameDelta? delta=null;
        try
        {
            var buffer=new byte[2048];
            using(var handshake=CancellationTokenSource.CreateLinkedTokenSource(stop.Token))
            {
                handshake.CancelAfter(TimeSpan.FromSeconds(10));
                var size=await SocketGateway.Receive(socket,buffer,handshake.Token);
                var hello=size is null?null:JsonSerializer.Deserialize<Hello>(buffer.AsSpan(0,size.Value),Wire);
                if(hello?.Version!=2||hello.Catalog!="social-v2"||(seat=rooms.Attach(match,hello.Ticket,hello.Character)) is null)
                {
                    await socket.CloseOutputAsync(WebSocketCloseStatus.PolicyViolation,"training admission rejected",handshake.Token);
                    return;
                }
                if(hello.Delta)delta=new();
            }
            var joined=seat;
            reader=Read(socket,intent=>rooms.Offer(joined,intent),buffer,stop.Token);
            // A player who closes while the room waits has no frames to notice it by.
            _=reader.ContinueWith(_=>stop.Cancel(),CancellationToken.None,TaskContinuationOptions.ExecuteSynchronously,TaskScheduler.Default);
            await foreach(var frame in joined.Frames.ReadAllAsync(stop.Token))
                await Send(socket,delta?.Next(frame)??frame,stop.Token);
            if(socket.State==WebSocketState.Open)
            {
                using var closing=new CancellationTokenSource(TimeSpan.FromSeconds(2));
                await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure,"training ended",closing.Token);
                await reader.WaitAsync(closing.Token);
            }
        }
        catch(Exception e) when(e is IOException or WebSocketException or JsonException or InvalidDataException or OperationCanceledException or DecoderFallbackException){}
        finally
        {
            stop.Cancel();socket.Abort();
            if(reader is not null)try{await reader;}catch(Exception e) when(e is IOException or WebSocketException or InvalidDataException or OperationCanceledException or DecoderFallbackException){}
            if(seat is not null)rooms.Detach(seat);
        }
    }
    private static IResult Asset(string name,string contentType)
    {
        var stream=typeof(SoloTrainingHost).Assembly.GetManifestResourceStream("Maskyr.Training."+name);
        return stream is null?Results.NotFound():Results.Stream(stream,contentType);
    }
    private static async Task Send(WebSocket socket,byte[] frame,CancellationToken ct)
    {
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(3));
        await socket.SendAsync(new ArraySegment<byte>(frame),WebSocketMessageType.Text,true,timeout.Token);
    }
    private static async Task Read(WebSocket socket,Func<VerticalIntent,bool> offer,byte[] buffer,CancellationToken ct)
    {
        var clock=System.Diagnostics.Stopwatch.StartNew();int count=0;
        while(true)
        {
            var size=await SocketGateway.Receive(socket,buffer,ct);if(size is null)return;
            if(clock.ElapsedMilliseconds>=1000){clock.Restart();count=0;}
            if(++count>90||!VerticalIntentWire.TryDecode(Utf8.GetString(buffer,0,size.Value),out var intent))
                throw new InvalidDataException("Invalid training input.");
            offer(intent);
        }
    }
}

using System.Net;
using System.Text.Json;

namespace Game.Maskyr.MatchHarness;

// The game server of a home: solo tests and rooms with friends. No browser routes.
// It answers this PC only, unless the host opted in to its own network.
internal static class NativeTrainingHost
{
    private sealed record Request(string Character,int Palette,string? Difficulty="standard",string? Mode=SoloTrainingSession.DefaultMode,
        string? ProfileGrant=null);
    private sealed record RoomRequest(string Character,int Palette=8,string? Difficulty="standard",
        string? Mode=SoloTrainingSession.DefaultMode,string? ProfileGrant=null,string? Name=null);
    // Home and private-network addresses (including 100.64/10, used by mesh VPNs), written in full.
    // Names are refused, so a web page cannot reach the server through a name it controls.
    private static bool PrivateAddress(string host)
    {
        if(host.Count(c=>c=='.')!=3||!IPAddress.TryParse(host,out var address))return false;
        var b=address.GetAddressBytes();
        return b.Length==4&&(b[0]==10||b[0]==172&&b[1] is >=16 and <=31||b[0]==192&&b[1]==168||
            b[0]==100&&b[1] is >=64 and <=127||b[0]==169&&b[1]==254);
    }
    internal static bool AllowsRequest(HttpRequest request,bool lan=false)
    {
        if(request.Host.Host!="127.0.0.1"&&!(lan&&PrivateAddress(request.Host.Host))||request.Headers.ContainsKey("Forwarded")||
           request.Headers.ContainsKey("X-Forwarded-For"))return false;
        return !request.Headers.ContainsKey("Origin")||request.Headers["X-Maskyr-Native"].ToString()=="1";
    }
    internal static async Task RunAsync(string[] args)
    {
        if(args.Length!=2||args[0] is not ("--native-training" or "--native-training-container")||!int.TryParse(args[1],out int port)||port is <1024 or >65535)
            throw new ArgumentException("Expected --native-training <port> (loopback) or explicit --native-training-container <port>.");
        using var capacity=new SemaphoreSlim(40,40);
        var builder=WebApplication.CreateBuilder(Array.Empty<string>());
        bool container=args[0]=="--native-training-container";
        builder.WebHost.ConfigureKestrel(o=>o.Listen(container?IPAddress.Any:IPAddress.Loopback,port));
        var app=builder.Build();
        // Without an API address and key, finished matches are simply not saved to any account.
        using var http=new HttpClient{Timeout=TimeSpan.FromSeconds(5)};
        var reporter=new TrainingReporter(http,app.Configuration["Training:ResultsUrl"],app.Configuration["MatchServer:Key"],logger:app.Logger);
        var directory=new TrainingDirectory(completed:reporter.Submit);
        var rooms=new TrainingRooms(TimeProvider.System,reporter.Submit);
        bool lan=app.Configuration.GetValue<bool>("Training:Lan");
        app.Use(async(context,next)=>
        {
            // Container mode requires Docker loopback publication, or the host's opt-in for its network;
            // ordinary host mode binds loopback. Reject browser cross-origin and proxy headers.
            if(!AllowsRequest(context.Request,lan))
            {context.Response.StatusCode=400;return;}
            context.Response.Headers.CacheControl="no-store";
            await next();
        });
        app.UseWebSockets();
        app.MapGet("/health/training",()=>Results.Ok(new{mode="deathmatch",catalog="social-v2",nativeClient=true}));
        app.MapPost("/training/session",async(HttpContext context)=>
        {
            if(context.Request.Headers["X-Maskyr-Local"]!="1"||context.Request.ContentLength is not (>=1 and <=512))
                return Results.BadRequest();
            try
            {
                var request=await JsonSerializer.DeserializeAsync<Request>(context.Request.Body,SoloTrainingHost.Wire,context.RequestAborted);
                if(request is null||request.Character is null||!TrainingDirectory.ValidGrant(request.ProfileGrant))return Results.BadRequest();
                Guid? previous=Guid.TryParseExact(context.Request.Headers["X-Maskyr-Previous-Session"].ToString(),"D",out var prior)?prior:null;
                var auth=context.Request.Headers.Authorization.ToString();
                string? previousTicket=auth.StartsWith("Bearer ",StringComparison.Ordinal)?auth[7..]:null;
                var result=directory.Create(request.Character,request.Palette,request.Difficulty,previous,previousTicket,request.Mode,
                    request.ProfileGrant);
                return result is null?Results.Conflict():Results.Ok(result);
            }
            catch(JsonException){return Results.BadRequest();}
        });
        app.MapPost("/training/session/{id:guid}/leave",(HttpContext context,Guid id)=>
        {
            if(context.Request.Headers["X-Maskyr-Local"]!="1")return Results.BadRequest();
            var auth=context.Request.Headers.Authorization.ToString();
            return auth.StartsWith("Bearer ",StringComparison.Ordinal)&&directory.Leave(id,auth[7..])
                ?Results.NoContent():Results.NotFound();
        });
        app.MapGet("/training/result/{id:guid}",(HttpContext context,Guid id)=>
        {
            var auth=context.Request.Headers.Authorization.ToString();
            var result=auth.StartsWith("Bearer ",StringComparison.Ordinal)
                ?directory.Result(id,auth[7..])??rooms.Result(id,auth[7..]):null;
            return result is null?Results.NotFound():Results.Ok(result);
        });
        MapRooms(app,rooms);
        app.MapGet("/vertical/match/{id:guid}",async(HttpContext context,Guid id)=>
        {
            if(!context.WebSockets.IsWebSocketRequest){context.Response.StatusCode=400;return;}
            if(!capacity.Wait(0)){context.Response.StatusCode=503;return;}
            try
            {
                if(rooms.Knows(id))await SoloTrainingHost.ServeRoomAsync(context,rooms,id);
                else await SoloTrainingHost.ServeAsync(context,hello=>directory.TryClaim(id,hello.Ticket,hello.Character,out var session)?session:null,directory.Release);
            }
            finally{capacity.Release();}
        });
        var ticking=rooms.RunAsync(app.Lifetime.ApplicationStopping);
        await app.RunAsync();
        await ticking;
    }
    private static void MapRooms(WebApplication app,TrainingRooms rooms)
    {
        app.MapPost("/training/room",async(HttpContext context)=>
        {
            if(await ReadRoom(context) is not { } request)return Results.BadRequest();
            var made=rooms.Create(request.Character,Settings(request),request.ProfileGrant,request.Name??"");
            return made is null?Results.Conflict():Results.Ok(made);
        });
        app.MapPost("/training/room/{code}/join",async(HttpContext context,string code)=>
        {
            if(await ReadRoom(context) is not { } request)return Results.BadRequest();
            // One answer for an unknown code, a full room or a match under way.
            var joined=rooms.Join(code,request.Character,request.ProfileGrant,request.Name??"");
            return joined is null?Results.NotFound():Results.Ok(joined);
        });
        app.MapGet("/training/room",(HttpContext context)=>
        {
            var view=Bearer(context) is { } ticket?rooms.View(ticket):null;
            return view is null?Results.NotFound():Results.Ok(view);
        });
        app.MapPost("/training/room/settings",async(HttpContext context)=>
        {
            if(Bearer(context) is not { } ticket||await ReadRoom(context) is not { } request)return Results.BadRequest();
            return rooms.Configure(ticket,request.Character,Settings(request))?Results.NoContent():Results.NotFound();
        });
        app.MapPost("/training/room/start",(HttpContext context)=>
        {
            if(context.Request.Headers["X-Maskyr-Local"]!="1"||Bearer(context) is not { } ticket)return Results.BadRequest();
            return rooms.Start(ticket)?Results.NoContent():Results.Conflict();
        });
        app.MapPost("/training/room/leave",(HttpContext context)=>
        {
            if(context.Request.Headers["X-Maskyr-Local"]!="1"||Bearer(context) is not { } ticket)return Results.BadRequest();
            return rooms.Leave(ticket)?Results.NoContent():Results.NotFound();
        });
    }
    private static RoomSettings Settings(RoomRequest request)=>new(request.Mode??"",request.Difficulty??"",request.Palette);
    private static string? Bearer(HttpContext context)
    {
        var auth=context.Request.Headers.Authorization.ToString();
        return auth.StartsWith("Bearer ",StringComparison.Ordinal)?auth[7..]:null;
    }
    private static async Task<RoomRequest?> ReadRoom(HttpContext context)
    {
        if(context.Request.Headers["X-Maskyr-Local"]!="1"||context.Request.ContentLength is not (>=1 and <=512))return null;
        try
        {
            var request=await JsonSerializer.DeserializeAsync<RoomRequest>(context.Request.Body,SoloTrainingHost.Wire,context.RequestAborted);
            return request?.Character is null?null:request;
        }
        catch(JsonException){return null;}
    }
}

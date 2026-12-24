using System.Net;
using System.Text.Json;

namespace Game.Maskyr.MatchHarness;

// Dedicated local Compose service; no browser routes and no multiplayer admission bypass.
internal static class NativeTrainingHost
{
    private sealed record Request(string Character,int Palette,string? Difficulty="standard",string? Mode=SoloTrainingSession.DefaultMode,
        string? ProfileGrant=null);
    internal static bool AllowsRequest(HttpRequest request)
    {
        if(request.Host.Host!="127.0.0.1"||request.Headers.ContainsKey("Forwarded")||
           request.Headers.ContainsKey("X-Forwarded-For"))return false;
        return !request.Headers.ContainsKey("Origin")||request.Headers["X-Maskyr-Native"].ToString()=="1";
    }
    internal static async Task RunAsync(string[] args)
    {
        if(args.Length!=2||args[0] is not ("--native-training" or "--native-training-container")||!int.TryParse(args[1],out int port)||port is <1024 or >65535)
            throw new ArgumentException("Expected --native-training <port> (loopback) or explicit --native-training-container <port>.");
        using var capacity=new SemaphoreSlim(8,8);
        var builder=WebApplication.CreateBuilder(Array.Empty<string>());
        bool container=args[0]=="--native-training-container";
        builder.WebHost.ConfigureKestrel(o=>o.Listen(container?IPAddress.Any:IPAddress.Loopback,port));
        var app=builder.Build();
        // Without an API address and key, finished matches are simply not saved to any account.
        using var http=new HttpClient{Timeout=TimeSpan.FromSeconds(5)};
        var reporter=new TrainingReporter(http,app.Configuration["Training:ResultsUrl"],app.Configuration["MatchServer:Key"],logger:app.Logger);
        var directory=new TrainingDirectory(completed:reporter.Submit);
        app.Use(async(context,next)=>
        {
            // Container mode requires Docker loopback publication; ordinary host mode binds loopback.
            // Reject browser cross-origin and proxy headers.
            if(!AllowsRequest(context.Request))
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
            var result=auth.StartsWith("Bearer ",StringComparison.Ordinal)?directory.Result(id,auth[7..]):null;
            return result is null?Results.NotFound():Results.Ok(result);
        });
        app.MapGet("/vertical/match/{id:guid}",async(HttpContext context,Guid id)=>
        {
            if(!context.WebSockets.IsWebSocketRequest){context.Response.StatusCode=400;return;}
            if(!capacity.Wait(0)){context.Response.StatusCode=503;return;}
            try{await SoloTrainingHost.ServeAsync(context,hello=>directory.TryClaim(id,hello.Ticket,hello.Character,out var session)?session:null,directory.Release);}
            finally{capacity.Release();}
        });
        await app.RunAsync();
    }
}

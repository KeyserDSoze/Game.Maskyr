using System.Net;
using System.Net.WebSockets;

namespace Game.Maskyr.MatchHarness;

public class HarnessProgram
{
    public static async Task Main(string[] args)
    {
        if(args is ["--probe"]){await HarnessProbe.RunAsync();return;}
        if(args is ["--benchmark"]){await SimulationBenchmark.RunAsync(false);return;}
        if(args is ["--scene-benchmark"]){await SimulationBenchmark.RunAsync(true);return;}
        var builder=WebApplication.CreateBuilder(args);
        var port=builder.Configuration.GetValue("Harness:Port",8090);
        builder.WebHost.ConfigureKestrel(options=>options.Listen(IPAddress.Loopback,port));
        builder.Services.AddSingleton<IMatchAdmissionClient,LocalAdmissionClient>();
        builder.Services.AddSingleton<PracticeClosureQueue>();
        builder.Services.AddHostedService<PracticeClosureWorker>();
        builder.Services.AddSingleton<RoomSimulationFactory>();
        builder.Services.AddSingleton<MatchDirectory>();
        builder.Services.AddHostedService<MatchDirectory>(services=>services.GetRequiredService<MatchDirectory>());
        builder.Services.AddSingleton<SocketGateway>();
        var app=builder.Build();
        if(!app.Environment.IsDevelopment()&&!app.Environment.IsEnvironment("Testing"))
            throw new InvalidOperationException("The transport harness is local development only.");
        app.UseWebSockets(new WebSocketOptions{KeepAliveInterval=TimeSpan.FromSeconds(15)});
        app.MapGet("/health/live",()=>Results.Ok("local-test-harness"));
        app.MapGet("/match/{matchId:guid}",async(HttpContext context,Guid matchId,SocketGateway gateway)=>
        {
            if(!context.WebSockets.IsWebSocketRequest ||
                (context.Connection.RemoteIpAddress is { } remote&&!IPAddress.IsLoopback(remote)) ||
                context.Request.Headers.ContainsKey("Origin"))
            {context.Response.StatusCode=400;return;}
            await gateway.RunAsync(context,matchId);
        });
        await app.RunAsync();
    }
}

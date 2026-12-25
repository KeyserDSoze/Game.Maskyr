using System.Net;
using System.Net.WebSockets;

namespace Game.Maskyr.MatchHarness;

public class HarnessProgram
{
    public static async Task Main(string[] args)
    {
        if(args is ["--solo-training-probe"]){SoloTrainingSession.Probe();return;}
        if(args is ["--solo-training-benchmark"]){SoloTrainingSession.Benchmark();return;}
        if(args.Length>0&&(args[0] is "--native-training" or "--native-training-container")){await NativeTrainingHost.RunAsync(args);return;}
        if(args.Length>0&&args[0]=="--solo-training"){await SoloTrainingHost.RunAsync(args);return;}
        if(args is ["--vertical-wire-fixtures",var verticalFixtures]){VerticalStudyExport.WriteFixtures(verticalFixtures);return;}
        if(args is ["--vertical-layout",var vertical]){VerticalStudyExport.WriteLayout(vertical);return;}
        if(args is ["--vertical-layout-v3",var verticalV3]){VerticalStudyExport.WriteLayoutV3(verticalV3);return;}
        if(args is ["--vertical-layout-v3-baseline",var baselineV3]){VerticalStudyExport.WriteLayoutV3Baseline(baselineV3);return;}
        if(args is ["--vertical-layout-piazza",var piazza]){VerticalStudyExport.WriteLayoutPiazza(piazza);return;}
        if(args is ["--vertical-probe"]){VerticalStudyExport.Probe();return;}
        if(args is ["--unreal-layout",var layout]){UnrealLayoutExport.Write(layout);return;}
        if(args is ["--unreal-wire-fixtures",var output]){UnrealWireFixtures.Write(output);return;}
        if(args is ["--probe"]){await HarnessProbe.RunAsync();return;}
        if(args is ["--benchmark"]){await SimulationBenchmark.RunAsync(false);return;}
        if(args is ["--scene-benchmark"]){await SimulationBenchmark.RunAsync(true);return;}
        var builder=WebApplication.CreateBuilder(args);
        var port=builder.Configuration.GetValue("Harness:Port",8090);
        builder.WebHost.ConfigureKestrel(options=>options.Listen(IPAddress.Loopback,port));
        builder.Services.AddSingleton<IMatchAdmissionClient,LocalAdmissionClient>();
        builder.Services.AddSingleton<PracticeClosureQueue>();
        builder.Services.AddHostedService<PracticeClosureWorker>();
        bool verticalEnabled=!string.IsNullOrEmpty(builder.Configuration["Harness:VerticalProvider"]);
        if(verticalEnabled)
        {
            if(!builder.Environment.IsDevelopment()&&!builder.Environment.IsEnvironment("Testing"))
                throw new InvalidOperationException("Vertical study is local only.");
            if(builder.Configuration.GetValue<bool>("RankedWorker:Enabled")||builder.Configuration.GetValue<int>("Harness:ReconnectSeconds")!=0)
                throw new InvalidOperationException("Ranked and reconnect are not supported in vertical study.");
            builder.Services.AddSingleton(new VerticalSimulationFactory(builder.Configuration));
            builder.Services.AddSingleton<VerticalDirectory>();
            builder.Services.AddHostedService<VerticalDirectory>(services=>services.GetRequiredService<VerticalDirectory>());
            builder.Services.AddSingleton<VerticalSocketGateway>();
        }
        else
        {
        builder.Services.AddSingleton<RoomSimulationFactory>();
        builder.Services.AddSingleton<MatchDirectory>();
        builder.Services.AddHostedService<MatchDirectory>(services=>services.GetRequiredService<MatchDirectory>());
        builder.Services.AddSingleton<SocketGateway>();
        }
        bool ranked=builder.Environment.IsDevelopment()&&builder.Configuration.GetValue<bool>("RankedWorker:Enabled");
        if(ranked)
        {
            builder.Services.AddSingleton(TimeProvider.System);
            builder.Services.AddSingleton(new RankedOperatorCredential(builder.Configuration));
            builder.Services.AddSingleton<IRankedWorkerClient,RankedWorkerClient>();
            builder.Services.AddSingleton<RankedMatchDirectory>();
            builder.Services.AddHostedService<RankedMatchDirectory>(services=>services.GetRequiredService<RankedMatchDirectory>());
            if(builder.Configuration.GetValue<bool>("RankedWorker:AutoDispatch"))
                builder.Services.AddHostedService<RankedQueueDispatcher>();
        }
        var app=builder.Build();
        if(!app.Environment.IsDevelopment()&&!app.Environment.IsEnvironment("Testing"))
            throw new InvalidOperationException("The transport harness is local development only.");
        app.UseWebSockets(new WebSocketOptions{KeepAliveInterval=TimeSpan.FromSeconds(15)});
        app.MapGet("/health/live",()=>Results.Ok("local-test-harness"));
        if(verticalEnabled)app.MapGet("/health/vertical",()=>Results.Ok("vertical-study"));
        if(verticalEnabled)app.MapGet("/health/vertical/catalog",(VerticalSimulationFactory factory)=>Results.Ok(new{catalog=factory.CatalogSize==8?"social-v2":"alpha-v1",catalogSize=factory.CatalogSize,appearanceLimit=factory.AppearanceLimit}));
        if(verticalEnabled)app.MapGet("/vertical/match/{matchId:guid}",async(HttpContext context,Guid matchId,VerticalSocketGateway gateway)=>
        {
            if(!context.WebSockets.IsWebSocketRequest||context.Request.Headers.ContainsKey("Origin")||
               (context.Connection.RemoteIpAddress is { } remote&&!IPAddress.IsLoopback(remote)))
            {context.Response.StatusCode=400;return;}
            await gateway.RunAsync(context,matchId);
        });
        else app.MapGet("/match/{matchId:guid}",async(HttpContext context,Guid matchId,SocketGateway gateway)=>
        {
            if(!context.WebSockets.IsWebSocketRequest ||
                (context.Connection.RemoteIpAddress is { } remote&&!IPAddress.IsLoopback(remote)) ||
                context.Request.Headers.ContainsKey("Origin"))
            {context.Response.StatusCode=400;return;}
            await gateway.RunAsync(context,matchId);
        });
        if(ranked)app.MapRankedRooms();
        await app.RunAsync();
    }
}

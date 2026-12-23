using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Game.Maskyr.MatchHarness;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Xunit;

namespace Game.Maskyr.Applications.Tests;
public sealed class TrainingReentryTests
{
    private const int MatchTicks=480*30;

    [Fact]
    public void FinishedMatchNeverBlocksTheNextOne()
    {
        var directory=new TrainingDirectory();
        var first=directory.Create("merchant",8)!;
        Assert.True(directory.TryClaim(first.MatchId,first.Ticket,"merchant",out var session));
        for(int i=0;i<MatchTicks;i++)session!.Advance();
        // The socket of the finished match has not released it yet.
        var second=directory.Create("noble",6);
        Assert.NotNull(second);
        Assert.NotNull(directory.Result(first.MatchId,first.Ticket));
        directory.Release(first.MatchId);
        Assert.True(directory.TryClaim(second!.MatchId,second.Ticket,"noble",out _));
    }

    [Fact]
    public async Task FinalFrameKeepsTheConnectionUntilTheClientAcknowledgesIt()
    {
        var key=new string('a',64);
        var session=new SoloTrainingSession(Guid.NewGuid(),key,"merchant",1,8);
        for(int i=0;i<MatchTicks-1;i++)session.Advance();
        var released=new TaskCompletionSource();
        var builder=WebApplication.CreateBuilder(Array.Empty<string>());
        builder.WebHost.ConfigureKestrel(o=>o.Listen(IPAddress.Loopback,0));
        await using var app=builder.Build();
        app.UseWebSockets();
        app.MapGet("/match",context=>SoloTrainingHost.ServeAsync(context,
            hello=>session.TryClaim(session.MatchId,hello.Ticket)?session:null,_=>released.TrySetResult()));
        using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(30));
        await app.StartAsync(deadline.Token);
        using var client=new ClientWebSocket();
        await client.ConnectAsync(new Uri(app.Urls.Single().Replace("http://","ws://")+"/match"),deadline.Token);
        var hello=JsonSerializer.SerializeToUtf8Bytes(new{version=2,ticket=key,catalog="social-v2",character="merchant"});
        await client.SendAsync(hello,WebSocketMessageType.Text,true,deadline.Token);

        var buffer=new byte[1<<20];
        string last="";
        while(true)
        {
            int used=0;WebSocketReceiveResult result;
            do
            {
                result=await client.ReceiveAsync(new ArraySegment<byte>(buffer,used,buffer.Length-used),deadline.Token);
                used+=result.Count;
            }
            while(!result.EndOfMessage);
            if(result.MessageType==WebSocketMessageType.Close)break;
            last=Encoding.UTF8.GetString(buffer,0,used);
        }
        using var frame=JsonDocument.Parse(last);
        Assert.Equal("finished",frame.RootElement.GetProperty("state").GetString());
        Assert.Equal(WebSocketCloseStatus.NormalClosure,client.CloseStatus);
        // Dropping the connection here can reset it while a game client still has the result unread.
        await Task.Delay(300,deadline.Token);
        Assert.False(released.Task.IsCompleted);
        await client.CloseOutputAsync(WebSocketCloseStatus.NormalClosure,"done",deadline.Token);
        await released.Task.WaitAsync(TimeSpan.FromSeconds(5),deadline.Token);
        await app.StopAsync(deadline.Token);
    }
}

using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace Game.Maskyr.Applications.Tests;

public sealed class MatchHistoryHttpTests
{
    [Theory]
    [InlineData("Development",false,HttpStatusCode.NotFound)]
    [InlineData("Production",true,HttpStatusCode.NotFound)]
    [InlineData("Development",true,HttpStatusCode.Unauthorized)]
    public async Task InvitationPreflightRequiresLocalOptInAndIdentity(string environment,bool enabled,HttpStatusCode expected)
    {
        using var factory=new WebApplicationFactory<Program>().WithWebHostBuilder(b=>
        {
            b.UseEnvironment(environment);
            b.UseSetting("RankedWorker:Enabled",enabled?"true":"false");
            b.UseSetting("RankedWorker:Key",new string('A',64));
            b.UseSetting("MatchServer:Key",new string('B',64));
        });
        using var client=factory.CreateClient();
        using var response=await client.PostAsJsonAsync("/api/players/me/ranked-invitation",
            new{matchId=Guid.NewGuid(),ticket=new string('C',64)});
        Assert.Equal(expected,response.StatusCode);
        using var ticket=await client.PostAsync("/api/players/me/ranked-ticket",null);
        Assert.Equal(expected,ticket.StatusCode);
    }

    [Theory]
    [InlineData("Development",true,false,HttpStatusCode.NotFound)]
    [InlineData("Development",false,true,HttpStatusCode.NotFound)]
    [InlineData("Production",true,true,HttpStatusCode.NotFound)]
    [InlineData("Development",true,true,HttpStatusCode.Unauthorized)]
    public async Task RankedReconnectRoutesRequireBothOptIns(string environment,bool ranked,bool reconnect,HttpStatusCode expected)
    {
        using var factory=new WebApplicationFactory<Program>().WithWebHostBuilder(b=>
        {
            b.UseEnvironment(environment);
            b.UseSetting("RankedWorker:Enabled",ranked?"true":"false");
            b.UseSetting("RankedWorker:ReconnectEnabled",reconnect?"true":"false");
            b.UseSetting("RankedWorker:Key",new string('A',64));
            b.UseSetting("MatchServer:Key",new string('B',64));
        });
        using var client=factory.CreateClient();
        using var response=await client.PostAsJsonAsync("/api/players/me/ranked-resume",new{matchId=Guid.NewGuid()});
        Assert.Equal(expected,response.StatusCode);
    }

    [Theory]
    [InlineData("/api/players/me/matches?limit=10")]
    [InlineData("/api/players/me/statistics")]
    [InlineData("/api/players/me/matches/00000000-0000-0000-0000-000000000001")]
    public async Task HistoryRequiresAuthentication(string path)
    {
        using var factory=new WebApplicationFactory<Program>();
        using var client=factory.CreateClient();
        using var response=await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.Unauthorized,response.StatusCode);
    }
}

using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace Game.Maskyr.Applications.Tests;

public sealed class MatchHistoryHttpTests
{
    [Fact]
    public async Task HistoryRequiresAuthentication()
    {
        using var factory=new WebApplicationFactory<Program>();
        using var client=factory.CreateClient();
        using var response=await client.GetAsync("/api/players/me/matches?limit=10");
        Assert.Equal(HttpStatusCode.Unauthorized,response.StatusCode);
    }
}

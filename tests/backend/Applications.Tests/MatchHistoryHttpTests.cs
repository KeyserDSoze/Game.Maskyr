using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace Game.Maskyr.Applications.Tests;

public sealed class MatchHistoryHttpTests
{
    [Theory]
    [InlineData("/api/players/me/matches?limit=10")]
    [InlineData("/api/players/me/statistics")]
    public async Task HistoryRequiresAuthentication(string path)
    {
        using var factory=new WebApplicationFactory<Program>();
        using var client=factory.CreateClient();
        using var response=await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.Unauthorized,response.StatusCode);
    }
}

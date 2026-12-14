using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace Game.Maskyr.Applications.Tests;

public sealed class SeasonHttpTests
{
    [Fact]
    public async Task PrivateSeasonRequiresAuthentication()
    {
        using var factory=new WebApplicationFactory<Program>();
        using var client=factory.CreateClient();
        using var response=await client.GetAsync("/api/players/me/season");
        Assert.Equal(HttpStatusCode.Unauthorized,response.StatusCode);
    }
}

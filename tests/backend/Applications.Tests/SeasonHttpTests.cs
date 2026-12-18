using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace Game.Maskyr.Applications.Tests;

public sealed class SeasonHttpTests
{
    [Theory]
    [InlineData("/api/players/me/season")]
    [InlineData("/api/players/me/seasons")]
    [InlineData("/api/players/me/seasons?limit=1")]
    public async Task PrivateSeasonRequiresAuthentication(string path)
    {
        using var factory=new WebApplicationFactory<Program>();
        using var client=factory.CreateClient();
        using var response=await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.Unauthorized,response.StatusCode);
    }
}

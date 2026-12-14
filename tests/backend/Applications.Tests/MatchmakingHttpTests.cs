using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace Game.Maskyr.Applications.Tests;

public sealed class MatchmakingHttpTests
{
    [Theory]
    [InlineData("GET","/api/matchmaking/me")]
    [InlineData("POST","/api/matchmaking/join")]
    [InlineData("DELETE","/api/matchmaking/me")]
    [InlineData("POST","/api/matchmaking/ticket")]
    public async Task PlayerRoutesRequireAuthentication(string method,string path)
    {
        using var factory=new WebApplicationFactory<Program>();
        using var client=factory.CreateClient();
        using var request=new HttpRequestMessage(new HttpMethod(method),path);
        using var response=await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized,response.StatusCode);
    }

    [Fact]
    public async Task InternalAdmissionFailsClosedWithoutServerCredential()
    {
        using var factory=new WebApplicationFactory<Program>();
        using var client=factory.CreateClient();
        using var response=await client.PostAsync("/internal/matches/admit",
            new StringContent("{\"matchId\":\"00000000-0000-0000-0000-000000000001\",\"ticket\":\"fake\"}",
            System.Text.Encoding.UTF8,"application/json"));
        Assert.Equal(HttpStatusCode.Unauthorized,response.StatusCode);
    }
}

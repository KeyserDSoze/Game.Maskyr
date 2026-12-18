using System.Net;
using System.Text;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace Game.Maskyr.Applications.Tests;

public sealed class LobbyHttpTests
{
    [Theory]
    [InlineData("GET","/api/lobbies/me",null)]
    [InlineData("POST","/api/lobbies", "{\"mode\":\"wanted\"}")]
    [InlineData("POST","/api/lobbies/join","{\"inviteCode\":\"ABC\"}")]
    [InlineData("POST","/api/lobbies/start",null)]
    [InlineData("DELETE","/api/lobbies/me",null)]
    public async Task LobbyRoutesRequireAuthentication(string method,string path,string? body)
    {
        using var factory=new WebApplicationFactory<Program>();
        using var client=factory.CreateClient();
        using var request=new HttpRequestMessage(new HttpMethod(method),path);
        if(body!=null)request.Content=new StringContent(body,Encoding.UTF8,"application/json");
        using var response=await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized,response.StatusCode);
    }
}

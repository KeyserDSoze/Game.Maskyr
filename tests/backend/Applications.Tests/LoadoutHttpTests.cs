using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace Game.Maskyr.Applications.Tests;

public sealed class LoadoutHttpTests
{
    [Theory]
    [InlineData("GET")]
    [InlineData("PUT")]
    public async Task LoadoutRequiresPlayerAuthentication(string method)
    {
        using var factory=new WebApplicationFactory<Program>();
        using var client=factory.CreateClient();
        using var request=new HttpRequestMessage(new HttpMethod(method),"/api/players/me/loadout");
        if(method=="PUT")request.Content=new StringContent("{\"characterId\":\"noble\",\"skills\":[\"smoke\"]}",
            System.Text.Encoding.UTF8,"application/json");
        using var response=await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized,response.StatusCode);
    }
}

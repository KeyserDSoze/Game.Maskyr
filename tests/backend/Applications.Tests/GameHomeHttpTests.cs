using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Game.Maskyr.Infrastructures.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace Game.Maskyr.Applications.Tests;

// The home the game shows, read in one request and in the form its decoder takes.
[Trait("Category", "Postgres")]
public sealed class GameHomeHttpTests
{
    private static readonly string Key = new('b', 64);
    private static string Connection => Environment.GetEnvironmentVariable("MASKYR_TEST_POSTGRES")
        ?? throw new InvalidOperationException("Run scripts/smoke.sh against an isolated test database.");

    private static async Task<WebApplicationFactory<Program>> Factory()
    {
        using var database = new PostgresConnection(Connection, null);
        await new SchemaMigrator(database).MigrateAsync(CancellationToken.None);
        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:Maskyr", Connection);
            builder.UseSetting("Accounts:Local", "true");
            builder.UseSetting("MatchServer:Key", Key);
        });
    }

    private static async Task<(string Name, string Token)> SignUp(HttpClient client)
    {
        var name = "h" + Guid.NewGuid().ToString("N")[..15];
        using var response = await client.PostAsJsonAsync("/api/accounts", new { userName = name, password = "una parola lunga" });
        return (name, (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString()!);
    }

    private static async Task<JsonElement> Home(HttpClient client, string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/game/home");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl!.NoStore);
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(text.Length <= 16384);
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    [Fact]
    public async Task ANewPlayerGetsAWholeHome()
    {
        using var factory = await Factory();
        using var client = factory.CreateClient();
        var (name, token) = await SignUp(client);

        var home = await Home(client, token);

        Assert.Equal(("ready", false, false, "", false, false, name),
            (home.GetProperty("state").GetString(), home.GetProperty("busy").GetBoolean(), home.GetProperty("error").GetBoolean(),
             home.GetProperty("errorCode").GetString(), home.GetProperty("rankedEnabled").GetBoolean(),
             home.GetProperty("resumeEnabled").GetBoolean(), home.GetProperty("user").GetString()));
        Assert.Equal((1, 0L, 0L), (home.GetProperty("level").GetInt32(), home.GetProperty("xp").GetInt64(),
            home.GetProperty("levelXp").GetInt64()));
        Assert.True(home.GetProperty("nextXp").GetInt64() > 0);
        var characters = home.GetProperty("characters").EnumerateArray().Select(c => c.GetString()).ToArray();
        var skills = home.GetProperty("skills").EnumerateArray().Select(c => c.GetString()).ToArray();
        Assert.Contains(home.GetProperty("character").GetString(), characters);
        var equipped = home.GetProperty("equipped").EnumerateArray().Select(c => c.GetString()).ToArray();
        Assert.NotEmpty(equipped);
        Assert.All(equipped, skill => Assert.Contains(skill, skills));
        Assert.Equal(1, home.GetProperty("unlockLevels").GetProperty("noble").GetInt32());
        Assert.Matches("^[0-9a-f]{64}$", home.GetProperty("grant").GetString()!);
        Assert.Empty(home.GetProperty("statistics").EnumerateArray());
        Assert.Empty(home.GetProperty("history").EnumerateArray());
    }

    [Fact]
    public async Task AFinishedMatchShowsInTheHomeWithADateTheGameReads()
    {
        using var factory = await Factory();
        using var client = factory.CreateClient();
        var (_, token) = await SignUp(client);
        var grant = (await Home(client, token)).GetProperty("grant").GetString()!;
        var match = Guid.NewGuid();
        using (var report = new HttpRequestMessage(HttpMethod.Post, "/internal/training/results"))
        {
            report.Headers.Add("X-Maskyr-Server-Key", Key);
            report.Content = JsonContent.Create(new
            {
                grant, matchId = match, mode = "manhunt", difficulty = "standard", character = "merchant",
                score = 250, placement = 2, outcome = "Defeat", targets = 2, mistakes = 1, falls = 3
            });
            using var recorded = await client.SendAsync(report);
            Assert.Equal(HttpStatusCode.NoContent, recorded.StatusCode);
        }

        var home = await Home(client, token);

        var row = Assert.Single(home.GetProperty("statistics").EnumerateArray());
        Assert.Equal(("manhunt", "training", 1L, 0L, 1L, 250L, 250, 2L, 1L, 3L),
            (row.GetProperty("mode").GetString(), row.GetProperty("kind").GetString(), row.GetProperty("completed").GetInt64(),
             row.GetProperty("victories").GetInt64(), row.GetProperty("defeats").GetInt64(), row.GetProperty("totalScore").GetInt64(),
             row.GetProperty("bestScore").GetInt32(), row.GetProperty("targets").GetInt64(), row.GetProperty("mistakes").GetInt64(),
             row.GetProperty("falls").GetInt64()));
        var entry = Assert.Single(home.GetProperty("history").EnumerateArray());
        Assert.Equal((match, "manhunt", "training", "completed", 250, "Defeat", 0, "standard", "merchant", 2),
            (entry.GetProperty("matchId").GetGuid(), entry.GetProperty("mode").GetString(), entry.GetProperty("kind").GetString(),
             entry.GetProperty("state").GetString(), entry.GetProperty("score").GetInt32(), entry.GetProperty("outcome").GetString(),
             entry.GetProperty("xp").GetInt32(), entry.GetProperty("difficulty").GetString(),
             entry.GetProperty("character").GetString(), entry.GetProperty("placement").GetInt32()));
        Assert.Equal(JsonValueKind.Null, entry.GetProperty("totalXpAfter").ValueKind);
        Assert.Matches(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}Z$", entry.GetProperty("closedAt").GetString()!);
    }

    [Fact]
    public async Task TheHomeNeedsASession()
    {
        using var factory = await Factory();
        using var client = factory.CreateClient();
        using var anonymous = await client.GetAsync("/api/game/home");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }
}

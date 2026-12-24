using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Game.Maskyr.Infrastructures.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Game.Maskyr.Applications.Tests;

[Trait("Category", "Postgres")]
public sealed class TrainingRecordHttpTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static readonly string Key = new('b', 64);
    private static string Connection => Environment.GetEnvironmentVariable("MASKYR_TEST_POSTGRES")
        ?? throw new InvalidOperationException("Run scripts/smoke.sh against an isolated test database.");

    private static async Task<WebApplicationFactory<Program>> Factory(TimeProvider? clock = null)
    {
        using var database = new PostgresConnection(Connection, null);
        await new SchemaMigrator(database).MigrateAsync(CancellationToken.None);
        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:Maskyr", Connection);
            builder.UseSetting("Accounts:Local", "true");
            builder.UseSetting("MatchServer:Key", Key);
            if (clock is not null)
                builder.ConfigureTestServices(s => { s.RemoveAll<TimeProvider>(); s.AddSingleton(clock); });
        });
    }

    private static async Task<string> SignUp(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync("/api/accounts",
            new { userName = "t" + Guid.NewGuid().ToString("N")[..15], password = "una parola lunga" });
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString()!;
    }

    private static async Task<HttpResponseMessage> As(HttpClient client, string token, HttpMethod method, string path)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (method == HttpMethod.Post) request.Content = new ByteArrayContent([]);
        return await client.SendAsync(request);
    }

    private static async Task<JsonElement> Get(HttpClient client, string token, string path)
    {
        using var response = await As(client, token, HttpMethod.Get, path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task<string> Grant(HttpClient client, string token)
    {
        using var response = await As(client, token, HttpMethod.Post, "/api/players/me/training-grants");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var grant = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("grant").GetString()!;
        Assert.Matches("^[0-9a-f]{64}$", grant);
        return grant;
    }

    private static Dictionary<string, object> Result(string grant, Guid match, int score = 300) => new()
    {
        ["grant"] = grant, ["matchId"] = match, ["mode"] = "contract", ["difficulty"] = "expert", ["character"] = "scholar",
        ["score"] = score, ["placement"] = 1, ["outcome"] = "Victory", ["targets"] = 3, ["mistakes"] = 1, ["falls"] = 2
    };

    private static async Task<HttpStatusCode> Report(HttpClient client, object body, string? key = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/internal/training/results")
        { Content = JsonContent.Create(body) };
        request.Headers.Add("X-Maskyr-Server-Key", key ?? Key);
        using var response = await client.SendAsync(request);
        return response.StatusCode;
    }

    [Fact]
    public async Task AFinishedTrainingMatchReachesHistoryAndStatisticsWithoutXp()
    {
        using var factory = await Factory();
        using var client = factory.CreateClient();
        var token = await SignUp(client);
        var grant = await Grant(client, token);
        var match = Guid.NewGuid();

        Assert.Equal(HttpStatusCode.NoContent, await Report(client, Result(grant, match)));
        Assert.Equal(HttpStatusCode.NoContent, await Report(client, Result(grant, match)));

        var entry = Assert.Single((await Get(client, token, "/api/players/me/matches?limit=10")).GetProperty("items").EnumerateArray());
        Assert.Equal(match, entry.GetProperty("matchId").GetGuid());
        Assert.Equal(("training", "contract", "completed", "Victory", 300, 0),
            (entry.GetProperty("kind").GetString(), entry.GetProperty("mode").GetString(), entry.GetProperty("state").GetString(),
             entry.GetProperty("outcome").GetString(), entry.GetProperty("score").GetInt32(), entry.GetProperty("awardedXp").GetInt32()));
        var detail = entry.GetProperty("training");
        Assert.Equal(("expert", "scholar", 1, 3, 1, 2),
            (detail.GetProperty("difficulty").GetString(), detail.GetProperty("character").GetString(),
             detail.GetProperty("placement").GetInt32(), detail.GetProperty("targets").GetInt32(),
             detail.GetProperty("mistakes").GetInt32(), detail.GetProperty("falls").GetInt32()));
        var exact = await Get(client, token, "/api/players/me/matches/" + match);
        Assert.Equal("training", exact.GetProperty("kind").GetString());

        var lost = Result(grant, Guid.NewGuid(), -100);
        lost["placement"] = 4;
        lost["outcome"] = "Defeat";
        lost["targets"] = 0;
        Assert.Equal(HttpStatusCode.NoContent, await Report(client, lost));
        var row = Assert.Single((await Get(client, token, "/api/players/me/statistics")).GetProperty("modes").EnumerateArray());
        Assert.Equal(("training", "contract"), (row.GetProperty("kind").GetString(), row.GetProperty("mode").GetString()));
        Assert.Equal((2L, 2L, 1L, 1L, 200L, 300, 0L, 3L, 2L, 4L),
            (row.GetProperty("completed").GetInt64(), row.GetProperty("scored").GetInt64(), row.GetProperty("victories").GetInt64(),
             row.GetProperty("defeats").GetInt64(), row.GetProperty("totalScore").GetInt64(), row.GetProperty("bestScore").GetInt32(),
             row.GetProperty("awardedXp").GetInt64(), row.GetProperty("targets").GetInt64(), row.GetProperty("mistakes").GetInt64(),
             row.GetProperty("falls").GetInt64()));
        Assert.Equal(0, (await Get(client, token, "/api/players/me/progression")).GetProperty("totalXp").GetInt64());
    }

    [Fact]
    public async Task OnlyTheTrainingServerCanReportAndOnlyForALiveGrant()
    {
        var clock = new Clock();
        using var factory = await Factory(clock);
        using var client = factory.CreateClient();
        var token = await SignUp(client);
        var grant = await Grant(client, token);
        var match = Guid.NewGuid();

        Assert.Equal(HttpStatusCode.Unauthorized, await Report(client, Result(grant, match), new string('c', 64)));
        Assert.Equal(HttpStatusCode.NotFound, await Report(client, Result(new string('d', 64), match)));
        foreach (var (field, value) in new (string, object)[]
        {
            ("mode", "tag"), ("difficulty", "impossible"), ("character", "stranger"), ("score", 1000000),
            ("placement", 5), ("outcome", "Defeat"), ("targets", -1), ("matchId", Guid.Empty), ("grant", "short")
        })
        {
            var body = Result(grant, match);
            body[field] = value;
            Assert.Equal(HttpStatusCode.BadRequest, await Report(client, body));
        }
        Assert.Equal(HttpStatusCode.NoContent, await Report(client, Result(grant, match)));
        Assert.Equal(HttpStatusCode.Conflict, await Report(client, Result(grant, match, 400)));

        clock.Now += TimeSpan.FromHours(13);
        Assert.Equal(HttpStatusCode.NotFound, await Report(client, Result(grant, Guid.NewGuid())));
    }

    [Fact]
    public async Task FriendsInTheSameMatchEachKeepTheirResult()
    {
        using var factory = await Factory();
        using var client = factory.CreateClient();
        var match = Guid.NewGuid();
        var host = await SignUp(client);
        var friend = await SignUp(client);
        var hosted = Result(await Grant(client, host), match);
        var joined = Result(await Grant(client, friend), match, 100);
        joined["placement"] = 2;
        joined["outcome"] = "Defeat";

        Assert.Equal(HttpStatusCode.NoContent, await Report(client, hosted));
        Assert.Equal(HttpStatusCode.NoContent, await Report(client, joined));
        Assert.Equal(HttpStatusCode.NoContent, await Report(client, joined));

        Assert.Equal(300, (await Get(client, host, "/api/players/me/matches/" + match)).GetProperty("score").GetInt32());
        Assert.Equal(100, (await Get(client, friend, "/api/players/me/matches/" + match)).GetProperty("score").GetInt32());
        // One match has one mode and one difficulty, whoever reports it.
        var other = Result(await Grant(client, await SignUp(client)), match);
        other["mode"] = "manhunt";
        Assert.Equal(HttpStatusCode.Conflict, await Report(client, other));
    }

    [Fact]
    public async Task EveryModeIsKept()
    {
        using var factory = await Factory();
        using var client = factory.CreateClient();
        var token = await SignUp(client);
        var grant = await Grant(client, token);
        foreach (var mode in new[] { "deathmatch", "contract", "wanted", "assassinate", "manhunt" })
        {
            var body = Result(grant, Guid.NewGuid());
            body["mode"] = mode;
            Assert.Equal(HttpStatusCode.NoContent, await Report(client, body));
        }
        Assert.Equal(5, (await Get(client, token, "/api/players/me/statistics")).GetProperty("modes").GetArrayLength());
    }

    [Fact]
    public async Task SigningOutRevokesTheGrant()
    {
        using var factory = await Factory();
        using var client = factory.CreateClient();
        var token = await SignUp(client);
        var grant = await Grant(client, token);
        using var signedOut = await As(client, token, HttpMethod.Delete, "/api/sessions/current");
        Assert.Equal(HttpStatusCode.NoContent, signedOut.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, await Report(client, Result(grant, Guid.NewGuid())));
    }
}

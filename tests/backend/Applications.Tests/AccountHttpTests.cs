using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Game.Maskyr.Business.Players;
using Game.Maskyr.Infrastructures.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Game.Maskyr.Applications.Tests;

[Trait("Category", "Postgres")]
public sealed class AccountHttpTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static string Connection => Environment.GetEnvironmentVariable("MASKYR_TEST_POSTGRES")
        ?? throw new InvalidOperationException("Run scripts/smoke.sh against an isolated test database.");

    private static async Task<WebApplicationFactory<Program>> Factory(TimeProvider? clock = null, bool local = true)
    {
        using var database = new PostgresConnection(Connection, null);
        await new SchemaMigrator(database).MigrateAsync(CancellationToken.None);
        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:Maskyr", Connection);
            if (local) builder.UseSetting("Accounts:Local", "true");
            if (clock is not null)
                builder.ConfigureTestServices(s => { s.RemoveAll<TimeProvider>(); s.AddSingleton(clock); });
        });
    }

    private static string Name() => "u" + Guid.NewGuid().ToString("N")[..15];

    private static Task<HttpResponseMessage> Post(HttpClient client, string path, string name, string password) =>
        client.PostAsJsonAsync(path, new { userName = name, password });

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>());

    private static async Task<HttpResponseMessage> As(HttpClient client, string? token, HttpMethod method, string path)
    {
        using var request = new HttpRequestMessage(method, path);
        if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await client.SendAsync(request);
    }

    [Fact]
    public async Task ANewAccountIsSignedInAndOwnsAStartingProfile()
    {
        using var factory = await Factory();
        using var client = factory.CreateClient();
        var name = "N" + Name();

        using var created = await Post(client, "/api/accounts", name, "una parola lunga");
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        Assert.True(created.Headers.CacheControl!.NoStore);
        var session = await Json(created);
        var token = session.GetProperty("accessToken").GetString()!;
        Assert.Matches("^mk1_[0-9a-f]{64}$", token);
        Assert.Equal(name, session.GetProperty("userName").GetString());

        using var account = await As(client, token, HttpMethod.Get, "/api/players/me/account");
        Assert.Equal(name, (await Json(account)).GetProperty("userName").GetString());
        using var progression = await As(client, token, HttpMethod.Get, "/api/players/me/progression");
        var profile = await Json(progression);
        Assert.Equal(1, profile.GetProperty("level").GetInt32());
        Assert.Equal((1, 3, 6, 10), (profile.GetProperty("characterLevels").GetProperty("noble").GetInt32(),
            profile.GetProperty("characterLevels").GetProperty("alchemist").GetInt32(),
            profile.GetProperty("characterLevels").GetProperty("mercenary").GetInt32(),
            profile.GetProperty("characterLevels").GetProperty("phantom").GetInt32()));
    }

    [Fact]
    public async Task NamesAreUniqueAndBadInputIsExplained()
    {
        using var factory = await Factory();
        using var client = factory.CreateClient();
        var name = Name();
        using var first = await Post(client, "/api/accounts", name, "una parola lunga");
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        foreach (var (user, password, status, code) in new[]
        {
            (name.ToUpperInvariant(), "altra parola lunga", HttpStatusCode.Conflict, "name-taken"),
            ("due parole", "una parola lunga", HttpStatusCode.BadRequest, "invalid-user-name"),
            (Name(), "corta", HttpStatusCode.BadRequest, "weak-password")
        })
        {
            using var response = await Post(client, "/api/accounts", user, password);
            Assert.Equal(status, response.StatusCode);
            Assert.Equal(code, (await Json(response)).GetProperty("code").GetString());
        }
        using var huge = await Post(client, "/api/accounts", Name(), new string('x', 4000));
        Assert.Equal(HttpStatusCode.BadRequest, huge.StatusCode);
        using var empty = await client.PostAsync("/api/accounts", null);
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
    }

    [Fact]
    public async Task SigningInDoesNotSayWhetherTheUserExistsAndSigningOutRevokesTheToken()
    {
        using var factory = await Factory();
        using var client = factory.CreateClient();
        var name = Name();
        using (await Post(client, "/api/accounts", name, "una parola lunga")) { }

        using var wrong = await Post(client, "/api/sessions", name, "parola sbagliata");
        using var unknown = await Post(client, "/api/sessions", Name(), "parola sbagliata");
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
        Assert.Equal(await wrong.Content.ReadAsStringAsync(), await unknown.Content.ReadAsStringAsync());

        using var good = await Post(client, "/api/sessions", name.ToUpperInvariant(), "una parola lunga");
        var token = (await Json(good)).GetProperty("accessToken").GetString();
        using var before = await As(client, token, HttpMethod.Get, "/api/players/me/loadout");
        Assert.Equal(HttpStatusCode.OK, before.StatusCode);
        using var out_ = await As(client, token, HttpMethod.Delete, "/api/sessions/current");
        Assert.Equal(HttpStatusCode.NoContent, out_.StatusCode);
        using var after = await As(client, token, HttpMethod.Get, "/api/players/me/loadout");
        Assert.Equal(HttpStatusCode.Unauthorized, after.StatusCode);
    }

    [Fact]
    public async Task RepeatedFailuresLockTheAccountForAMinuteAndSessionsExpire()
    {
        var clock = new Clock();
        using var factory = await Factory(clock);
        using var client = factory.CreateClient();
        var name = Name();
        using var created = await Post(client, "/api/accounts", name, "una parola lunga");
        var token = (await Json(created)).GetProperty("accessToken").GetString();

        for (var i = 0; i < 5; i++)
        {
            using var failed = await Post(client, "/api/sessions", name, "parola sbagliata");
            Assert.Equal(HttpStatusCode.Unauthorized, failed.StatusCode);
        }
        using var locked = await Post(client, "/api/sessions", name, "una parola lunga");
        Assert.Equal(HttpStatusCode.TooManyRequests, locked.StatusCode);
        Assert.Equal("locked", (await Json(locked)).GetProperty("code").GetString());

        clock.Now += TimeSpan.FromSeconds(61);
        using var again = await Post(client, "/api/sessions", name, "una parola lunga");
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        using var live = await As(client, token, HttpMethod.Get, "/api/players/me/account");
        Assert.Equal(HttpStatusCode.OK, live.StatusCode);

        clock.Now += TimeSpan.FromHours(13);
        using var expired = await As(client, token, HttpMethod.Get, "/api/players/me/account");
        Assert.Equal(HttpStatusCode.Unauthorized, expired.StatusCode);
    }

    [Fact]
    public async Task TheTestAccountCanBeSeededAgainAndSignsIn()
    {
        using var factory = await Factory();
        using var client = factory.CreateClient();
        var accounts = factory.Services.GetRequiredService<LocalAccounts>();
        await accounts.SeedTestAccountAsync(CancellationToken.None);
        await accounts.SeedTestAccountAsync(CancellationToken.None);

        using var response = await Post(client, "/api/sessions", "user1", "user1");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task AccountsAreOffUnlessTheLocalSwitchIsSet()
    {
        using var factory = await Factory(local: false);
        using var client = factory.CreateClient();
        using var register = await Post(client, "/api/accounts", Name(), "una parola lunga");
        Assert.Equal(HttpStatusCode.NotFound, register.StatusCode);
        using var token = await As(client, "mk1_" + new string('a', 64), HttpMethod.Get, "/api/players/me/loadout");
        Assert.Equal(HttpStatusCode.Unauthorized, token.StatusCode);
    }

    [Fact]
    public void AccountsRefuseToStartOutsideDevelopment()
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("Accounts:Local", "true");
        });
        Assert.ThrowsAny<Exception>(() => factory.CreateClient());
    }
}

using System.Collections.Concurrent;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using Game.Maskyr.Business.Players;
using Game.Maskyr.Business.Matchmaking;
using Game.Maskyr.Domains.Matchmaking;
using Game.Maskyr.Business.Progression;
using Game.Maskyr.Domains.Progression;
using Game.Maskyr.Domains.Players;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace Game.Maskyr.Applications.Tests;

public sealed class PlayerIdentityTests
{
    private const string Issuer = "https://test-issuer.example";
    private const string Audience = "maskyr-test-api";
    private static readonly SymmetricSecurityKey Key = new(RandomNumberGenerator.GetBytes(32));

    [Fact]
    public async Task Anonymous_request_is_rejected()
    {
        using var factory = CreateFactory(new MemoryStore());
        using var client = factory.CreateClient();
        using var response = await client.PostAsync("/api/players/me", null);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("signature")]
    [InlineData("issuer")]
    [InlineData("audience")]
    [InlineData("expiry")]
    [InlineData("subject")]
    public async Task Invalid_token_never_creates_a_player(string flaw)
    {
        var store = new MemoryStore();
        using var factory = CreateFactory(store);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token("player", flaw));
        using var response = await client.PostAsync("/api/players/me", null);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(store.Profiles);
    }

    [Fact]
    public async Task Valid_subject_returns_same_profile_and_email_is_not_identity()
    {
        using var factory = CreateFactory(new MemoryStore());
        using var client = factory.CreateClient();
        var first = await SignIn(client, Token("first"));
        var repeated = await SignIn(client, Token("first"));
        var other = await SignIn(client, Token("second"));
        Assert.NotEqual(Guid.Empty, first.Id);
        Assert.Equal(first.Id, repeated.Id);
        Assert.NotEqual(first.Id, other.Id);
    }

    [Fact]
    public async Task Progression_is_private_and_no_client_reward_route_exists()
    {
        var store = new MemoryStore();
        using var factory = CreateFactory(store);
        using var client = factory.CreateClient();
        using var anonymous = await client.GetAsync("/api/players/me/progression");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token("first"));
        using var absent = await client.GetAsync("/api/players/me/progression");
        Assert.Equal(HttpStatusCode.NotFound, absent.StatusCode);
        await SignIn(client, Token("first"));
        using var response = await client.GetAsync("/api/players/me/progression?playerId=" + Guid.NewGuid());
        response.EnsureSuccessStatusCode();
        var snapshot = await response.Content.ReadFromJsonAsync<ProgressionSnapshot>();
        Assert.NotNull(snapshot);
        Assert.Equal(100L, snapshot.TotalXp);

        await SignIn(client, Token("second"));
        using var otherResponse = await client.GetAsync("/api/players/me/progression");
        otherResponse.EnsureSuccessStatusCode();
        var other = await otherResponse.Content.ReadFromJsonAsync<ProgressionSnapshot>();
        Assert.NotNull(other);
        Assert.Equal(0L, other.TotalXp);
        using var forged = await client.PostAsJsonAsync("/api/players/me/progression", new { xp = 999999 });
        Assert.Equal(HttpStatusCode.MethodNotAllowed, forged.StatusCode);
    }

    [Fact]
    public async Task RankedInvitationAndExactReceiptUseOnlyTheAuthenticatedIdentity()
    {
        var store=new MemoryStore();
        var ranked=new RankedReads();
        using var factory=CreateFactory(store,ranked);
        using var client=factory.CreateClient();
        var owner=await SignIn(client,Token("owner"));
        ranked.Owner=owner.Id;
        using var accepted=await client.PostAsJsonAsync("/api/players/me/ranked-invitation",
            new{matchId=ranked.Match,ticket=ranked.Ticket,playerId=Guid.NewGuid()});
        Assert.Equal(HttpStatusCode.NoContent,accepted.StatusCode);
        Assert.True(accepted.Headers.CacheControl?.NoStore);
        using var own=await client.GetAsync($"/api/players/me/matches/{ranked.Match}?playerId={Guid.NewGuid()}");
        own.EnsureSuccessStatusCode();
        Assert.True(own.Headers.CacheControl?.NoStore);
        var receipt=Assert.IsType<MatchHistoryEntry>(await own.Content.ReadFromJsonAsync<MatchHistoryEntry>());
        Assert.Equal(ranked.Match,receipt.MatchId);
        Assert.Equal(100,receipt.AwardedXp);
        Assert.True(receipt.HasTotalXpAfter);
        using var missing=await client.GetAsync($"/api/players/me/matches/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound,missing.StatusCode);
        using var invalid=await client.PostAsJsonAsync("/api/players/me/ranked-invitation",new{matchId=ranked.Match,ticket="bad"});
        Assert.Equal(HttpStatusCode.BadRequest,invalid.StatusCode);
        await SignIn(client,Token("other"));
        using var stolen=await client.PostAsJsonAsync($"/api/players/me/ranked-invitation?playerId={owner.Id}",
            new{matchId=ranked.Match,ticket=ranked.Ticket,playerId=owner.Id});
        Assert.Equal(HttpStatusCode.Conflict,stolen.StatusCode);
        using var hidden=await client.GetAsync($"/api/players/me/matches/{ranked.Match}?playerId={owner.Id}");
        Assert.Equal(HttpStatusCode.NotFound,hidden.StatusCode);
        using var mutation=await client.PostAsJsonAsync($"/api/players/me/matches/{ranked.Match}",new{awardedXp=99999});
        Assert.Equal(HttpStatusCode.MethodNotAllowed,mutation.StatusCode);
    }

    [Fact]
    public async Task RankedQueueOnlyUsesAuthenticatedPlayerAndCannotCancelAnotherIntent()
    {
        var store=new MemoryStore();
        var ranked=new RankedReads();
        using var factory=CreateFactory(store,ranked);
        using var client=factory.CreateClient();
        using var anonymous=await client.PostAsync("/api/players/me/ranked-queue",null);
        Assert.Equal(HttpStatusCode.Unauthorized,anonymous.StatusCode);
        var first=await SignIn(client,Token("first"));
        using var join=await client.PostAsJsonAsync("/api/players/me/ranked-queue",new{playerId=Guid.NewGuid()});
        join.EnsureSuccessStatusCode();
        Assert.True(join.Headers.CacheControl?.NoStore);
        Assert.Equal("queued",(await join.Content.ReadFromJsonAsync<RankedQueueStatus>())!.State);
        Assert.Contains(first.Id,ranked.Queued.Keys);
        var other=await SignIn(client,Token("other"));
        using var view=await client.GetAsync($"/api/players/me/ranked-queue?playerId={first.Id}");
        Assert.Equal("idle",(await view.Content.ReadFromJsonAsync<RankedQueueStatus>())!.State);
        using var leave=await client.DeleteAsync($"/api/players/me/ranked-queue?playerId={first.Id}");
        Assert.Equal(HttpStatusCode.NoContent,leave.StatusCode);
        Assert.Contains(first.Id,ranked.Queued.Keys);
        Assert.DoesNotContain(other.Id,ranked.Queued.Keys);
        await SignIn(client,Token("first"));
        using var ownLeave=await client.DeleteAsync("/api/players/me/ranked-queue");
        Assert.Equal(HttpStatusCode.NoContent,ownLeave.StatusCode);
        Assert.Empty(ranked.Queued);
    }

    [Fact]
    public async Task RankedTicketDeliveryIgnoresIdentityAndMatchOverrides()
    {
        var store=new MemoryStore();var ranked=new RankedReads();
        using var factory=CreateFactory(store,ranked);
        using var client=factory.CreateClient();
        var owner=await SignIn(client,Token("owner"));ranked.Owner=owner.Id;
        using var own=await client.PostAsJsonAsync("/api/players/me/ranked-ticket",new{playerId=Guid.NewGuid(),matchId=Guid.NewGuid()});
        own.EnsureSuccessStatusCode();
        Assert.True(own.Headers.CacheControl?.NoStore);
        var ticket=Assert.IsType<AdmissionTicket>(await own.Content.ReadFromJsonAsync<AdmissionTicket>());
        Assert.Equal(ranked.Match,ticket.MatchId);Assert.Equal(ranked.Ticket,ticket.Token);
        await SignIn(client,Token("other"));
        using var stolen=await client.PostAsJsonAsync($"/api/players/me/ranked-ticket?playerId={owner.Id}",new{playerId=owner.Id,matchId=ranked.Match});
        Assert.Equal(HttpStatusCode.Conflict,stolen.StatusCode);
        Assert.DoesNotContain(ranked.Ticket,await stolen.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task RatingReadsOnlyAuthenticatedPlayerAndOwnReceipt()
    {
        var ranked=new RankedReads();
        using var factory=CreateFactory(new MemoryStore(),ranked);
        using var client=factory.CreateClient();
        using var anonymous=await client.GetAsync("/api/players/me/rating");
        Assert.Equal(HttpStatusCode.Unauthorized,anonymous.StatusCode);
        var owner=await SignIn(client,Token("owner"));ranked.Owner=owner.Id;
        using var current=await client.GetAsync($"/api/players/me/rating?playerId={Guid.NewGuid()}");
        current.EnsureSuccessStatusCode();Assert.True(current.Headers.CacheControl?.NoStore);
        Assert.Equal(new RankedRatingView("elo-v1",1016,1,"provisional"),await current.Content.ReadFromJsonAsync<RankedRatingView>());
        using var receipt=await client.GetAsync($"/api/players/me/matches/{ranked.Match}/rating");
        receipt.EnsureSuccessStatusCode();Assert.True(receipt.Headers.CacheControl?.NoStore);
        Assert.Equal(new RankedRatingChange(ranked.Match,"elo-v1",1000,1016,1),await receipt.Content.ReadFromJsonAsync<RankedRatingChange>());
        await SignIn(client,Token("other"));
        using var hidden=await client.GetAsync($"/api/players/me/matches/{ranked.Match}/rating?playerId={owner.Id}");
        Assert.Equal(HttpStatusCode.NotFound,hidden.StatusCode);
        using var own=await client.GetAsync($"/api/players/me/rating?playerId={owner.Id}");
        Assert.Equal(new RankedRatingView("elo-v1",1000,0,"provisional"),await own.Content.ReadFromJsonAsync<RankedRatingView>());
        using var mutation=await client.PostAsJsonAsync("/api/players/me/rating",new{rating=3000});
        Assert.Equal(HttpStatusCode.MethodNotAllowed,mutation.StatusCode);
    }

    [Fact]
    public async Task RatingHistoryAndStandingArePrivateAndBounded()
    {
        var ranked=new RankedReads();
        using var factory=CreateFactory(new MemoryStore(),ranked);
        using var client=factory.CreateClient();
        using var anonymous=await client.GetAsync("/api/players/me/rating/history");
        Assert.Equal(HttpStatusCode.Unauthorized,anonymous.StatusCode);
        using var anonymousStanding=await client.GetAsync("/api/players/me/rating/standing");
        Assert.Equal(HttpStatusCode.Unauthorized,anonymousStanding.StatusCode);
        var owner=await SignIn(client,Token("owner"));ranked.Owner=owner.Id;
        using var history=await client.GetAsync("/api/players/me/rating/history?limit=1");
        history.EnsureSuccessStatusCode();Assert.True(history.Headers.CacheControl?.NoStore);
        var page=Assert.IsType<RankedRatingHistory>(await history.Content.ReadFromJsonAsync<RankedRatingHistory>());
        Assert.Equal(ranked.Match,Assert.Single(page.Items).MatchId);
        using var standing=await client.GetAsync("/api/players/me/rating/standing");
        standing.EnsureSuccessStatusCode();Assert.True(standing.Headers.CacheControl?.NoStore);
        Assert.Equal(1016,(await standing.Content.ReadFromJsonAsync<RankedRatingStanding>())!.PeakRating);
        foreach(string query in new[]{"limit=0","limit=51","beforePlayed=0","beforePlayed=-1","beforePlayed=no"})
        {
            using var invalid=await client.GetAsync("/api/players/me/rating/history?"+query);
            Assert.Equal(HttpStatusCode.BadRequest,invalid.StatusCode);
        }
        await SignIn(client,Token("other"));
        using var hidden=await client.GetAsync($"/api/players/me/rating/history?playerId={owner.Id}");
        Assert.Empty((await hidden.Content.ReadFromJsonAsync<RankedRatingHistory>())!.Items);
        using var own=await client.GetAsync($"/api/players/me/rating/standing?playerId={owner.Id}");
        Assert.Equal(1000,(await own.Content.ReadFromJsonAsync<RankedRatingStanding>())!.Rating);
    }

    [Fact]
    public async Task RankedResumeRequiresOwnAuthenticatedMembershipAndExactMatch()
    {
        var ranked=new RankedReads();
        using var factory=CreateFactory(new MemoryStore(),ranked,true);
        using var client=factory.CreateClient();
        using var anonymous=await client.PostAsJsonAsync("/api/players/me/ranked-resume",new{matchId=ranked.Match});
        Assert.Equal(HttpStatusCode.Unauthorized,anonymous.StatusCode);
        var owner=await SignIn(client,Token("owner"));ranked.Owner=owner.Id;
        using var valid=await client.PostAsJsonAsync("/api/players/me/ranked-resume",new{matchId=ranked.Match,playerId=Guid.NewGuid()});
        valid.EnsureSuccessStatusCode();Assert.True(valid.Headers.CacheControl?.NoStore);
        Assert.Equal(ranked.Match,(await valid.Content.ReadFromJsonAsync<AdmissionTicket>())!.MatchId);
        using var wrong=await client.PostAsJsonAsync("/api/players/me/ranked-resume",new{matchId=Guid.NewGuid()});
        Assert.Equal(HttpStatusCode.Conflict,wrong.StatusCode);
        await SignIn(client,Token("other"));
        using var stolen=await client.PostAsJsonAsync("/api/players/me/ranked-resume",new{matchId=ranked.Match,playerId=owner.Id});
        Assert.Equal(HttpStatusCode.Conflict,stolen.StatusCode);
        using var machine=await client.PostAsJsonAsync("/internal/ranked/resume-open",new{matchId=ranked.Match,playerId=owner.Id,runToken=ranked.Ticket});
        Assert.Equal(HttpStatusCode.Unauthorized,machine.StatusCode);
    }

    private static async Task<PlayerProfile> SignIn(HttpClient client, string token)
    {
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await client.PostAsync("/api/players/me", null);
        response.EnsureSuccessStatusCode();
        return Assert.IsType<PlayerProfile>(await response.Content.ReadFromJsonAsync<PlayerProfile>());
    }

    private static string Token(string subject, string? flaw = null)
    {
        var claims = new List<Claim> { new("email", "shared@example.test") };
        if (flaw != "subject")
            claims.Add(new Claim("sub", subject));
        var now = DateTime.UtcNow;
        var token = new JwtSecurityToken(
            flaw == "issuer" ? "https://other.example" : Issuer,
            flaw == "audience" ? "other-api" : Audience,
            claims,
            notBefore: now.AddMinutes(-10),
            expires: flaw == "expiry" ? now.AddMinutes(-5) : now.AddMinutes(5),
            signingCredentials: new SigningCredentials(
                flaw == "signature" ? new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(32)) : Key,
                SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static WebApplicationFactory<Program> CreateFactory(MemoryStore store,RankedReads? ranked=null,bool reconnect=false) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(ranked is null?"Testing":"Development");
            if(ranked is not null)
            {
                builder.UseSetting("RankedWorker:Enabled","true");
                builder.UseSetting("RankedWorker:ReconnectEnabled",reconnect?"true":"false");
                builder.UseSetting("RankedWorker:Key",new string('A',64));
                builder.UseSetting("MatchServer:Key",new string('B',64));
            }
            builder.ConfigureTestServices(services =>
            {
                if(ranked is not null)
                {
                    services.RemoveAll<IRankedInvitationCheck>();services.AddSingleton<IRankedInvitationCheck>(ranked);
                    services.RemoveAll<IMatchReceiptReader>();services.AddSingleton<IMatchReceiptReader>(ranked);
                    services.RemoveAll<IRankedIntentQueue>();services.AddSingleton<IRankedIntentQueue>(ranked);
                    services.RemoveAll<IRankedTicketDelivery>();services.AddSingleton<IRankedTicketDelivery>(ranked);
                    services.RemoveAll<IRankedRatingReader>();services.AddSingleton<IRankedRatingReader>(ranked);
                    services.RemoveAll<IRankedResumeStore>();services.AddSingleton<IRankedResumeStore>(ranked);
                }
                services.RemoveAll<IPlayerStore>();
                services.AddSingleton<IPlayerStore>(store);
                services.RemoveAll<IProgressionReader>();
                services.AddSingleton<IProgressionReader>(store);
                services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
                {
                    options.Authority = null;
                    options.ConfigurationManager = null;
                    options.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuer = true, ValidIssuer = Issuer,
                        ValidateAudience = true, ValidAudience = Audience,
                        ValidateIssuerSigningKey = true, IssuerSigningKey = Key,
                        ValidateLifetime = true, RequireExpirationTime = true,
                        RequireSignedTokens = true, ClockSkew = TimeSpan.Zero
                    };
                });
            });
        });

    private sealed class RankedReads:IRankedInvitationCheck,IMatchReceiptReader,IRankedIntentQueue,IRankedTicketDelivery,IRankedRatingReader,IRankedResumeStore
    {
        public Guid Owner;
        public Task<bool> OpenAsync(Guid matchId,Guid playerId,string runToken,CancellationToken ct)=>throw new NotSupportedException();
        public Task<RankedLoadout?> ConsumeAsync(Guid matchId,string ticket,string runToken,CancellationToken ct)=>throw new NotSupportedException();
        public Task<AdmissionTicket?> ClaimAsync(Guid playerId,Guid matchId,CancellationToken ct)=>Task.FromResult<AdmissionTicket?>(playerId==Owner&&matchId==Match?new(Match,Ticket,DateTimeOffset.UtcNow.AddSeconds(10)):null);
        public Task<RankedRatingHistory> GetHistoryAsync(Guid playerId,int limit,long? beforePlayed,CancellationToken ct)=>Task.FromResult(new RankedRatingHistory(playerId==Owner&&(!beforePlayed.HasValue||beforePlayed.Value>1)?[new(Match,"elo-v1",1000,1016,1,DateTimeOffset.UtcNow)]:[],null));
        public Task<RankedRatingStanding> GetStandingAsync(Guid playerId,CancellationToken ct)=>Task.FromResult(playerId==Owner?new RankedRatingStanding("elo-v1",1016,1,"provisional",1016,null,0):new RankedRatingStanding("elo-v1",1000,0,"provisional",1000,null,0));
        Task<RankedRatingView> IRankedRatingReader.GetAsync(Guid playerId,CancellationToken ct)=>Task.FromResult(playerId==Owner?new RankedRatingView("elo-v1",1016,1,"provisional"):new RankedRatingView("elo-v1",1000,0,"provisional"));
        public Task<RankedRatingChange?> GetChangeAsync(Guid playerId,Guid matchId,CancellationToken ct)=>Task.FromResult<RankedRatingChange?>(playerId==Owner&&matchId==Match?new(Match,"elo-v1",1000,1016,1):null);
        public Task<bool> MarkReadyAsync(Guid matchId,string token,CancellationToken ct)=>throw new NotSupportedException();
        public Task<AdmissionTicket?> ClaimOwnTicketAsync(Guid playerId,CancellationToken ct)=>
            Task.FromResult<AdmissionTicket?>(playerId==Owner?new(Match,Ticket,DateTimeOffset.UtcNow.AddSeconds(45)):null);
        public ConcurrentDictionary<Guid,DateTimeOffset> Queued{get;}=new();
        public Task<RankedQueueStatus> GetAsync(Guid playerId,CancellationToken ct)=>
            Task.FromResult(Queued.TryGetValue(playerId,out var expiry)?new RankedQueueStatus("queued",expiry):new RankedQueueStatus("idle"));
        public Task<RankedQueueStatus> JoinAsync(Guid playerId,CancellationToken ct)
        {Queued[playerId]=DateTimeOffset.UtcNow.AddSeconds(90);return GetAsync(playerId,ct);}
        public Task LeaveAsync(Guid playerId,CancellationToken ct)
        {Queued.TryRemove(playerId,out _);return Task.CompletedTask;}
        public readonly Guid Match=Guid.NewGuid();
        public readonly string Ticket=new('C',64);
        public Task<bool> CheckInvitationAsync(Guid matchId,Guid playerId,string ticket,CancellationToken ct)=>
            Task.FromResult(matchId==Match&&playerId==Owner&&ticket==Ticket);
        public Task<MatchHistoryEntry?> GetMatchAsync(Guid playerId,Guid matchId,CancellationToken ct)=>
            Task.FromResult<MatchHistoryEntry?>(playerId==Owner&&matchId==Match?
                new(Match,"deathmatch","ranked","completed",DateTimeOffset.UtcNow,100,"Victory",100,100):null);
    }

    private sealed class MemoryStore : IPlayerStore, IProgressionReader
    {
        public ConcurrentDictionary<ExternalIdentity, PlayerProfile> Profiles { get; } = new();

        public Task<ProgressionSnapshot?> GetAsync(ExternalIdentity identity, CancellationToken cancellationToken) =>
            Task.FromResult<ProgressionSnapshot?>(Profiles.ContainsKey(identity)
                ? new ProgressionSnapshot("test", identity.Subject == "first" ? 100L : 0L, 1, 0, 250,
                    ["noble"], ["smoke"])
                : null);

        public Task<PlayerProfile> FindOrCreateAsync(ExternalIdentity identity, CancellationToken cancellationToken) =>
            Task.FromResult(Profiles.GetOrAdd(identity, _ => new PlayerProfile(Guid.NewGuid(), DateTimeOffset.UtcNow)));
    }
}

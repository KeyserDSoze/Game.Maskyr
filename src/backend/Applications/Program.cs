using Game.Maskyr.Applications.Operations;
using Game.Maskyr.Applications.Matchmaking;
using Game.Maskyr.Business.Matchmaking;
using Game.Maskyr.Infrastructures.Matchmaking;
using Game.Maskyr.Applications.Identity;
using Game.Maskyr.Applications.Progression;
using Game.Maskyr.Applications.Players;
using Game.Maskyr.Business.Operations;
using Game.Maskyr.Business.Players;
using Game.Maskyr.Business.Progression;
using Game.Maskyr.Infrastructures.Operations;
using Game.Maskyr.Infrastructures.Persistence;
using Game.Maskyr.Infrastructures.Players;
using Game.Maskyr.Infrastructures.Progression;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.IdentityModel.Tokens;

var migrate = args is ["--migrate"];
var seasonCommand=args.Length>0&&args[0]=="--create-season";
if(seasonCommand&&args.Length!=4)
    throw new ArgumentException("Usage: --create-season <key> <UTC start> <UTC end>");
var seedCommand=args is ["--seed-test-account"];
var reconcileCommand=args.Length>0&&args[0]=="--reconcile-ranked";
if(reconcileCommand&&args.Length!=2)
    throw new ArgumentException("Usage: --reconcile-ranked <batch size 1-100>");
var builder = WebApplication.CreateBuilder(migrate||seasonCommand||reconcileCommand||seedCommand ? [] : args);
var localAccounts=builder.Configuration.GetValue<bool>("Accounts:Local");
if(localAccounts&&!builder.Environment.IsDevelopment())
    throw new InvalidOperationException("Local accounts are Development only.");

builder.Services.AddSingleton(services =>
{
    var configuration = services.GetRequiredService<IConfiguration>();
    return new PostgresConnection(configuration.GetConnectionString("Maskyr"), configuration["Postgres:Password"]);
});
builder.Services.AddSingleton<IDatabaseProbe, PostgresDatabaseProbe>();
builder.Services.AddSingleton<IPlayerStore, PostgresPlayerStore>();
builder.Services.AddSingleton<IAccountStore, PostgresAccountStore>();
builder.Services.AddSingleton<LocalAccounts>();
builder.Services.AddSingleton<ITrainingRecordStore,PostgresTrainingRecordStore>();
builder.Services.AddSingleton<TrainingRecords>();
builder.Services.AddSingleton<SchemaMigrator>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IMatchmakingStore,PostgresMatchmakingStore>();
builder.Services.AddSingleton<PostgresMatchHistory>();
builder.Services.AddSingleton<IMatchHistory>(s=>s.GetRequiredService<PostgresMatchHistory>());
builder.Services.AddSingleton<IMatchReceiptReader>(s=>s.GetRequiredService<PostgresMatchHistory>());
builder.Services.AddSingleton<IPracticeLobbyStore,PostgresPracticeLobbyStore>();
builder.Services.AddSingleton(new ServerAdmissionCredential(builder.Configuration["MatchServer:Key"]));

builder.Services.AddHealthChecks()
    .AddCheck<PostgresHealthCheck>("postgres", tags: ["ready"], timeout: TimeSpan.FromSeconds(5));

var identity = migrate||seasonCommand||reconcileCommand||seedCommand
    ? IdentityConfiguration.Resolve(null, null, false, false, null)
    : IdentityConfiguration.Resolve(builder.Configuration["Identity:Authority"], builder.Configuration["Identity:Audience"],
        builder.Configuration.GetValue<bool>("Identity:LocalOidc"), builder.Environment.IsDevelopment(),
        builder.Configuration["Identity:LocalIssuer"]);

builder.Services.AddSingleton(ProgressionConfiguration.Load(builder.Configuration));
builder.Services.AddSingleton<PostgresProgressionStore>();
builder.Services.AddSingleton<IProgressionReader>(services => services.GetRequiredService<PostgresProgressionStore>());
// Whole-roster settlement is internal; the optional local ranked worker bridge is separately gated.
builder.Services.AddSingleton<PostgresRankedSettlement>();
builder.Services.AddSingleton<IRankedMatchSettlement>(services=>services.GetRequiredService<PostgresRankedSettlement>());
builder.Services.AddSingleton<IRankedRunSettlement>(services=>services.GetRequiredService<PostgresRankedSettlement>());
builder.Services.AddSingleton<IRankedRunStore,PostgresRankedRunStore>();
builder.Services.AddSingleton<IRankedResumeStore,PostgresRankedResumeStore>();
builder.Services.AddSingleton<PostgresRankedAllocator>();
builder.Services.AddSingleton<IRankedAllocator>(s=>s.GetRequiredService<PostgresRankedAllocator>());
builder.Services.AddSingleton<IRankedCandidateAllocator>(s=>s.GetRequiredService<PostgresRankedAllocator>());
builder.Services.AddSingleton<IRankedTicketDelivery>(s=>s.GetRequiredService<PostgresRankedAllocator>());
builder.Services.AddSingleton<IRankedIntentQueue,PostgresRankedIntentQueue>();
builder.Services.AddSingleton<IRankedInvitationCheck>(s=>s.GetRequiredService<PostgresRankedAllocator>());
builder.Services.AddSingleton<IRankedSeasonStore,PostgresRankedSeasonStore>();
builder.Services.AddSingleton<IRankedRatingReader,PostgresRankedRatingStore>();
builder.Services.AddSingleton<ILoadoutStore,PostgresLoadoutStore>();
builder.Services.AddSingleton<IRankedLoadoutPinning,PostgresRankedLoadoutPinning>();

var authentication=builder.Services.AddAuthentication(localAccounts?"Maskyr":JwtBearerDefaults.AuthenticationScheme);
if(localAccounts)
{
    // Session tokens carry their own prefix; everything else is an OIDC access token.
    authentication.AddPolicyScheme("Maskyr","Maskyr",options=>options.ForwardDefaultSelector=context=>
        context.Request.Headers.Authorization.ToString().StartsWith("Bearer "+LocalAccounts.TokenPrefix,StringComparison.Ordinal)
            ?LocalSessionHandler.SchemeName:JwtBearerDefaults.AuthenticationScheme);
    authentication.AddScheme<AuthenticationSchemeOptions,LocalSessionHandler>(LocalSessionHandler.SchemeName,null);
}
authentication.AddJwtBearer(options =>
{
    // With no authority and no signing keys, authentication fails closed.
    options.Authority = identity.Authority;
    options.Audience = identity.Audience;
    if (identity.MetadataAddress is { } metadataAddress)
        options.MetadataAddress = metadataAddress;
    options.RequireHttpsMetadata = identity.RequireHttpsMetadata;
    options.MapInboundClaims = false;
    options.IncludeErrorDetails = false;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        IgnoreTrailingSlashWhenValidatingAudience = false,
        ValidAudience = identity.Audience,
        ValidateIssuerSigningKey = true,
        RequireSignedTokens = true,
        RequireExpirationTime = true,
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromSeconds(30)
    };
    if (!identity.RequireHttpsMetadata)
    {
        options.TokenValidationParameters.IssuerValidator = (issuer, _, _) =>
            string.Equals(issuer, identity.Authority, StringComparison.Ordinal)
                ? issuer
                : throw new SecurityTokenInvalidIssuerException("Unexpected local issuer.");
    }
    options.Events = new JwtBearerEvents
    {
        OnTokenValidated = context =>
        {
            if (!PlayerEndpoints.TryIdentity(context.Principal, out var player) || player.Issuer == LocalAccounts.Issuer)
                context.Fail("Invalid player identity.");
            return Task.CompletedTask;
        }
    };
});
builder.Services.AddAuthorization();

await using var app = builder.Build();
if (migrate)
{
    await app.Services.GetRequiredService<SchemaMigrator>().MigrateAsync(CancellationToken.None);
    return;
}

if(seasonCommand)
{
    if(!app.Environment.IsDevelopment())throw new InvalidOperationException("Season CLI is local development only.");
    const string format="yyyy-MM-dd'T'HH:mm:ss'Z'";
    var style=System.Globalization.DateTimeStyles.AssumeUniversal|System.Globalization.DateTimeStyles.AdjustToUniversal;
    if(!DateTimeOffset.TryParseExact(args[2],format,System.Globalization.CultureInfo.InvariantCulture,style,out var starts)||
        !DateTimeOffset.TryParseExact(args[3],format,System.Globalization.CultureInfo.InvariantCulture,style,out var ends))
        throw new ArgumentException("Expected UTC timestamps with seconds and Z suffix.");
    if(!await app.Services.GetRequiredService<IRankedSeasonStore>().CreateAsync(args[1],starts,ends,CancellationToken.None))
        throw new InvalidOperationException("Season window rejected.");
    Console.WriteLine("Ranked season provisioned.");
    return;
}

if(seedCommand)
{
    if(!localAccounts)throw new InvalidOperationException("The test account needs local accounts.");
    await app.Services.GetRequiredService<LocalAccounts>().SeedTestAccountAsync(CancellationToken.None);
    Console.WriteLine("Test account ready.");
    return;
}

if(reconcileCommand)
{
    if(!app.Environment.IsDevelopment())throw new InvalidOperationException("Ranked reconciliation CLI is local development only.");
    if(!int.TryParse(args[1],System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out var limit)||
        limit<1||limit>Game.Maskyr.Domains.Progression.RankedRunRules.ReconciliationLimit)
        throw new ArgumentException("Expected a batch size between 1 and 100.");
    int closed=await app.Services.GetRequiredService<IRankedRunStore>().ReconcileExpiredAsync(limit,CancellationToken.None);
    Console.WriteLine($"Expired ranked runs reconciled: {closed}");
    return;
}

app.UseAuthentication();
app.UseAuthorization();

// Infrastructure probes are intentionally anonymous, static and free of player data.
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") });
app.MapPlayers();
if(localAccounts)
{
    app.MapAccounts();
    app.MapGameHome();
}
app.MapProgression();
app.MapSeason();
app.MapRating();
app.MapRankedWorker();
app.MapLoadout();
app.MapMatchmaking();
app.MapMatchHistory();
app.MapTrainingRecords();
app.MapLobbies();

await app.RunAsync();

public partial class Program { }

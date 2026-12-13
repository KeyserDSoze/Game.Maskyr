using Game.Maskyr.Applications.Operations;
using Game.Maskyr.Applications.Players;
using Game.Maskyr.Business.Operations;
using Game.Maskyr.Business.Players;
using Game.Maskyr.Infrastructures.Operations;
using Game.Maskyr.Infrastructures.Persistence;
using Game.Maskyr.Infrastructures.Players;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.IdentityModel.Tokens;

var migrate = args is ["--migrate"];
var builder = WebApplication.CreateBuilder(migrate ? [] : args);

builder.Services.AddSingleton(services =>
{
    var configuration = services.GetRequiredService<IConfiguration>();
    return new PostgresConnection(configuration.GetConnectionString("Maskyr"), configuration["Postgres:Password"]);
});
builder.Services.AddSingleton<IDatabaseProbe, PostgresDatabaseProbe>();
builder.Services.AddSingleton<IPlayerStore, PostgresPlayerStore>();
builder.Services.AddSingleton<SchemaMigrator>();

builder.Services.AddHealthChecks()
    .AddCheck<PostgresHealthCheck>("postgres", tags: ["ready"], timeout: TimeSpan.FromSeconds(5));

var authority = builder.Configuration["Identity:Authority"];
var audience = builder.Configuration["Identity:Audience"];
if (!migrate && (!string.IsNullOrWhiteSpace(authority) || !string.IsNullOrWhiteSpace(audience)) &&
    (string.IsNullOrWhiteSpace(audience) || !Uri.TryCreate(authority, UriKind.Absolute, out var authorityUri) ||
        authorityUri.Scheme != Uri.UriSchemeHttps || string.IsNullOrEmpty(authorityUri.Host)))
    throw new InvalidOperationException("Identity requires an HTTPS authority and a dedicated API audience.");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
{
    // With no authority and no signing keys, authentication fails closed.
    if (!string.IsNullOrWhiteSpace(authority) && !string.IsNullOrWhiteSpace(audience))
    {
        options.Authority = authority;
        options.Audience = audience;
    }

    options.RequireHttpsMetadata = true;
    options.MapInboundClaims = false;
    options.IncludeErrorDetails = false;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        IgnoreTrailingSlashWhenValidatingAudience = false,
        ValidAudience = audience,
        ValidateIssuerSigningKey = true,
        RequireSignedTokens = true,
        RequireExpirationTime = true,
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromSeconds(30)
    };
    options.Events = new JwtBearerEvents
    {
        OnTokenValidated = context =>
        {
            if (!PlayerEndpoints.TryIdentity(context.Principal, out _))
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

app.UseAuthentication();
app.UseAuthorization();

// Infrastructure probes are intentionally anonymous, static and free of player data.
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") });
app.MapPlayers();

await app.RunAsync();

public partial class Program { }

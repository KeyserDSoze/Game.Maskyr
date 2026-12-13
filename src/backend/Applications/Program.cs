using Game.Maskyr.Applications.Operations;
using Game.Maskyr.Business.Operations;
using Game.Maskyr.Infrastructures.Operations;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<IDatabaseProbe>(services =>
{
    var configuration = services.GetRequiredService<IConfiguration>();
    return new PostgresDatabaseProbe(
        configuration.GetConnectionString("Maskyr"),
        configuration["Postgres:Password"]);
});

builder.Services.AddHealthChecks()
    .AddCheck<PostgresHealthCheck>("postgres", tags: ["ready"], timeout: TimeSpan.FromSeconds(5));

var app = builder.Build();

// Infrastructure probes are intentionally anonymous, static and free of player data.
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") });

app.Run();

public partial class Program { }

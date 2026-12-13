using Game.Maskyr.Business.Operations;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Game.Maskyr.Applications.Operations;

internal sealed class PostgresHealthCheck(IDatabaseProbe probe) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            await probe.CheckAsync(cancellationToken);
            return HealthCheckResult.Healthy();
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Do not expose connection details or provider exception messages in public probes.
            return HealthCheckResult.Unhealthy("Database unavailable.");
        }
    }
}

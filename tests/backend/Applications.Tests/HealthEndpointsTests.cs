using System.Net;
using Game.Maskyr.Business.Operations;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Game.Maskyr.Applications.Tests;

public sealed class HealthEndpointsTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Liveness_does_not_depend_on_database(bool available)
    {
        var probe = new StubDatabaseProbe(available);
        using var factory = CreateFactory(probe);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/health/live", TestContextToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(0, probe.Calls);
    }

    [Theory]
    [InlineData(true, HttpStatusCode.OK, "Healthy")]
    [InlineData(false, HttpStatusCode.ServiceUnavailable, "Unhealthy")]
    public async Task Readiness_reports_database_availability(bool available, HttpStatusCode expected, string status)
    {
        var probe = new StubDatabaseProbe(available);
        using var factory = CreateFactory(probe);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/health/ready", TestContextToken);
        var body = await response.Content.ReadAsStringAsync(TestContextToken);

        Assert.Equal(expected, response.StatusCode);
        Assert.Equal(status, body);
        Assert.Equal(1, probe.Calls);
        Assert.DoesNotContain("private connection details", body);
    }

    [Fact]
    public async Task Unknown_routes_are_not_exposed()
    {
        using var factory = CreateFactory(new StubDatabaseProbe(true));
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/api/players", TestContextToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private static CancellationToken TestContextToken => CancellationToken.None;

    private static WebApplicationFactory<Program> CreateFactory(StubDatabaseProbe probe) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IDatabaseProbe>();
                services.AddSingleton<IDatabaseProbe>(probe);
            });
        });

    private sealed class StubDatabaseProbe(bool available) : IDatabaseProbe
    {
        public int Calls { get; private set; }

        public Task CheckAsync(CancellationToken cancellationToken)
        {
            Calls++;
            return available
                ? Task.CompletedTask
                : Task.FromException(new InvalidOperationException("private connection details"));
        }
    }
}

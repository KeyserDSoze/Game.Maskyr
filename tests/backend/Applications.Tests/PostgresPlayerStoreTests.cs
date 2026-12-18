using Game.Maskyr.Domains.Players;
using Game.Maskyr.Infrastructures.Persistence;
using Game.Maskyr.Infrastructures.Players;
using Xunit;

namespace Game.Maskyr.Applications.Tests;

[Trait("Category", "Postgres")]
public sealed class PostgresPlayerStoreTests
{
    [Fact]
    public async Task Migrations_are_repeatable_and_profiles_survive_repository_instances()
    {
        using var connection = OpenTestConnection();
        await new SchemaMigrator(connection).MigrateAsync(CancellationToken.None);
        await new SchemaMigrator(connection).MigrateAsync(CancellationToken.None);
        var identity = Identity("https://issuer.example", Guid.NewGuid().ToString("N"));
        var first = await new PostgresPlayerStore(connection).FindOrCreateAsync(identity, CancellationToken.None);
        using var anotherConnection = OpenTestConnection();
        var again = await new PostgresPlayerStore(anotherConnection).FindOrCreateAsync(identity, CancellationToken.None);
        Assert.Equal(first, again);
    }

    [Fact]
    public async Task Concurrent_first_sign_in_creates_one_profile()
    {
        using var connection = OpenTestConnection();
        await new SchemaMigrator(connection).MigrateAsync(CancellationToken.None);
        var identity = Identity("https://issuer.example", Guid.NewGuid().ToString("N"));
        var store = new PostgresPlayerStore(connection);
        var results = await Task.WhenAll(Enumerable.Range(0, 12)
            .Select(_ => store.FindOrCreateAsync(identity, CancellationToken.None)));
        Assert.Single(results.Select(x => x.Id).Distinct());
        await using var db = await connection.OpenAsync(CancellationToken.None);
        await using var command = db.CreateCommand();
        command.CommandText = "SELECT count(*) FROM maskyr_external_identities WHERE issuer = @issuer AND subject = @subject";
        command.Parameters.AddWithValue("issuer", identity.Issuer);
        command.Parameters.AddWithValue("subject", identity.Subject);
        Assert.Equal(1L, Assert.IsType<long>(await command.ExecuteScalarAsync()));
    }

    [Fact]
    public async Task Same_subject_from_different_issuers_or_case_is_not_merged()
    {
        using var connection = OpenTestConnection();
        await new SchemaMigrator(connection).MigrateAsync(CancellationToken.None);
        var subject = "User" + Guid.NewGuid().ToString("N");
        var store = new PostgresPlayerStore(connection);
        var a = await store.FindOrCreateAsync(Identity("https://one.example", subject), CancellationToken.None);
        var b = await store.FindOrCreateAsync(Identity("https://two.example", subject), CancellationToken.None);
        var c = await store.FindOrCreateAsync(Identity("https://one.example", subject.ToLowerInvariant()), CancellationToken.None);
        Assert.Equal(3, new[] { a.Id, b.Id, c.Id }.Distinct().Count());
    }

    private static ExternalIdentity Identity(string issuer, string subject)
    {
        Assert.True(ExternalIdentity.TryCreate(issuer, subject, out var identity));
        return identity!;
    }

    private static PostgresConnection OpenTestConnection() =>
        new(Environment.GetEnvironmentVariable("MASKYR_TEST_POSTGRES")
            ?? throw new InvalidOperationException("Run scripts/smoke.sh against an isolated test database."), null);
}

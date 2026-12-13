using Game.Maskyr.Domains.Players;
using Game.Maskyr.Domains.Progression;
using Game.Maskyr.Infrastructures.Persistence;
using Game.Maskyr.Infrastructures.Players;
using Game.Maskyr.Infrastructures.Progression;
using Xunit;

namespace Game.Maskyr.Applications.Tests;

[Trait("Category", "Postgres")]
public sealed class PostgresProgressionTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private static ProgressionPolicy Policy(string version = "test-v1", int win = 100) =>
        new(version, win, 40, [0L, 250L, 500L],
            [new("noble", UnlockKind.Character, 1), new("smoke", UnlockKind.Skill, 1),
             new("decoy", UnlockKind.Skill, 2), new("alchemist", UnlockKind.Character, 3)]);

    [Fact]
    public async Task Wins_and_losses_persist_across_connections_and_unlock_content()
    {
        using var db = OpenDatabase();
        var (identity, player) = await CreatePlayer(db);
        var store = new PostgresProgressionStore(db, Policy());
        var initial = await store.GetAsync(identity, Ct);
        Assert.NotNull(initial);
        Assert.Equal(0L, initial.TotalXp);
        Assert.Equal(1, initial.Level);

        await store.SettleAsync(Guid.NewGuid(), player.Id, MatchOutcome.Victory, Ct);
        await store.SettleAsync(Guid.NewGuid(), player.Id, MatchOutcome.Defeat, Ct);
        await store.SettleAsync(Guid.NewGuid(), player.Id, MatchOutcome.Victory, Ct);
        var result = await store.SettleAsync(Guid.NewGuid(), player.Id, MatchOutcome.Defeat, Ct);
        Assert.Equal(280L, result.TotalXpAfter);
        using var other = OpenDatabase();
        var snapshot = await new PostgresProgressionStore(other, Policy()).GetAsync(identity, Ct);
        Assert.NotNull(snapshot);
        Assert.Equal(280L, snapshot.TotalXp);
        Assert.Equal(2, snapshot.Level);
        Assert.Contains("decoy", snapshot.UnlockedSkills);
    }

    [Fact]
    public async Task Concurrent_duplicate_delivery_awards_once_and_returns_original_receipt()
    {
        using var db = OpenDatabase();
        var (identity, player) = await CreatePlayer(db);
        var store = new PostgresProgressionStore(db, Policy());
        var match = Guid.NewGuid();
        var receipts = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ =>
            store.SettleAsync(match, player.Id, MatchOutcome.Victory, Ct)));
        Assert.All(receipts, x => Assert.Equal(receipts[0], x));
        Assert.Equal(100L, (await store.GetAsync(identity, Ct))!.TotalXp);
        Assert.Equal(1L, await LedgerCount(db, player.Id));
        await store.SettleAsync(Guid.NewGuid(), player.Id, MatchOutcome.Defeat, Ct);
        var replay = await new PostgresProgressionStore(db, Policy("test-v2", 150))
            .SettleAsync(match, player.Id, MatchOutcome.Victory, Ct);
        Assert.Equal(receipts[0], replay);
        Assert.Equal(140L, (await store.GetAsync(identity, Ct))!.TotalXp);
    }

    [Fact]
    public async Task Conflicting_replay_is_rejected_without_changing_xp()
    {
        using var db = OpenDatabase();
        var (identity, player) = await CreatePlayer(db);
        var store = new PostgresProgressionStore(db, Policy());
        var match = Guid.NewGuid();
        await store.SettleAsync(match, player.Id, MatchOutcome.Defeat, Ct);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.SettleAsync(match, player.Id, MatchOutcome.Victory, Ct));
        Assert.Equal(40L, (await store.GetAsync(identity, Ct))!.TotalXp);
        Assert.Equal(1L, await LedgerCount(db, player.Id));
    }

    [Fact]
    public async Task Concurrent_distinct_matches_do_not_lose_rewards_and_same_match_can_reward_multiple_players()
    {
        using var db = OpenDatabase();
        var (identity, player) = await CreatePlayer(db);
        var (otherIdentity, otherPlayer) = await CreatePlayer(db);
        var store = new PostgresProgressionStore(db, Policy());
        var matches = Enumerable.Range(0, 8).Select(_ => Guid.NewGuid()).ToArray();
        await Task.WhenAll(matches.Select(match => store.SettleAsync(match, player.Id, MatchOutcome.Defeat, Ct)));
        await store.SettleAsync(matches[0], otherPlayer.Id, MatchOutcome.Victory, Ct);
        Assert.Equal(320L, (await store.GetAsync(identity, Ct))!.TotalXp);
        Assert.Equal(100L, (await store.GetAsync(otherIdentity, Ct))!.TotalXp);
        Assert.Equal(8L, await LedgerCount(db, player.Id));
    }

    [Fact]
    public async Task Overflow_and_invalid_player_leave_no_ledger_entry()
    {
        using var db = OpenDatabase();
        var (identity, player) = await CreatePlayer(db);
        var store = new PostgresProgressionStore(db, Policy());
        await using (var connection = await db.OpenAsync(Ct))
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "UPDATE maskyr_players SET total_xp = @xp WHERE id = @id";
            command.Parameters.AddWithValue("xp", long.MaxValue);
            command.Parameters.AddWithValue("id", player.Id);
            await command.ExecuteNonQueryAsync(Ct);
        }
        await Assert.ThrowsAsync<OverflowException>(() =>
            store.SettleAsync(Guid.NewGuid(), player.Id, MatchOutcome.Victory, Ct));
        Assert.Equal(long.MaxValue, (await store.GetAsync(identity, Ct))!.TotalXp);
        Assert.Equal(0L, await LedgerCount(db, player.Id));
        var absent = Guid.NewGuid();
        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            store.SettleAsync(Guid.NewGuid(), absent, MatchOutcome.Victory, Ct));
        Assert.Equal(0L, await LedgerCount(db, absent));
    }

    [Fact]
    public async Task Unknown_identity_read_does_not_create_player()
    {
        using var db = OpenDatabase();
        await new SchemaMigrator(db).MigrateAsync(Ct);
        var store = new PostgresProgressionStore(db, Policy());
        Assert.Null(await store.GetAsync(NewIdentity(), Ct));
    }

    [Fact]
    public async Task Earned_unlocks_survive_policy_threshold_changes()
    {
        using var db = OpenDatabase();
        var (identity, player) = await CreatePlayer(db);
        var store = new PostgresProgressionStore(db, Policy());
        for (var i = 0; i < 5; i++)
            await store.SettleAsync(Guid.NewGuid(), player.Id, MatchOutcome.Victory, Ct);
        var changed = new ProgressionPolicy("test-v2", 100, 40, [0L, 1000L, 2000L],
            [new("noble", UnlockKind.Character, 1), new("smoke", UnlockKind.Skill, 1),
             new("decoy", UnlockKind.Skill, 2), new("alchemist", UnlockKind.Character, 3)]);
        var snapshot = await new PostgresProgressionStore(db, changed).GetAsync(identity, Ct);
        Assert.NotNull(snapshot);
        Assert.Equal(1, snapshot.Level);
        Assert.Contains("alchemist", snapshot.UnlockedCharacters);
        Assert.Contains("decoy", snapshot.UnlockedSkills);
    }

    private static ExternalIdentity NewIdentity()
    {
        Assert.True(ExternalIdentity.TryCreate("https://progression.test", Guid.NewGuid().ToString("N"), out var identity));
        return identity!;
    }

    private static async Task<(ExternalIdentity, PlayerProfile)> CreatePlayer(PostgresConnection db)
    {
        await new SchemaMigrator(db).MigrateAsync(Ct);
        var identity = NewIdentity();
        return (identity, await new PostgresPlayerStore(db).FindOrCreateAsync(identity, Ct));
    }

    private static PostgresConnection OpenDatabase() =>
        new(Environment.GetEnvironmentVariable("MASKYR_TEST_POSTGRES")
            ?? throw new InvalidOperationException("Run scripts/smoke.sh against an isolated test database."), null);

    private static async Task<long> LedgerCount(PostgresConnection db, Guid id)
    {
        await using var connection = await db.OpenAsync(Ct);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT count(*) FROM maskyr_xp_ledger WHERE player_id = @id";
        command.Parameters.AddWithValue("id", id);
        return Assert.IsType<long>(await command.ExecuteScalarAsync(Ct));
    }
}

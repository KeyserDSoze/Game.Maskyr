using Game.Maskyr.Domains.Players;
using Game.Maskyr.Domains.Progression;
using Game.Maskyr.Infrastructures.Persistence;
using Game.Maskyr.Infrastructures.Players;
using Game.Maskyr.Infrastructures.Progression;
using Xunit;

namespace Game.Maskyr.Applications.Tests;

[Trait("Category","Postgres")]
public sealed class PostgresLoadoutTests
{
    private static readonly CancellationToken Ct=CancellationToken.None;
    private static ProgressionPolicy Policy()=>new("test-v1",100,40,[0L,250L],
        [new("noble",UnlockKind.Character,1),new("phantom",UnlockKind.Character,2),
         new("disguise",UnlockKind.Skill,1),new("smoke",UnlockKind.Skill,1),new("blink",UnlockKind.Skill,2)]);
    private static PostgresConnection Database()=>new(Environment.GetEnvironmentVariable("MASKYR_TEST_POSTGRES")
        ?? throw new InvalidOperationException("Run the isolated PostgreSQL smoke script."),null);
    private static async Task<Guid> Player(PostgresConnection db)
    {
        await new SchemaMigrator(db).MigrateAsync(Ct);
        Assert.True(ExternalIdentity.TryCreate("https://loadout.test",Guid.NewGuid().ToString("N"),out var identity));
        return (await new PostgresPlayerStore(db).FindOrCreateAsync(identity!,Ct)).Id;
    }
    [Fact]
    public async Task ValidChoicePersistsAndLockedChoiceDoesNotOverwriteIt()
    {
        using var db=Database();
        var player=await Player(db);
        var policy=Policy();var store=new PostgresLoadoutStore(db,policy);
        var initial=await store.GetAsync(player,Ct);
        Assert.Equal("noble",initial.CharacterId);
        Assert.True(await store.SaveAsync(player,new("noble",["smoke"]),Ct));
        Assert.False(await store.SaveAsync(player,new("phantom",["blink"]),Ct));
        Assert.Equal(new[]{"smoke"},(await new PostgresLoadoutStore(db,policy).GetAsync(player,Ct)).Skills);
        var progression=new PostgresProgressionStore(db,policy);
        for(int i=0;i<3;i++)await progression.SettleAsync(Guid.NewGuid(),player,MatchOutcome.Victory,Ct);
        Assert.True(await store.SaveAsync(player,new("phantom",["blink","disguise"]),Ct));
        Assert.Equal("phantom",(await store.GetAsync(player,Ct)).CharacterId);
    }
    [Fact]
    public async Task IndependentPlayersDoNotShareSelections()
    {
        using var db=Database();
        var a=await Player(db);var b=await Player(db);
        var store=new PostgresLoadoutStore(db,Policy());
        Assert.True(await store.SaveAsync(a,new("noble",["smoke"]),Ct));
        Assert.Equal(new[]{"disguise","smoke"},(await store.GetAsync(b,Ct)).Skills);
    }
}

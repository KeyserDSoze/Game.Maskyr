using Game.Maskyr.Business.Operations;
using Game.Maskyr.Infrastructures.Persistence;

namespace Game.Maskyr.Infrastructures.Operations;

public sealed class PostgresDatabaseProbe(PostgresConnection database) : IDatabaseProbe
{
    public async Task CheckAsync(CancellationToken cancellationToken)
    {
        await using var connection = await database.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT 1";
        await command.ExecuteScalarAsync(cancellationToken);
    }
}

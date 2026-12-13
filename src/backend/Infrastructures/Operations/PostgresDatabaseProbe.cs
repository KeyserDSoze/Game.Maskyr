using Game.Maskyr.Business.Operations;
using Npgsql;

namespace Game.Maskyr.Infrastructures.Operations;

public sealed class PostgresDatabaseProbe : IDatabaseProbe, IDisposable
{
    private readonly Lazy<NpgsqlDataSource> _dataSource;

    public PostgresDatabaseProbe(string? connectionString, string? password)
    {
        _dataSource = new Lazy<NpgsqlDataSource>(() =>
        {
            if (string.IsNullOrWhiteSpace(connectionString))
                throw new InvalidOperationException("Database connection is not configured.");

            var settings = new NpgsqlConnectionStringBuilder(connectionString)
            {
                Timeout = 3,
                CommandTimeout = 3
            };

            if (password is not null)
                settings.Password = password;

            return NpgsqlDataSource.Create(settings.ConnectionString);
        });
    }

    public async Task CheckAsync(CancellationToken cancellationToken)
    {
        await using var connection = await _dataSource.Value.OpenConnectionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT 1";
        await command.ExecuteScalarAsync(cancellationToken);
    }

    public void Dispose()
    {
        if (_dataSource.IsValueCreated)
            _dataSource.Value.Dispose();
    }
}

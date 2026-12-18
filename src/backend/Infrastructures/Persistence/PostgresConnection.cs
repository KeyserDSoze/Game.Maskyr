using Npgsql;

namespace Game.Maskyr.Infrastructures.Persistence;

public sealed class PostgresConnection : IDisposable
{
    private readonly Lazy<NpgsqlDataSource> _dataSource;

    public PostgresConnection(string? connectionString, string? password)
    {
        _dataSource = new Lazy<NpgsqlDataSource>(() =>
        {
            if (string.IsNullOrWhiteSpace(connectionString))
                throw new InvalidOperationException("Database connection is not configured.");

            var settings = new NpgsqlConnectionStringBuilder(connectionString)
            {
                Timeout = 3,
                CommandTimeout = 5
            };
            if (password is not null)
                settings.Password = password;

            return NpgsqlDataSource.Create(settings.ConnectionString);
        });
    }

    public ValueTask<NpgsqlConnection> OpenAsync(CancellationToken cancellationToken) =>
        _dataSource.Value.OpenConnectionAsync(cancellationToken);

    public void Dispose()
    {
        if (_dataSource.IsValueCreated)
            _dataSource.Value.Dispose();
    }
}

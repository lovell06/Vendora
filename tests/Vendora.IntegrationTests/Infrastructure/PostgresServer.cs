using Npgsql;
using Testcontainers.PostgreSql;
using Vendora.IntegrationTests.Infrastructure;

[assembly: AssemblyFixture(typeof(PostgresServer))]

namespace Vendora.IntegrationTests.Infrastructure;

// One PostgreSQL container for the whole run, on the same version as composes/infra/postgres.yaml.
// Every test asks for its own database, so tests can run in parallel without seeing each other's rows.
public sealed class PostgresServer : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:18").Build();

    public async ValueTask InitializeAsync() => await _container.StartAsync();

    public async ValueTask DisposeAsync() => await _container.DisposeAsync();

    public async Task<string> CreateDatabaseAsync(CancellationToken ct)
    {
        var name = $"test_{Guid.NewGuid():N}";

        await using var connection = new NpgsqlConnection(_container.GetConnectionString());
        await connection.OpenAsync(ct);

        await using var command = connection.CreateCommand();
        command.CommandText = $"CREATE DATABASE {name}";
        await command.ExecuteNonQueryAsync(ct);

        // Each database has its own pool, and a pool keeps idle connections for five minutes by default.
        // Those of finished tests would add up to the server's limit of 100, so let go of them at once.
        return new NpgsqlConnectionStringBuilder(_container.GetConnectionString())
        {
            Database = name,
            ConnectionIdleLifetime = 1,
            ConnectionPruningInterval = 1
        }.ConnectionString;
    }
}

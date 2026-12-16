using Microsoft.EntityFrameworkCore;
using Npgsql;
using Nina.Infrastructure.Persistence;

namespace Nina.IntegrationTests.Persistence;

internal sealed class PostgresTestDatabase : IAsyncDisposable
{
    public const string ConnectionStringVariable = "NINA_TEST_POSTGRES";

    private readonly string _maintenanceConnectionString;
    private readonly string _databaseName;

    private PostgresTestDatabase(
        string maintenanceConnectionString,
        string databaseName,
        string connectionString)
    {
        _maintenanceConnectionString = maintenanceConnectionString;
        _databaseName = databaseName;
        ConnectionString = connectionString;
    }

    public string ConnectionString { get; }

    public static async Task<PostgresTestDatabase?> TryCreateAsync()
    {
        var adminConnectionString = Environment.GetEnvironmentVariable(ConnectionStringVariable);
        if (string.IsNullOrWhiteSpace(adminConnectionString))
        {
            return null;
        }

        var databaseName = $"nina_concurrency_{Guid.NewGuid():N}";
        var maintenanceConnectionString = new NpgsqlConnectionStringBuilder(adminConnectionString)
        {
            Database = "postgres",
            Pooling = false,
        }.ConnectionString;

        await using (var connection = new NpgsqlConnection(maintenanceConnectionString))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = $"CREATE DATABASE \"{databaseName}\"";
            await command.ExecuteNonQueryAsync();
        }

        var connectionString = new NpgsqlConnectionStringBuilder(adminConnectionString)
        {
            Database = databaseName,
        }.ConnectionString;

        var database = new PostgresTestDatabase(
            maintenanceConnectionString,
            databaseName,
            connectionString);

        try
        {
            await using var context = database.CreateContext();
            await context.Database.EnsureCreatedAsync();
            return database;
        }
        catch
        {
            await database.DisposeAsync();
            throw;
        }
    }

    public NinaDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<NinaDbContext>()
            .UseNpgsql(ConnectionString)
            .Options;

        return new NinaDbContext(options);
    }

    public async ValueTask DisposeAsync()
    {
        NpgsqlConnection.ClearAllPools();

        await using var connection = new NpgsqlConnection(_maintenanceConnectionString);
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = $"DROP DATABASE IF EXISTS \"{_databaseName}\" WITH (FORCE)";
        await command.ExecuteNonQueryAsync();
    }
}

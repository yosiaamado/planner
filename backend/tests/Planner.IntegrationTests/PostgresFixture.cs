using Microsoft.EntityFrameworkCore;
using Npgsql;
using Planner.Infrastructure.Persistence;
using Testcontainers.PostgreSql;

namespace Planner.IntegrationTests;

// One Postgres container per test process; the template database is migrated once and every fixture clones it.
public static class PostgresFixture
{
    private const string Template = "planner_template";
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static readonly SemaphoreSlim CloneGate = new(1, 1);
    private static PostgreSqlContainer? _container;
    private static bool _templateReady;

    public static async Task<string> CreateDatabaseAsync()
    {
        await EnsureTemplateAsync();
        var name = $"planner_{Guid.NewGuid():N}";
        // Postgres refuses a second clone of the same template while one is running (55006).
        await CloneGate.WaitAsync();
        try
        {
            await using var admin = new NpgsqlConnection(Connection("postgres"));
            await admin.OpenAsync();
            await using var cmd = new NpgsqlCommand($"CREATE DATABASE \"{name}\" TEMPLATE {Template}", admin);
            await cmd.ExecuteNonQueryAsync();
        }
        finally
        {
            CloneGate.Release();
        }

        return Connection(name);
    }

    private static string Connection(string database) =>
        new NpgsqlConnectionStringBuilder(_container!.GetConnectionString())
        {
            Database = database, Pooling = true, MaxPoolSize = 20, Timeout = 60, CommandTimeout = 120,
        }.ConnectionString;

    private static async Task EnsureTemplateAsync()
    {
        await Gate.WaitAsync();
        try
        {
            if (_templateReady)
            {
                return;
            }

            _container = new PostgreSqlBuilder("postgres:17")
                .WithCommand("-c", "fsync=off", "-c", "synchronous_commit=off", "-c", "full_page_writes=off", "-c", "max_connections=300")
                .Build();
            await _container.StartAsync();

            await using (var admin = new NpgsqlConnection(Connection("postgres")))
            {
                await admin.OpenAsync();
                await using var cmd = new NpgsqlCommand($"CREATE DATABASE {Template}", admin);
                await cmd.ExecuteNonQueryAsync();
            }

            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseNpgsql(Connection(Template))
                .UseSnakeCaseNamingConvention()
                .Options;
            await using (var db = new AppDbContext(options))
            {
                await db.Database.MigrateAsync();
            }

            NpgsqlConnection.ClearAllPools();
            _templateReady = true;
        }
        finally
        {
            Gate.Release();
        }
    }
}

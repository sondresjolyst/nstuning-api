using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using nstuning_api.Models;
using Testcontainers.PostgreSql;
using Xunit;

namespace nstuning_api.Tests;

/// <summary>
/// One Postgres container for the tests that need real database behaviour, such as locks.
/// Every context from <see cref="NewContextAsync"/> gets its own database, built by the migrations.
/// </summary>
public sealed class PostgresDatabase : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:18")
        .WithLogger(NullLogger.Instance)
        .Build();

    public ValueTask InitializeAsync() => new(_container.StartAsync());

    public ValueTask DisposeAsync() => _container.DisposeAsync();

    public async Task<ApplicationDbContext> NewContextAsync()
    {
        var connectionString = new NpgsqlConnectionStringBuilder(_container.GetConnectionString())
        {
            Database = $"test_{Guid.NewGuid():N}",
            Pooling = false
        }.ConnectionString;

        var db = Create(connectionString);
        await db.Database.MigrateAsync();
        return db;
    }

    public ApplicationDbContext NewContextOn(ApplicationDbContext existing, string? applicationName = null) =>
        Create(new NpgsqlConnectionStringBuilder(existing.Database.GetConnectionString()!)
        {
            ApplicationName = applicationName
        }.ConnectionString);

    private static ApplicationDbContext Create(string connectionString) =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(connectionString)
            .Options);
}

[CollectionDefinition("postgres")]
public sealed class PostgresCollection : ICollectionFixture<PostgresDatabase>;

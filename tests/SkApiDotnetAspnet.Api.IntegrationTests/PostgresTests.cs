using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace SkApiDotnetAspnet.Api.IntegrationTests;

/// <summary>One Postgres container for the class: EF Core migrations, the items query, ping (test-strategy-v2).</summary>
public sealed class PostgresTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18").Build();

    public async ValueTask InitializeAsync() => await _postgres.StartAsync(TestContext.Current.CancellationToken);

    public async ValueTask DisposeAsync() => await _postgres.DisposeAsync();

    [Fact]
    public async Task MigrationsSeedAndQuery()
    {
        var ct = TestContext.Current.CancellationToken;
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_postgres.GetConnectionString()).Options;
        await using var db = new AppDbContext(options);
        await db.Database.MigrateAsync(ct);
        var repo = new EfItemRepository(db);
        var items = await repo.ListItemsAsync(20, ct);
        Assert.Equal(["apple", "banana", "cherry"], items.Select(i => i.Name));
        Assert.Equal(2, (await repo.ListItemsAsync(2, ct)).Count);
        await repo.PingAsync(ct);
    }
}

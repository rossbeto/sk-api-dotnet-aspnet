using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace SkApiDotnetAspnet.Api.Tests;

/// <summary>Without a database: every failure becomes DatabaseUnavailableException (503), within the 2 s timeout.</summary>
public sealed class EfItemRepositoryTests : IAsyncDisposable
{
    // Port 9 (discard) is closed on a normal machine: connections are refused at once.
    private readonly AppDbContext _db = new(new DbContextOptionsBuilder<AppDbContext>()
        .UseNpgsql("Host=127.0.0.1;Port=9;Database=app;Username=app;Timeout=2").Options);

    public ValueTask DisposeAsync() => _db.DisposeAsync();

    [Fact]
    public async Task ListItemsWithoutADatabaseIsUnavailable() =>
        await Assert.ThrowsAsync<DatabaseUnavailableException>(() =>
            new EfItemRepository(_db).ListItemsAsync(5, TestContext.Current.CancellationToken));

    [Fact]
    public async Task PingWithoutADatabaseIsUnavailable() =>
        await Assert.ThrowsAsync<DatabaseUnavailableException>(() =>
            new EfItemRepository(_db).PingAsync(TestContext.Current.CancellationToken));

    [Fact]
    public void TheModelMapsTheItemsTable()
    {
        var entity = _db.Model.FindEntityType(typeof(ItemRow));
        Assert.Equal("items", entity?.GetTableName());
        Assert.Equal("created_at", entity?.FindProperty(nameof(ItemRow.CreatedAt))?.GetColumnName());
    }

    [Fact]
    public async Task WithoutAFakeTheAppUsesEfCore()
    {
        var settings = Settings.Load(new Dictionary<string, string> { ["APP_ENV"] = "local", ["LOG_FORMAT"] = "json" }, _ => null);
        await using var app = App.Build(settings, [], configure: b => b.WebHost.UseTestServer());
        using var scope = app.Services.CreateScope();
        Assert.IsType<EfItemRepository>(scope.ServiceProvider.GetRequiredService<IItemRepository>());
    }
}

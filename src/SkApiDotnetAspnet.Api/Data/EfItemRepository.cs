using System.Data.Common;
using Microsoft.EntityFrameworkCore;

namespace SkApiDotnetAspnet.Api.Data;

/// <summary><see cref="IItemRepository"/> on EF Core (no tracking: read only).</summary>
internal sealed class EfItemRepository(AppDbContext db) : IItemRepository
{
    public async Task<IReadOnlyList<Item>> ListItemsAsync(int limit, CancellationToken cancellationToken)
    {
        try
        {
            return await db.Items.AsNoTracking()
                .OrderBy(i => i.Id)
                .Take(limit)
                .Select(i => new Item(i.Id, i.Name, i.CreatedAt))
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception e) when (e is DbException or TimeoutException or InvalidOperationException)
        {
            throw new DatabaseUnavailableException(e);
        }
    }

    public async Task PingAsync(CancellationToken cancellationToken)
    {
        bool ok;
        try
        {
            ok = await db.Database.CanConnectAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception e) when (e is DbException or TimeoutException or InvalidOperationException)
        {
            throw new DatabaseUnavailableException(e);
        }
        if (!ok)
        {
            throw new DatabaseUnavailableException(new TimeoutException("the database does not answer"));
        }
    }
}

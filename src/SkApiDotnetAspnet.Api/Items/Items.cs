using System.Globalization;

namespace SkApiDotnetAspnet.Api.Items;

// The domain: an item, the repository port and the limit rule. No ASP.NET Core, EF Core or Npgsql here
// (ArchitectureTests checks it).

/// <summary>One row of the items table.</summary>
internal sealed record Item(long Id, string Name, DateTimeOffset CreatedAt);

/// <summary>The port the HTTP layer depends on; the Data namespace implements it.</summary>
internal interface IItemRepository
{
    /// <summary>The first <paramref name="limit"/> items, oldest first; throws <see cref="DatabaseUnavailableException"/>.</summary>
    Task<IReadOnlyList<Item>> ListItemsAsync(int limit, CancellationToken cancellationToken);

    /// <summary>Throws <see cref="DatabaseUnavailableException"/> when the database does not answer.</summary>
    Task PingAsync(CancellationToken cancellationToken);
}

/// <summary>The limit rule of GET /api/v1/items.</summary>
internal static class Limits
{
    public const int Default = 20;
    public const int Max = 100;

    /// <summary>Parses the query parameter; null or empty means <see cref="Default"/>.</summary>
    public static int Parse(string? raw)
    {
        if (string.IsNullOrEmpty(raw))
        {
            return Default;
        }
        if (int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var limit) && limit is >= 1 and <= Max)
        {
            return limit;
        }
        throw new InvalidLimitException();
    }
}

/// <summary>The limit is not an integer from 1 to 100 (mapped to 422).</summary>
internal sealed class InvalidLimitException() : Exception($"limit must be an integer from 1 to {Limits.Max}");

/// <summary>The database did not answer (mapped to 503).</summary>
internal sealed class DatabaseUnavailableException(Exception inner) : Exception("database unavailable", inner);

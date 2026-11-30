
namespace SkApiDotnetAspnet.Api.Web;

/// <summary>The routes of the API family contract (Minimal APIs).</summary>
internal static class Endpoints
{
    public static void Map(WebApplication app)
    {
        var api = app.MapGroup("/api/v1");
        api.MapGet("/ping", (Settings s) => TypedResults.Ok(new Ping("pong", s.ServiceName, s.Version, s.AppEnv)));
        api.MapGet("/items", async (string? limit, IItemRepository repo, CancellationToken ct) =>
        {
            var items = await repo.ListItemsAsync(Limits.Parse(limit), ct).ConfigureAwait(false);
            return TypedResults.Ok(new ItemList(items, items.Count));
        });
        app.MapGet("/healthz", () => TypedResults.Ok(new HealthStatus("ok")));
        app.MapGet("/readyz", async (IItemRepository repo, CancellationToken ct) =>
        {
            await repo.PingAsync(ct).ConfigureAwait(false);
            return TypedResults.Ok(new HealthStatus("ready"));
        });
    }
}

internal sealed record Ping(string Message, string Service, string Version, string Env);

internal sealed record ItemList(IReadOnlyList<Item> Items, int Count);

internal sealed record HealthStatus(string Status);

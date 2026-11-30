using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;

namespace SkApiDotnetAspnet.Api.Tests;

/// <summary>In-memory repository; Down simulates an outage, Broken a bug.</summary>
internal sealed class FakeRepository : IItemRepository
{
    public List<Item> Items { get; } =
        [.. new[] { "apple", "banana", "cherry" }.Select((n, i) => new Item(i + 1, n, new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)))];

    public List<int> Limits { get; } = [];

    public bool Down { get; set; }

    public bool Broken { get; set; }

    public Task<IReadOnlyList<Item>> ListItemsAsync(int limit, CancellationToken cancellationToken)
    {
        Check();
        if (Broken)
        {
            throw new InvalidOperationException("secret internals");
        }
        Limits.Add(limit);
        return Task.FromResult<IReadOnlyList<Item>>(Items.Take(limit).ToList());
    }

    public Task PingAsync(CancellationToken cancellationToken)
    {
        Check();
        return Task.CompletedTask;
    }

    private void Check()
    {
        if (Down)
        {
            throw new DatabaseUnavailableException(new TimeoutException("down"));
        }
    }
}

/// <summary>The whole app in process (TestServer: no socket) with a fake repository.</summary>
public sealed class ApiTests : IAsyncLifetime
{
    private readonly FakeRepository _repo = new();
    private WebApplication? _app;
    private HttpClient? _client;

    private HttpClient Client => _client ?? throw new InvalidOperationException("not started");

    public async ValueTask InitializeAsync()
    {
        var settings = Settings.Load(
            new Dictionary<string, string> { ["APP_ENV"] = "local", ["SERVICE_NAME"] = "svc", ["VERSION"] = "1.2.3", ["LOG_FORMAT"] = "text", ["LOG_LEVEL"] = "ERROR" },
            _ => null);
        _app = App.Build(settings, [], _repo, b => b.WebHost.UseTestServer());
        await _app.StartAsync(TestContext.Current.CancellationToken);
        _client = _app.GetTestClient();
    }

    public async ValueTask DisposeAsync()
    {
        _client?.Dispose();
        if (_app is not null)
        {
            await _app.DisposeAsync();
        }
    }

    private async Task<(HttpResponseMessage Response, JsonElement Body)> Get(string path, string? requestId = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(path, UriKind.Relative));
        if (requestId is not null)
        {
            request.Headers.Add("X-Request-ID", requestId);
        }
        var response = await Client.SendAsync(request, TestContext.Current.CancellationToken);
        var text = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        return (response, JsonDocument.Parse(text).RootElement.Clone());
    }

    private static void AssertProblem(HttpResponseMessage response, JsonElement body, int status)
    {
        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(status, body.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrEmpty(body.GetProperty("title").GetString()));
    }

    [Fact]
    public async Task PingNeedsNoDatabase()
    {
        _repo.Down = true;
        var (response, body) = await Get("/api/v1/ping");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("pong", body.GetProperty("message").GetString());
        Assert.Equal("svc", body.GetProperty("service").GetString());
        Assert.Equal("1.2.3", body.GetProperty("version").GetString());
        Assert.Equal("local", body.GetProperty("env").GetString());
    }

    [Fact]
    public async Task ItemsDefaultLimitOldestFirst()
    {
        var (response, body) = await Get("/api/v1/items");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(3, body.GetProperty("count").GetInt32());
        var first = body.GetProperty("items")[0];
        Assert.Equal(1, first.GetProperty("id").GetInt64());
        Assert.Equal("apple", first.GetProperty("name").GetString());
        Assert.StartsWith("2026-01-01T00:00:00", first.GetProperty("created_at").GetString(), StringComparison.Ordinal);
        Assert.Equal([20], _repo.Limits);
    }

    [Fact]
    public async Task ItemsLimit() => Assert.Equal(2, (await Get("/api/v1/items?limit=2")).Body.GetProperty("count").GetInt32());

    [Theory]
    [InlineData("0")]
    [InlineData("101")]
    [InlineData("abc")]
    [InlineData("-1")]
    public async Task InvalidLimitIsA422Problem(string limit)
    {
        var (response, body) = await Get($"/api/v1/items?limit={limit}");
        AssertProblem(response, body, 422);
        Assert.Contains("limit", body.GetProperty("detail").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task UnknownPathIsA404Problem()
    {
        var (response, body) = await Get("/api/v1/nope");
        AssertProblem(response, body, 404);
    }

    [Theory]
    [InlineData("/api/v1/items")]
    [InlineData("/readyz")]
    public async Task DatabaseDownIsA503Problem(string path)
    {
        _repo.Down = true;
        var (response, body) = await Get(path);
        AssertProblem(response, body, 503);
    }

    [Fact]
    public async Task UnexpectedErrorIsA500ProblemWithoutDetails()
    {
        _repo.Broken = true;
        var (response, body) = await Get("/api/v1/items");
        AssertProblem(response, body, 500);
        Assert.DoesNotContain("secret", body.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task HealthAndReadiness()
    {
        Assert.Equal("ok", (await Get("/healthz")).Body.GetProperty("status").GetString());
        Assert.Equal("ready", (await Get("/readyz")).Body.GetProperty("status").GetString());
    }

    [Fact]
    public async Task RequestIdIsEchoedOrGenerated()
    {
        Assert.Equal("abc", (await Get("/healthz", "abc")).Response.Headers.GetValues("X-Request-ID").Single());
        Assert.Equal(32, (await Get("/healthz")).Response.Headers.GetValues("X-Request-ID").Single().Length);
    }

    [Fact]
    public async Task HealthcheckCommandFailsWithoutAServer() => Assert.Equal(1, await App.HealthcheckAsync(9));

    [Fact]
    public void UnknownCommandsAreRejected() => Assert.Equal(2, App.Usage());
}

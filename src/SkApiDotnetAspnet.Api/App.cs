using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Microsoft.AspNetCore.Http.Timeouts;
using Microsoft.EntityFrameworkCore;

namespace SkApiDotnetAspnet.Api;

/// <summary>Wiring: settings -> logging -> repository -> Kestrel + Minimal APIs, and the image's commands.</summary>
internal static class App
{
    [ExcludeFromCodeCoverage(Justification = "reads the process environment: Settings.Load is tested")]
    public static Settings LoadSettings() =>
        Settings.Load(
            Environment.GetEnvironmentVariables().Cast<System.Collections.DictionaryEntry>()
                .ToDictionary(e => (string)e.Key, e => (string?)e.Value ?? string.Empty, StringComparer.Ordinal),
            path => File.Exists(path) ? File.ReadAllText(path) : null);

    /// <summary>Builds the app; tests pass a fake repository and a configure hook (UseTestServer).</summary>
    public static WebApplication Build(
        Settings settings,
        string[] args,
        IItemRepository? repository = null,
        Action<WebApplicationBuilder>? configure = null)
    {
        var builder = WebApplication.CreateSlimBuilder(args);
        builder.WebHost.ConfigureKestrel(k =>
        {
            k.ListenAnyIP(settings.Port);
            k.AddServerHeader = false;
        });
        builder.Services.Configure<HostOptions>(o => o.ShutdownTimeout = TimeSpan.FromSeconds(20));
        builder.Logging.ClearProviders();
        builder.Logging.SetMinimumLevel(settings.LogLevel switch
        {
            "DEBUG" => LogLevel.Debug,
            "WARNING" => LogLevel.Warning,
            "ERROR" => LogLevel.Error,
            _ => LogLevel.Information,
        });
        if (settings.LogFormat == "json")
        {
            builder.Logging.AddJsonConsole(o =>
            {
                o.IncludeScopes = true;
                o.UseUtcTimestamp = true;
                o.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ";
            });
        }
        else
        {
            builder.Logging.AddSimpleConsole(o => o.IncludeScopes = true);
        }
        builder.Services.AddSingleton(settings);
        builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower);
        builder.Services.AddProblemDetails();
        builder.Services.AddExceptionHandler<ProblemHandler>();
        builder.Services.AddRequestTimeouts(o => o.DefaultPolicy = new RequestTimeoutPolicy { Timeout = TimeSpan.FromSeconds(10) });
        if (repository is null)
        {
            builder.Services.AddDbContextPool<AppDbContext>(o => o.UseNpgsql(settings.ConnectionString()));
            builder.Services.AddScoped<IItemRepository, EfItemRepository>();
        }
        else
        {
            builder.Services.AddSingleton(repository);
        }
        configure?.Invoke(builder);

        var app = builder.Build();
        app.UseRequestLog();
        app.UseExceptionHandler();
        app.UseStatusCodePages();
        app.UseRequestTimeouts();
        Endpoints.Map(app);
        return app;
    }

    [ExcludeFromCodeCoverage(Justification = "process entry: exercised by the smoke test")]
    public static async Task<int> ServeAsync(string[] args)
    {
        Settings settings;
        try
        {
            settings = LoadSettings();
        }
        catch (SettingsException e)
        {
            await Console.Error.WriteLineAsync($"config: {e.Message}").ConfigureAwait(false);
            return 1;
        }
        await using var app = Build(settings, args);
        await app.RunAsync().ConfigureAwait(false);
        return 0;
    }

    [ExcludeFromCodeCoverage(Justification = "process entry: exercised by test-int and the smoke test")]
    public static async Task<int> MigrateAsync()
    {
        Settings settings;
        try
        {
            settings = LoadSettings();
        }
        catch (SettingsException e)
        {
            await Console.Error.WriteLineAsync($"config: {e.Message}").ConfigureAwait(false);
            return 1;
        }
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(settings.ConnectionString()).Options;
        await using var db = new AppDbContext(options);
        await db.Database.MigrateAsync().ConfigureAwait(false);
        await Console.Out.WriteLineAsync("migrations applied").ConfigureAwait(false);
        return 0;
    }

    public static async Task<int> HealthcheckAsync(int? port = null)
    {
        var target = port ?? (int.TryParse(Environment.GetEnvironmentVariable("PORT"), out var p) ? p : 8000);
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
        try
        {
            using var response = await client.GetAsync(new Uri($"http://127.0.0.1:{target}/healthz")).ConfigureAwait(false);
            return response.IsSuccessStatusCode ? 0 : 1;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            return 1;
        }
    }

    public static int Usage()
    {
        Console.Error.WriteLine("usage: serve|migrate|healthcheck");
        return 2;
    }
}

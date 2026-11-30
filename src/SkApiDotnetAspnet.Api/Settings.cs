using Npgsql;

namespace SkApiDotnetAspnet.Api;

/// <summary>
/// The settings of the API family contract: environment variables win over <c>config/&lt;APP_ENV&gt;.env</c>.
/// A value starting with <c>secretsmanager:</c>, <c>ssm:</c> or <c>env:</c> is a reference, not a value.
/// Deployed environments refuse to start without the database host and password, with plain-text database
/// connections or with text logs.
/// </summary>
internal sealed record Settings(
    string AppEnv,
    string ServiceName,
    string Version,
    int Port,
    string LogLevel,
    string LogFormat,
    string DbHost,
    int DbPort,
    string DbName,
    string DbUser,
    string DbPassword,
    string DbSslMode,
    int DbPoolMax)
{
    private static readonly string[] Environments = ["local", "localsim", "ci", "stg", "prod"];
    private static readonly string[] Deployed = ["ci", "stg", "prod"];
    private static readonly string[] References = ["secretsmanager:", "ssm:", "env:"];
    private static readonly Dictionary<string, SslMode> SslModes = new(StringComparer.Ordinal)
    {
        ["disable"] = SslMode.Disable,
        ["prefer"] = SslMode.Prefer,
        ["require"] = SslMode.Require,
        ["verify-ca"] = SslMode.VerifyCA,
        ["verify-full"] = SslMode.VerifyFull,
    };

    public bool IsDeployed => Deployed.Contains(AppEnv);

    /// <summary>Reads APP_ENV, then config/&lt;APP_ENV&gt;.env (APP_CONFIG_DIR overrides the directory), then the variables.</summary>
    public static Settings Load(IReadOnlyDictionary<string, string> env, Func<string, string?> readFile)
    {
        ArgumentNullException.ThrowIfNull(env);
        ArgumentNullException.ThrowIfNull(readFile);
        var appEnv = env.GetValueOrDefault("APP_ENV") is { Length: > 0 } e ? e : "prod";
        if (!Environments.Contains(appEnv))
        {
            throw new SettingsException($"APP_ENV={appEnv}: must be one of {string.Join(", ", Environments)}");
        }
        var dir = env.GetValueOrDefault("APP_CONFIG_DIR") is { Length: > 0 } d ? d : "config";
        var file = ParseDotenv(readFile(Path.Combine(dir, appEnv + ".env")) ?? string.Empty);
        var problems = new List<string>();
        string Value(string key, string fallback) =>
            env.TryGetValue(key, out var v) ? v : file.TryGetValue(key, out var f) ? f : fallback;
        int Number(string key, string fallback, int lo, int hi)
        {
            if (int.TryParse(Value(key, fallback), out var n) && n >= lo && n <= hi)
            {
                return n;
            }
            problems.Add($"{key} must be an integer from {lo} to {hi}");
            return lo;
        }
        var password = Value("DB_PASSWORD", string.Empty);
        if (References.Any(r => password.StartsWith(r, StringComparison.Ordinal)))
        {
            password = string.Empty;
        }
        var settings = new Settings(
            appEnv,
            Value("SERVICE_NAME", "sk-api-dotnet-aspnet"),
            Value("VERSION", "dev"),
            Number("PORT", "8000", 1, 65535),
            Value("LOG_LEVEL", "INFO").ToUpperInvariant(),
            Value("LOG_FORMAT", "json"),
            Value("DB_HOST", string.Empty),
            Number("DB_PORT", "5432", 1, 65535),
            Value("DB_NAME", "sk_api_dotnet_aspnet"),
            Value("DB_USER", "sk_api_dotnet_aspnet"),
            password,
            Value("DB_SSLMODE", "require"),
            Number("DB_POOL_MAX", "5", 1, 100));
        problems.AddRange(settings.Check());
        if (problems.Count > 0)
        {
            throw new SettingsException($"{appEnv}: {string.Join("; ", problems)}");
        }
        return settings;
    }

    private IEnumerable<string> Check()
    {
        if (LogLevel is not ("DEBUG" or "INFO" or "WARNING" or "ERROR"))
        {
            yield return "LOG_LEVEL must be DEBUG, INFO, WARNING or ERROR";
        }
        if (LogFormat is not ("json" or "text"))
        {
            yield return "LOG_FORMAT must be json or text";
        }
        if (!SslModes.ContainsKey(DbSslMode))
        {
            yield return "DB_SSLMODE is not a libpq sslmode";
        }
        if (IsDeployed)
        {
            if (DbHost.Length == 0)
            {
                yield return "DB_HOST is not set (the task definition sets it)";
            }
            if (DbSslMode is "disable" or "prefer")
            {
                yield return "DB_SSLMODE must require TLS";
            }
            if (LogFormat != "json")
            {
                yield return "LOG_FORMAT must be json";
            }
        }
        if ((IsDeployed || AppEnv == "localsim") && DbPassword.Length == 0)
        {
            yield return "DB_PASSWORD is not set (ECS injects it from Secrets Manager)";
        }
    }

    /// <summary>The Npgsql connection string (2 s connect timeout, bounded pool).</summary>
    public string ConnectionString()
    {
        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = DbHost.Length == 0 ? "127.0.0.1" : DbHost,
            Port = DbPort,
            Database = DbName,
            Username = DbUser,
            SslMode = SslModes[DbSslMode],
            Timeout = 2,
            MaxPoolSize = DbPoolMax,
        };
        if (DbPassword.Length > 0)
        {
            builder.Password = DbPassword;
        }
        return builder.ConnectionString;
    }

    /// <summary>KEY=VALUE lines; blank lines and # comments are skipped (no quoting, no expansion).</summary>
    internal static Dictionary<string, string> ParseDotenv(string text)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            var eq = line.IndexOf('=', StringComparison.Ordinal);
            if (line.Length == 0 || line.StartsWith('#') || eq < 1)
            {
                continue;
            }
            values[line[..eq].Trim()] = line[(eq + 1)..].Trim();
        }
        return values;
    }
}

/// <summary>The settings are invalid; the message lists every problem.</summary>
internal sealed class SettingsException(string message) : Exception(message);

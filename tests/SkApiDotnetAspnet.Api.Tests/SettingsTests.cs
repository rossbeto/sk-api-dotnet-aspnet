namespace SkApiDotnetAspnet.Api.Tests;

public class SettingsTests
{
    private static readonly Dictionary<string, string> DeployedOk = new()
    {
        ["DB_HOST"] = "db.internal",
        ["DB_PASSWORD"] = "s3cret",
        ["DB_SSLMODE"] = "require",
        ["LOG_FORMAT"] = "json",
    };

    private static Settings Load(Dictionary<string, string> env, Dictionary<string, string>? files = null) =>
        Settings.Load(env, path => files is not null && files.TryGetValue(path.Replace('\\', '/'), out var v) ? v : null);

    private static Dictionary<string, string> With(Dictionary<string, string> b, params (string Key, string Value)[] extra)
    {
        var d = new Dictionary<string, string>(b);
        foreach (var (k, v) in extra)
        {
            d[k] = v;
        }
        return d;
    }

    internal static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "config", "local.env")))
        {
            dir = dir.Parent;
        }
        return dir?.FullName ?? throw new InvalidOperationException("project root not found");
    }

    [Theory]
    [InlineData("local")]
    [InlineData("localsim")]
    [InlineData("ci")]
    [InlineData("stg")]
    [InlineData("prod")]
    public void EveryEnvFileLoadsWithWhatThePlatformInjects(string env)
    {
        var vars = new Dictionary<string, string> { ["APP_ENV"] = env, ["APP_CONFIG_DIR"] = Path.Combine(RepoRoot(), "config") };
        if (env != "local")
        {
            vars["DB_PASSWORD"] = "injected";
            vars["DB_HOST"] = "db.internal";
        }
        var settings = Settings.Load(vars, p => File.Exists(p) ? File.ReadAllText(p) : null);
        Assert.Equal(env, settings.AppEnv);
        Assert.Equal(8000, settings.Port);
    }

    [Fact]
    public void VariablesWinOverTheFile()
    {
        var files = new Dictionary<string, string> { ["config/local.env"] = "# comment\nDB_POOL_MAX=3\nLOG_FORMAT=text\n\n=x\n" };
        var s = Load(new() { ["APP_ENV"] = "local", ["DB_POOL_MAX"] = "7" }, files);
        Assert.Equal(7, s.DbPoolMax);
        Assert.Equal("text", s.LogFormat);
    }

    [Fact]
    public void AReferenceIsNotAValue() =>
        Assert.Equal(string.Empty, Load(new() { ["APP_ENV"] = "local", ["DB_PASSWORD"] = "secretsmanager:x/ci/db" }).DbPassword);

    [Theory]
    [InlineData("ci")]
    [InlineData("stg")]
    [InlineData("prod")]
    public void DeployedRules(string env)
    {
        Assert.Equal(env, Load(With(DeployedOk, ("APP_ENV", env))).AppEnv);
        foreach (var (key, value) in new[] { ("DB_HOST", ""), ("DB_PASSWORD", "secretsmanager:x"), ("DB_SSLMODE", "disable"), ("LOG_FORMAT", "text") })
        {
            var e = Assert.Throws<SettingsException>(() => Load(With(DeployedOk, ("APP_ENV", env), (key, value))));
            Assert.Contains(key, e.Message, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void LocalsimNeedsThePassword()
    {
        Assert.Throws<SettingsException>(() => Load(new() { ["APP_ENV"] = "localsim" }));
        Assert.Equal("localsim", Load(new() { ["APP_ENV"] = "localsim", ["DB_PASSWORD"] = "x" }).AppEnv);
    }

    [Theory]
    [InlineData("APP_ENV", "bogus")]
    [InlineData("DB_POOL_MAX", "0")]
    [InlineData("PORT", "x")]
    [InlineData("LOG_LEVEL", "loud")]
    [InlineData("LOG_FORMAT", "xml")]
    [InlineData("DB_SSLMODE", "maybe")]
    public void Bounds(string key, string value) =>
        Assert.Throws<SettingsException>(() => Load(With(new() { ["APP_ENV"] = "local" }, (key, value))));

    [Fact]
    public void ConnectionString()
    {
        var s = Load(new() { ["APP_ENV"] = "local", ["DB_HOST"] = "h", ["DB_PASSWORD"] = "p", ["DB_SSLMODE"] = "require" });
        var cs = s.ConnectionString();
        Assert.Contains("Host=h", cs, StringComparison.Ordinal);
        Assert.Contains("SSL Mode=Require", cs, StringComparison.Ordinal);
        Assert.Contains("Timeout=2", cs, StringComparison.Ordinal);
        Assert.Contains("Host=127.0.0.1", Load(new() { ["APP_ENV"] = "local" }).ConnectionString(), StringComparison.Ordinal);
    }
}

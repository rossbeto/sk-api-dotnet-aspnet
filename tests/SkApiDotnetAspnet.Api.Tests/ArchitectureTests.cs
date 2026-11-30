using NetArchTest.Rules;

namespace SkApiDotnetAspnet.Api.Tests;

/// <summary>The family's architecture rule: Web never reaches Data; the domain (Items) is framework-free.</summary>
public class ArchitectureTests
{
    private static readonly System.Reflection.Assembly Api = typeof(Settings).Assembly;

    [Fact]
    public void WebNeverReachesData() =>
        Assert.True(Types.InAssembly(Api).That().ResideInNamespace("SkApiDotnetAspnet.Api.Web")
            .ShouldNot().HaveDependencyOnAny("SkApiDotnetAspnet.Api.Data", "Microsoft.EntityFrameworkCore", "Npgsql")
            .GetResult().IsSuccessful);

    [Fact]
    public void DomainIsFrameworkFree() =>
        Assert.True(Types.InAssembly(Api).That().ResideInNamespace("SkApiDotnetAspnet.Api.Items")
            .ShouldNot().HaveDependencyOnAny("Microsoft.AspNetCore", "Microsoft.EntityFrameworkCore", "Npgsql", "SkApiDotnetAspnet.Api.Data", "SkApiDotnetAspnet.Api.Web")
            .GetResult().IsSuccessful);

    /// <summary>The rules can fire: Data does depend on EF Core (otherwise the rules above prove nothing).</summary>
    [Fact]
    public void TheRulesCanFire() =>
        Assert.False(Types.InAssembly(Api).That().ResideInNamespace("SkApiDotnetAspnet.Api.Data")
            .ShouldNot().HaveDependencyOnAny("Microsoft.EntityFrameworkCore")
            .GetResult().IsSuccessful);
}

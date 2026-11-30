
namespace SkApiDotnetAspnet.Api.Tests;

public class LimitsTests
{
    [Theory]
    [InlineData(null, 20)]
    [InlineData("", 20)]
    [InlineData("1", 1)]
    [InlineData("100", 100)]
    public void Accepted(string? raw, int expected) => Assert.Equal(expected, Limits.Parse(raw));

    [Theory]
    [InlineData("0")]
    [InlineData("101")]
    [InlineData("-1")]
    [InlineData("abc")]
    [InlineData("1.5")]
    public void Rejected(string raw) => Assert.Throws<InvalidLimitException>(() => Limits.Parse(raw));
}

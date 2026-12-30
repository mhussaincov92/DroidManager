using DroidManager.Core;
using Xunit;

namespace DroidManager.Tests;

public sealed class AndroidCurrentUserParserTests
{
    [Theory]
    [InlineData("0", 0)]
    [InlineData("10\r\n", 10)]
    [InlineData("  12  ", 12)]
    public void TryParse_AcceptsOneNonNegativeCurrentUserId(string output, int expected)
    {
        Assert.True(AndroidCurrentUserParser.TryParse(output, out var actual));
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData("")]
    [InlineData("user 0")]
    [InlineData("-1")]
    [InlineData("0\n1")]
    [InlineData("0\r\nwarning")]
    public void TryParse_RejectsAmbiguousOrInvalidOutput(string output)
    {
        Assert.False(AndroidCurrentUserParser.TryParse(output, out _));
    }
}

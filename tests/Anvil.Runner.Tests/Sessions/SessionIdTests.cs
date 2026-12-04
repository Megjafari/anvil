using Anvil.Runner.Sessions;

namespace Anvil.Runner.Tests.Sessions;

public sealed class SessionIdTests
{
    [Fact]
    public void TryParse_AcceptsGuidInAnyStandardFormat()
    {
        var guid = Guid.NewGuid();

        Assert.True(SessionId.TryParse(guid.ToString("D"), out var dashed));
        Assert.True(SessionId.TryParse(guid.ToString("N"), out var compact));
        Assert.Equal(dashed, compact);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-guid")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public void TryParse_RejectsInvalidOrEmptyIds(string? text)
    {
        Assert.False(SessionId.TryParse(text, out _));
    }

    [Fact]
    public void From_RejectsEmptyGuid()
    {
        Assert.Throws<ArgumentException>(() => SessionId.From(Guid.Empty));
    }

    [Fact]
    public void ToString_UsesCompactLowercaseFormat()
    {
        var guid = Guid.NewGuid();

        Assert.Equal(guid.ToString("N"), SessionId.From(guid).ToString());
    }
}

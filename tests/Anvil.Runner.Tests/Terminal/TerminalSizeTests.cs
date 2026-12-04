using Anvil.Runner.Terminal;

namespace Anvil.Runner.Tests.Terminal;

public sealed class TerminalSizeTests
{
    [Theory]
    [InlineData(1, 1)]
    [InlineData(80, 24)]
    [InlineData(1000, 1000)]
    public void TryCreate_AcceptsDimensionsWithinRange(int columns, int rows)
    {
        Assert.True(TerminalSize.TryCreate(columns, rows, out var size));
        Assert.Equal(columns, size.Columns);
        Assert.Equal(rows, size.Rows);
    }

    [Theory]
    [InlineData(0, 24)]
    [InlineData(80, 0)]
    [InlineData(-1, 24)]
    [InlineData(1001, 24)]
    [InlineData(80, 1001)]
    public void TryCreate_RejectsDimensionsOutOfRange(int columns, int rows)
    {
        Assert.False(TerminalSize.TryCreate(columns, rows, out _));
    }
}

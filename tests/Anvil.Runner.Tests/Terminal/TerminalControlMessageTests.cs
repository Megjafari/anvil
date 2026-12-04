using System.Text;
using Anvil.Runner.Terminal;

namespace Anvil.Runner.Tests.Terminal;

public sealed class TerminalControlMessageTests
{
    [Fact]
    public void TryReadResize_ReadsValidResizeMessage()
    {
        Assert.True(TerminalControlMessage.TryReadResize(Json("""{"type":"resize","columns":120,"rows":40}"""), out var size));
        Assert.Equal(120, size.Columns);
        Assert.Equal(40, size.Rows);
    }

    [Theory]
    [InlineData("""{"type":"ping","columns":120,"rows":40}""")]
    [InlineData("""{"type":"resize","columns":0,"rows":40}""")]
    [InlineData("""{"columns":120,"rows":40}""")]
    [InlineData("not json")]
    [InlineData("")]
    public void TryReadResize_RejectsAnythingElse(string message)
    {
        Assert.False(TerminalControlMessage.TryReadResize(Json(message), out _));
    }

    private static byte[] Json(string text) => Encoding.UTF8.GetBytes(text);
}

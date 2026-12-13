using Anvil.Runner.Server;
using Anvil.Runner.Sessions;

namespace Anvil.Runner.Tests.Server;

public sealed class ServerUsageReaderTests
{
    private static readonly SessionId Id = SessionId.From(Guid.Parse("0193b5c4-1111-7000-8000-000000000001"));

    [Fact]
    public void ParseMemory_ReadsTotalAndAvailableInBytes()
    {
        const string meminfo = """
            MemTotal:       16303428 kB
            MemFree:         1203920 kB
            MemAvailable:    9031044 kB
            Buffers:          402640 kB
            """;

        Assert.Equal((16303428L * 1024, 9031044L * 1024), ServerUsageReader.ParseMemory(meminfo));
    }

    [Fact]
    public void ParseLoad_ReadsTheOneMinuteAverage()
    {
        Assert.Equal(1.52, ServerUsageReader.ParseLoad("1.52 0.98 0.71 3/812 40211\n"));
    }

    [Fact]
    public void ParseSession_TurnsCpuMicrosecondsInOneSecondIntoAPercentOfOneCore()
    {
        Assert.Equal(new SessionUsage(Id.Value, 150.5, 524288000), ServerUsageReader.ParseSession(Id, "1505000 524288000\n"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("sed: cpu.stat: No such file or directory")]
    [InlineData(" 524288000")]
    public void ParseSession_IsNullWithoutCgroupFigures(string? output)
    {
        Assert.Null(ServerUsageReader.ParseSession(Id, output));
    }
}

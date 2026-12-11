using Anvil.Runner.Sessions;
using Anvil.Runner.Tests.Ports;

namespace Anvil.Runner.Tests.Docker;

public sealed class DockerSessionPortsTests
{
    private static readonly CancellationToken Cancellation = TestContext.Current.CancellationToken;

    [Fact]
    public async Task ConnectAsync_ReturnsNullForUnknownSession()
    {
        await using var session = DockerTestSession.CreateOrSkip();

        Assert.Null(await session.Ports.ConnectAsync(SessionId.From(Guid.NewGuid()), DevServer.Port, Cancellation));
    }

    [Fact]
    public async Task ConnectAsync_ReachesAServerThatOnlyListensInsideTheSession()
    {
        await using var session = DockerTestSession.CreateOrSkip();
        await session.StartAsync();
        await session.ExecuteAsync(DevServer.StartCommand);

        var response = await DevServer.RequestAsync(() => session.Ports.ConnectAsync(session.Id, DevServer.Port, Cancellation), Cancellation);

        Assert.StartsWith("HTTP/1.1 200 OK", response, StringComparison.Ordinal);
        Assert.EndsWith($"hello localhost:{DevServer.Port}", response, StringComparison.Ordinal);
    }
}

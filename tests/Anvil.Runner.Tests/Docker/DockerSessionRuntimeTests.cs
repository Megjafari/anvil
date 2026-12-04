using Anvil.Runner.Sessions;

namespace Anvil.Runner.Tests.Docker;

public sealed class DockerSessionRuntimeTests
{
    private static readonly CancellationToken Cancellation = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Session_StartsListsStopsAndDeletesItsResources()
    {
        await using var session = DockerTestSession.CreateOrSkip();

        var started = await session.Runtime.StartAsync(session.Id, Cancellation);
        var listed = await session.Runtime.ListAsync(Cancellation);
        var inspected = await session.Docker.Containers.InspectContainerAsync($"anvil-session-{session.Id}", Cancellation);

        Assert.Equal(SessionState.Running, started.State);
        Assert.Contains(listed, listedSession => listedSession.Id == session.Id);
        Assert.True(inspected.HostConfig?.ReadonlyRootfs);
        Assert.Equal(session.Network, inspected.HostConfig?.NetworkMode);

        Assert.True(await session.Runtime.StopAsync(session.Id, Cancellation));
        Assert.Null(await session.Runtime.FindAsync(session.Id, Cancellation));
        Assert.Equal(2, await session.VolumeCountAsync());

        Assert.True(await session.Runtime.DeleteAsync(session.Id, Cancellation));
        Assert.Equal(0, await session.VolumeCountAsync());
    }

    [Fact]
    public async Task StartAsync_IsIdempotent()
    {
        await using var session = DockerTestSession.CreateOrSkip();

        var first = await session.Runtime.StartAsync(session.Id, Cancellation);
        var second = await session.Runtime.StartAsync(session.Id, Cancellation);

        Assert.Equal(first.Id, second.Id);
        Assert.Single(await session.Runtime.ListAsync(Cancellation), listedSession => listedSession.Id == session.Id);
    }
}

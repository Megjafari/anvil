using Anvil.Runner.Docker;
using Anvil.Runner.Sessions;

namespace Anvil.Runner.Tests.Docker;

public sealed class SessionStatesTests
{
    [Theory]
    [InlineData("running", SessionState.Running)]
    [InlineData("created", SessionState.Starting)]
    [InlineData("restarting", SessionState.Starting)]
    [InlineData("exited", SessionState.Exited)]
    [InlineData("dead", SessionState.Exited)]
    [InlineData(null, SessionState.Exited)]
    public void FromContainerState_MapsDockerStates(string? containerState, SessionState expected)
    {
        Assert.Equal(expected, SessionStates.FromContainerState(containerState));
    }
}

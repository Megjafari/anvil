using Anvil.Runner.Sessions;

namespace Anvil.Runner.Docker;

internal static class SessionStates
{
    public static SessionState FromContainerState(string? containerState) => containerState switch
    {
        "running" => SessionState.Running,
        "created" or "restarting" => SessionState.Starting,
        _ => SessionState.Exited,
    };
}

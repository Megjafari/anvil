using Anvil.Runner.Sessions;

namespace Anvil.Runner.Docker;

internal sealed class TerminalClient
{
    private const string TmuxSessionName = "anvil";

    private readonly string _pidFile = $"/tmp/anvil-terminal-{Guid.NewGuid():N}.pid";

    public TerminalClient(SessionId id) => ContainerName = SessionResources.ContainerName(id);

    public string ContainerName { get; }

    public List<string> AttachCommand() =>
        ["sh", "-c", $"echo $$ > \"$1\" && exec tmux -u attach-session -t {TmuxSessionName}", "sh", _pidFile];

    public List<string> DetachCommand() =>
        ["sh", "-c", "kill -HUP \"$(cat \"$1\")\" 2>/dev/null; rm -f \"$1\"", "sh", _pidFile];
}

namespace Anvil.Runner.Sessions;

internal static class WorkspaceInput
{
    public const int TextMaxLength = 16 * 1024;

    private const int MaximumOutputBytes = 1024;
    private const string Sent = "ok";

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    // The text arrives as an argument, never as part of the script. Pasting it, instead of typing it, keeps a line break
    // inside the message instead of sending it early; the pause lets Claude Code take the paste before Enter.
    private static readonly string Script = $"""
        tmux set-buffer -b anvil-input -- "$1" \
          && tmux paste-buffer -p -d -b anvil-input -t anvil \
          && sleep 0.3 \
          && tmux send-keys -t anvil Enter \
          && echo {Sent}
        """;

    // Null when the session is not running.
    public static async Task<bool?> SendInputAsync(
        this ISessionRuntime runtime,
        SessionId id,
        string text,
        CancellationToken cancellationToken)
    {
        var output = await runtime.ReadCommandOutputAsync(
            id,
            ["sh", "-c", Script, "sh", text],
            MaximumOutputBytes,
            Timeout,
            cancellationToken);
        return output is null ? null : output.Trim() == Sent;
    }
}

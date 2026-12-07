using System.Text;
using Anvil.Runner.Sessions;
using Anvil.Runner.Terminal;

namespace Anvil.Runner.Tests.Kubernetes;

public sealed class KubernetesTerminalAttacherTests
{
    private static readonly CancellationToken Cancellation = TestContext.Current.CancellationToken;

    private static TerminalSize Size(int columns, int rows) =>
        TerminalSize.TryCreate(columns, rows, out var size) ? size : throw new ArgumentOutOfRangeException(nameof(columns));

    [Fact]
    public async Task AttachAsync_ReturnsNullForUnknownSession()
    {
        await using var session = await KubernetesTestSession.CreateOrSkipAsync();

        Assert.Null(await session.Terminals.AttachAsync(SessionId.From(Guid.NewGuid()), Size(80, 24), Cancellation));
    }

    [Fact]
    public async Task Terminal_ShowsClaudeCodeAndLeavesItRunningAfterDisconnect()
    {
        await using var session = await KubernetesTestSession.CreateOrSkipAsync();
        await KubernetesSessionRuntimeTests.WaitUntilRunningAsync(session, await session.StartAsync());
        var claudeProcess = await WaitForClaudeAsync(session);

        var screen = await ReadScreenAsync(session);

        Assert.Contains("Claude", screen, StringComparison.Ordinal);
        var clients = await WaitForAsync(() => session.ExecuteAsync("tmux", "list-clients"), output => output.Trim().Length == 0);
        Assert.Equal(string.Empty, clients.Trim());
        Assert.Equal(claudeProcess, await session.ExecuteAsync("pgrep", "-x", "claude"));
    }

    [Fact]
    public async Task Terminal_AppliesResize()
    {
        await using var session = await KubernetesTestSession.CreateOrSkipAsync();
        await KubernetesSessionRuntimeTests.WaitUntilRunningAsync(session, await session.StartAsync());
        await WaitForClaudeAsync(session);

        await using var terminal = await session.Terminals.AttachAsync(session.Id, Size(80, 24), Cancellation);
        Assert.NotNull(terminal);
        await terminal.ResizeAsync(Size(132, 43), Cancellation);
        var clientSize = await WaitForAsync(
            () => session.ExecuteAsync("tmux", "list-clients", "-F", "#{client_width}x#{client_height}"),
            output => output.Trim() == "132x43");

        Assert.Equal("132x43", clientSize.Trim());
    }

    private static Task<string> WaitForClaudeAsync(KubernetesTestSession session) =>
        WaitForAsync(
            async () => await session.ExecuteAsync("tmux", "has-session", "-t", "anvil") == string.Empty
                ? await session.ExecuteAsync("pgrep", "-x", "claude")
                : string.Empty,
            output => output.Trim().Length > 0);

    private static async Task<string> ReadScreenAsync(KubernetesTestSession session)
    {
        await using var terminal = await session.Terminals.AttachAsync(session.Id, Size(100, 30), Cancellation);
        Assert.NotNull(terminal);

        var screen = new StringBuilder();
        var buffer = new byte[16 * 1024];
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        while (!screen.ToString().Contains("Claude", StringComparison.Ordinal))
        {
            var read = await terminal.ReadAsync(buffer, timeout.Token);
            if (read == 0)
            {
                break;
            }

            screen.Append(Encoding.UTF8.GetString(buffer, 0, read));
        }

        return screen.ToString();
    }

    private static async Task<string> WaitForAsync(Func<Task<string>> probe, Func<string, bool> isDone)
    {
        var deadline = DateTime.UtcNow.AddSeconds(20);
        string output;
        while (!isDone(output = await probe()) && DateTime.UtcNow < deadline)
        {
            await Task.Delay(250, Cancellation);
        }

        return output;
    }
}

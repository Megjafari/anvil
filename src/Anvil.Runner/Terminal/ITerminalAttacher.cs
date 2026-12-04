using Anvil.Runner.Sessions;

namespace Anvil.Runner.Terminal;

public interface ITerminalAttacher
{
    Task<ITerminalConnection?> AttachAsync(SessionId id, TerminalSize size, CancellationToken cancellationToken);
}

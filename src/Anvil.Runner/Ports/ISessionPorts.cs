using Anvil.Runner.Sessions;

namespace Anvil.Runner.Ports;

public interface ISessionPorts
{
    // A byte stream to the port on localhost inside the session. Null when the session is not running.
    Task<Stream?> ConnectAsync(SessionId id, int port, CancellationToken cancellationToken);
}

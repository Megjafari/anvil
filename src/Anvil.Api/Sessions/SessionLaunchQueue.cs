using System.Threading.Channels;

namespace Anvil.Api.Sessions;

public sealed class SessionLaunchQueue
{
    private readonly Channel<Guid> _launches = Channel.CreateUnbounded<Guid>();

    public void Enqueue(Guid sessionId) => _launches.Writer.TryWrite(sessionId);

    public IAsyncEnumerable<Guid> ReadAllAsync(CancellationToken cancellationToken) =>
        _launches.Reader.ReadAllAsync(cancellationToken);
}

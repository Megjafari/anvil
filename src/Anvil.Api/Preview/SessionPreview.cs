using System.Net;
using System.Net.WebSockets;
using Anvil.Api.Runner;

namespace Anvil.Api.Preview;

public sealed record PreviewTarget(Guid SessionId, int Port, HttpMessageInvoker Client);

// The one port that the preview address shows. Kept in memory: after a restart the user picks it again.
public sealed class SessionPreview(IServiceProvider services) : IDisposable
{
    private readonly Lock _lock = new();
    private PreviewTarget? _target;

    public PreviewTarget? Target
    {
        get
        {
            lock (_lock)
            {
                return _target;
            }
        }
    }

    public void Show(Guid sessionId, int port)
    {
        PreviewTarget? previous;
        lock (_lock)
        {
            if (_target is { } current && current.SessionId == sessionId && current.Port == port)
            {
                return;
            }

            previous = _target;
            _target = new PreviewTarget(sessionId, port, CreateClient(sessionId, port));
        }

        previous?.Client.Dispose();
    }

    public void Close()
    {
        PreviewTarget? previous;
        lock (_lock)
        {
            previous = _target;
            _target = null;
        }

        previous?.Client.Dispose();
    }

    public void Dispose() => Close();

    // Each connection to the app is a WebSocket through the runner, so a client never serves two targets.
    private HttpMessageInvoker CreateClient(Guid sessionId, int port) =>
        new(new SocketsHttpHandler
        {
            UseProxy = false,
            UseCookies = false,
            AllowAutoRedirect = false,
            AutomaticDecompression = DecompressionMethods.None,
            ConnectTimeout = TimeSpan.FromSeconds(15),
            ConnectCallback = async (_, cancellationToken) =>
            {
                var socket = await services.GetRequiredService<IRunnerClient>().ConnectPortAsync(sessionId, port, cancellationToken);
                return WebSocketStream.Create(socket, WebSocketMessageType.Binary, ownsWebSocket: true);
            },
        });
}

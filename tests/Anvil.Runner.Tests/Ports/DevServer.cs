using System.Text;

namespace Anvil.Runner.Tests.Ports;

// A small web server started inside a real session, on localhost only, like `npm run dev`.
internal static class DevServer
{
    public const int Port = 5173;

    public static readonly string[] StartCommand =
    [
        "sh",
        "-c",
        $"node -e \"require('http').createServer((q,r)=>r.end('hello '+q.headers.host)).listen({Port},'localhost')\" >/dev/null 2>&1 &",
    ];

    // Retries while the server is still starting.
    public static async Task<string> RequestAsync(Func<Task<Stream?>> connect, CancellationToken cancellationToken)
    {
        var request = Encoding.ASCII.GetBytes($"GET / HTTP/1.1\r\nHost: localhost:{Port}\r\nConnection: close\r\n\r\n");
        for (var attempt = 0; attempt < 40; attempt++)
        {
            await using (var stream = await connect() ?? throw new InvalidOperationException("The session is not running."))
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeout.CancelAfter(TimeSpan.FromSeconds(10));
                await stream.WriteAsync(request, timeout.Token);
                using var response = new MemoryStream();
                await stream.CopyToAsync(response, timeout.Token);
                if (response.Length > 0)
                {
                    return Encoding.UTF8.GetString(response.ToArray());
                }
            }

            await Task.Delay(250, cancellationToken);
        }

        return string.Empty;
    }
}

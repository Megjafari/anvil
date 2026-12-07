using System.Net.WebSockets;
using System.Text.Json;
using Anvil.Runner.Terminal;
using k8s;

namespace Anvil.Runner.Kubernetes;

internal sealed class PodStream : IDisposable
{
    private readonly StreamDemuxer _demuxer;
    private readonly Stream _stream;
    private int _disposed;

    public PodStream(WebSocket socket)
    {
        _demuxer = new StreamDemuxer(socket, ownsSocket: true);
        _stream = _demuxer.GetStream(ChannelIndex.StdOut, ChannelIndex.StdIn);
        _demuxer.Start();
    }

    public async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        await using var registration = cancellationToken.Register(Dispose);
        var read = await Task.Run(() => _stream.Read(buffer, offset, count), CancellationToken.None);
        cancellationToken.ThrowIfCancellationRequested();
        return read;
    }

    public Task WriteAsync(ReadOnlyMemory<byte> input, CancellationToken cancellationToken)
    {
        var bytes = input.ToArray();
        return _demuxer.Write(ChannelIndex.StdIn, bytes, 0, bytes.Length, cancellationToken);
    }

    public Task ResizeAsync(TerminalSize size, CancellationToken cancellationToken)
    {
        var message = JsonSerializer.SerializeToUtf8Bytes(new { Width = size.Columns, Height = size.Rows });
        return _demuxer.Write(ChannelIndex.Resize, message, 0, message.Length, cancellationToken);
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            _demuxer.Dispose();
        }
    }
}

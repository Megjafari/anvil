using System.Formats.Tar;
using System.Net;
using System.Text;
using Anvil.Runner.Sessions;
using Docker.DotNet;
using Docker.DotNet.Models;

namespace Anvil.Runner.Docker;

public sealed class SessionActivityReader(IDockerClient docker)
{
    public async Task<(SessionActivity? Activity, string? Title)> ReadAsync(string containerId, CancellationToken cancellationToken)
    {
        try
        {
            var archive = await docker.Containers.GetArchiveFromContainerAsync(
                containerId,
                new ContainerPathStatParameters { Path = ActivityReport.Path },
                statOnly: false,
                cancellationToken);
            if (archive.Stream is not { } stream)
            {
                return (null, null);
            }

            await using (stream)
            {
                return await ReadReportAsync(stream, cancellationToken);
            }
        }
        catch (DockerApiException exception) when (exception.StatusCode == HttpStatusCode.NotFound)
        {
            return (null, null);
        }
    }

    private static async Task<(SessionActivity? Activity, string? Title)> ReadReportAsync(Stream archive, CancellationToken cancellationToken)
    {
        using var buffer = await ReadBoundedAsync(archive, cancellationToken);
        if (buffer is null)
        {
            return (null, null);
        }

        await using var reader = new TarReader(buffer);
        var entry = await reader.GetNextEntryAsync(copyData: false, cancellationToken);
        if (entry?.DataStream is not { } data || entry.Length > ActivityReport.MaximumBytes)
        {
            return (null, null);
        }

        using var content = new StreamReader(data, Encoding.UTF8);
        return ActivityReport.Parse(await content.ReadToEndAsync(cancellationToken));
    }

    private static async Task<MemoryStream?> ReadBoundedAsync(Stream archive, CancellationToken cancellationToken)
    {
        var buffer = new MemoryStream();
        var chunk = new byte[4096];
        int read;
        while ((read = await archive.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > ActivityReport.MaximumArchiveBytes)
            {
                await buffer.DisposeAsync();
                return null;
            }

            buffer.Write(chunk, 0, read);
        }

        buffer.Position = 0;
        return buffer;
    }
}

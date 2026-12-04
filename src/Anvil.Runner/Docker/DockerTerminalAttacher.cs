using Anvil.Runner.Sessions;
using Anvil.Runner.Terminal;
using Docker.DotNet;
using Docker.DotNet.Models;

namespace Anvil.Runner.Docker;

public sealed class DockerTerminalAttacher(IDockerClient docker, ILogger<DockerTerminalAttacher> logger) : ITerminalAttacher
{
    public async Task<ITerminalConnection?> AttachAsync(
        SessionId id,
        TerminalSize size,
        CancellationToken cancellationToken)
    {
        var client = new TerminalClient(id);
        if (!await IsRunningAsync(client.ContainerName, cancellationToken))
        {
            return null;
        }

        var consoleSize = new ConsoleSize { Width = (ulong)size.Columns, Height = (ulong)size.Rows };
        var exec = await docker.Exec.CreateContainerExecAsync(
            client.ContainerName,
            new ContainerExecCreateParameters
            {
                Cmd = client.AttachCommand(),
                Env = ["TERM=xterm-256color", "LANG=C.UTF-8"],
                TTY = true,
                AttachStdin = true,
                AttachStdout = true,
                AttachStderr = true,
                ConsoleSize = consoleSize,
            },
            cancellationToken);

        var stream = await docker.Exec.StartContainerExecAsync(
            exec.ID,
            new ContainerExecStartParameters { TTY = true, ConsoleSize = consoleSize },
            cancellationToken);

        return new DockerTerminalConnection(docker, client, exec.ID, stream, logger);
    }

    private async Task<bool> IsRunningAsync(string containerName, CancellationToken cancellationToken)
    {
        try
        {
            var container = await docker.Containers.InspectContainerAsync(containerName, cancellationToken);
            return container.State?.Running == true;
        }
        catch (DockerContainerNotFoundException)
        {
            return false;
        }
    }
}

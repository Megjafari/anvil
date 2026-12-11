using Anvil.Runner.Ports;
using Anvil.Runner.Sessions;
using Docker.DotNet;
using Docker.DotNet.Models;

namespace Anvil.Runner.Docker;

public sealed class DockerSessionPorts(IDockerClient docker) : ISessionPorts
{
    public async Task<Stream?> ConnectAsync(SessionId id, int port, CancellationToken cancellationToken)
    {
        var container = SessionNaming.SessionName(id);
        if (!await IsRunningAsync(container, cancellationToken))
        {
            return null;
        }

        var exec = await docker.Exec.CreateContainerExecAsync(
            container,
            new ContainerExecCreateParameters { Cmd = PortCommand.For(port), AttachStdin = true, AttachStdout = true },
            cancellationToken);
        var stream = await docker.Exec.StartContainerExecAsync(exec.ID, new ContainerExecStartParameters(), cancellationToken);

        return new ExecStream(
            async (buffer, offset, count, token) =>
            {
                var result = await stream.ReadOutputAsync(buffer, offset, count, token);
                return result.EOF ? 0 : result.Count;
            },
            stream.WriteAsync,
            stream);
    }

    private async Task<bool> IsRunningAsync(string container, CancellationToken cancellationToken)
    {
        try
        {
            var inspected = await docker.Containers.InspectContainerAsync(container, cancellationToken);
            return inspected.State?.Running == true;
        }
        catch (DockerContainerNotFoundException)
        {
            return false;
        }
    }
}

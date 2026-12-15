using System.Text;
using Anvil.Runner.Sessions;
using Docker.DotNet;
using Docker.DotNet.Models;

namespace Anvil.Runner.Docker;

public sealed class DockerSessionRuntime(
    IDockerClient docker,
    SessionContainerSpecification specification,
    AgentNetwork network,
    AgentImages images,
    WorkspaceCheckout checkout,
    SessionActivityReader activities) : ISessionRuntime
{
    public async Task<Session> StartAsync(
        SessionId id,
        RepositoryUrl repository,
        string image,
        SessionLimits limits,
        CancellationToken cancellationToken)
    {
        var containerId = (await FindContainerAsync(id, cancellationToken))?.ID
            ?? await CreateContainerAsync(id, repository, image, limits, cancellationToken);

        await docker.Containers.StartContainerAsync(containerId, new ContainerStartParameters(), cancellationToken);

        return await FindAsync(id, cancellationToken)
            ?? throw new InvalidOperationException($"Session {id} disappeared right after it was started.");
    }

    public async Task<IReadOnlyList<Session>> ListAsync(CancellationToken cancellationToken)
    {
        var containers = await ListContainersAsync(SessionResources.AllSessionsFilter(), cancellationToken);
        var sessions = await Task.WhenAll(containers.Select(container => ToSessionAsync(container, cancellationToken)));
        return [.. sessions.OrderBy(session => session.CreatedAt)];
    }

    public async Task<Session?> FindAsync(SessionId id, CancellationToken cancellationToken)
    {
        var container = await FindContainerAsync(id, cancellationToken);
        return container is null ? null : await ToSessionAsync(container, cancellationToken);
    }

    public async Task<string?> ReadCommandOutputAsync(
        SessionId id,
        IList<string> command,
        int maximumBytes,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        var container = await FindContainerAsync(id, cancellationToken);
        if (container is null || SessionStates.FromContainerState(container.State) != SessionState.Running)
        {
            return null;
        }

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(timeout);
        try
        {
            return await ReadOutputAsync(container.ID, command, maximumBytes, limit.Token);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException($"A command in session {id} took longer than {timeout.TotalSeconds} seconds.", exception);
        }
    }

    public async Task<bool> StopAsync(SessionId id, CancellationToken cancellationToken)
    {
        var container = await FindContainerAsync(id, cancellationToken);
        if (container is null)
        {
            return false;
        }

        await RemoveContainerAsync(container.ID, cancellationToken);
        return true;
    }

    public async Task<bool> DeleteAsync(SessionId id, CancellationToken cancellationToken)
    {
        var stopped = await StopAsync(id, cancellationToken);
        var volumes = await docker.Volumes.ListAsync(
            new VolumesListParameters { Filters = SessionResources.SessionFilter(id) },
            cancellationToken);

        foreach (var volume in volumes.Volumes ?? [])
        {
            await docker.Volumes.RemoveAsync(volume.Name, force: true, cancellationToken);
        }

        return stopped || volumes.Volumes is { Count: > 0 };
    }

    private async Task<string> ReadOutputAsync(
        string containerId,
        IList<string> command,
        int maximumBytes,
        CancellationToken cancellationToken)
    {
        var exec = await docker.Exec.CreateContainerExecAsync(
            containerId,
            new ContainerExecCreateParameters { Cmd = command, AttachStdout = true },
            cancellationToken);
        using var stream = await docker.Exec.StartContainerExecAsync(
            exec.ID,
            new ContainerExecStartParameters(),
            cancellationToken);

        var buffer = new byte[maximumBytes];
        var total = 0;
        while (total < buffer.Length)
        {
            var read = await stream.ReadOutputAsync(buffer, total, buffer.Length - total, cancellationToken);
            if (read.EOF)
            {
                break;
            }

            total += read.Count;
        }

        return Encoding.UTF8.GetString(buffer, 0, total);
    }

    private async Task<string> CreateContainerAsync(
        SessionId id,
        RepositoryUrl repository,
        string image,
        SessionLimits limits,
        CancellationToken cancellationToken)
    {
        await network.EnsureExistsAsync(cancellationToken);
        await images.EnsurePresentAsync(image, cancellationToken);
        await checkout.CheckOutAsync(id, repository, cancellationToken);
        var created = await docker.Containers.CreateContainerAsync(specification.Describe(id, image, limits), cancellationToken);
        return created.ID;
    }

    private Task RemoveContainerAsync(string containerId, CancellationToken cancellationToken) =>
        docker.Containers.RemoveContainerAsync(
            containerId,
            new ContainerRemoveParameters { Force = true },
            cancellationToken);

    private async Task<ContainerListResponse?> FindContainerAsync(SessionId id, CancellationToken cancellationToken)
    {
        var containers = await ListContainersAsync(SessionResources.SessionFilter(id), cancellationToken);
        return containers.SingleOrDefault();
    }

    private Task<IList<ContainerListResponse>> ListContainersAsync(
        IDictionary<string, IDictionary<string, bool>> filters,
        CancellationToken cancellationToken) =>
        docker.Containers.ListContainersAsync(
            new ContainersListParameters { All = true, Filters = filters },
            cancellationToken);

    private async Task<Session> ToSessionAsync(ContainerListResponse container, CancellationToken cancellationToken)
    {
        var state = SessionStates.FromContainerState(container.State);
        var (activity, title) = state == SessionState.Running
            ? await activities.ReadAsync(container.ID, cancellationToken)
            : (null, null);

        return new Session(
            SessionIdOf(container),
            state,
            new DateTimeOffset(container.Created.ToUniversalTime()),
            activity,
            title);
    }

    private static SessionId SessionIdOf(ContainerListResponse container) =>
        container.Labels is not null
        && container.Labels.TryGetValue(SessionNaming.SessionLabel, out var label)
        && SessionId.TryParse(label, out var id)
            ? id
            : throw new InvalidOperationException($"Container {container.ID} has no valid session label.");
}

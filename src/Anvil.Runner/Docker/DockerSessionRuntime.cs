using Anvil.Runner.Sessions;
using Docker.DotNet;
using Docker.DotNet.Models;

namespace Anvil.Runner.Docker;

public sealed class DockerSessionRuntime(
    IDockerClient docker,
    SessionContainerSpecification specification,
    AgentNetwork network,
    WorkspaceCheckout checkout,
    SessionActivityReader activities) : ISessionRuntime
{
    public async Task<Session> StartAsync(SessionId id, RepositoryUrl repository, CancellationToken cancellationToken)
    {
        var containerId = (await FindContainerAsync(id, cancellationToken))?.ID
            ?? await CreateContainerAsync(id, repository, cancellationToken);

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

    private async Task<string> CreateContainerAsync(
        SessionId id,
        RepositoryUrl repository,
        CancellationToken cancellationToken)
    {
        await network.EnsureExistsAsync(cancellationToken);
        await checkout.CheckOutAsync(id, repository, cancellationToken);
        var created = await docker.Containers.CreateContainerAsync(specification.Describe(id), cancellationToken);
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
        var activity = state == SessionState.Running
            ? await activities.ReadAsync(container.ID, cancellationToken)
            : null;

        return new Session(
            SessionIdOf(container),
            state,
            new DateTimeOffset(container.Created.ToUniversalTime()),
            activity);
    }

    private static SessionId SessionIdOf(ContainerListResponse container) =>
        container.Labels is not null
        && container.Labels.TryGetValue(SessionResources.SessionLabel, out var label)
        && SessionId.TryParse(label, out var id)
            ? id
            : throw new InvalidOperationException($"Container {container.ID} has no valid session label.");
}

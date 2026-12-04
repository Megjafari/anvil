using System.Collections.Concurrent;
using Anvil.Runner.Sessions;
using Docker.DotNet;
using Docker.DotNet.Models;

namespace Anvil.Runner.Docker;

public sealed class WorkspaceCheckout(
    IDockerClient docker,
    SessionContainerSpecification specification,
    ILogger<WorkspaceCheckout> logger) : IDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(10);

    private readonly ConcurrentDictionary<string, SemaphoreSlim> _mirrorLocks = new();

    public async Task CheckOutAsync(SessionId id, RepositoryUrl repository, CancellationToken cancellationToken)
    {
        var mirrorLock = _mirrorLocks.GetOrAdd(repository.MirrorName, _ => new SemaphoreSlim(1, 1));
        await mirrorLock.WaitAsync(cancellationToken);
        try
        {
            await RunCheckoutAsync(id, repository, cancellationToken);
        }
        finally
        {
            mirrorLock.Release();
        }
    }

    public void Dispose()
    {
        foreach (var mirrorLock in _mirrorLocks.Values)
        {
            mirrorLock.Dispose();
        }
    }

    private async Task RunCheckoutAsync(SessionId id, RepositoryUrl repository, CancellationToken cancellationToken)
    {
        await RemoveLeftoverAsync(id, cancellationToken);
        var container = await docker.Containers.CreateContainerAsync(
            specification.DescribeCheckout(id, repository),
            cancellationToken);
        try
        {
            var exitCode = await RunToCompletionAsync(container.ID, repository, cancellationToken);
            if (exitCode != 0)
            {
                throw new CheckoutFailedException(await ReadFailureAsync(container.ID, cancellationToken));
            }

            logger.LogInformation("Checked out {Repository} for session {SessionId}", repository, id);
        }
        finally
        {
            await RemoveAsync(container.ID);
        }
    }

    private async Task<long> RunToCompletionAsync(
        string containerId,
        RepositoryUrl repository,
        CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);
        try
        {
            await docker.Containers.StartContainerAsync(containerId, new ContainerStartParameters(), timeout.Token);
            var result = await docker.Containers.WaitContainerAsync(containerId, timeout.Token);
            return result.StatusCode;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new CheckoutFailedException(
                $"Checking out {repository} took longer than {Timeout.TotalMinutes} minutes.");
        }
    }

    private async Task<string> ReadFailureAsync(string containerId, CancellationToken cancellationToken)
    {
        using var logs = await docker.Containers.GetContainerLogsAsync(
            containerId,
            new ContainerLogsParameters { ShowStderr = true, ShowStdout = false, Tail = "1" },
            cancellationToken);
        var (_, stderr) = await logs.ReadOutputToEndAsync(cancellationToken);
        return string.IsNullOrWhiteSpace(stderr) ? "The repository could not be checked out." : stderr.Trim();
    }

    private async Task RemoveLeftoverAsync(SessionId id, CancellationToken cancellationToken)
    {
        var leftovers = await docker.Containers.ListContainersAsync(
            new ContainersListParameters { All = true, Filters = SessionResources.CheckoutFilter(id) },
            cancellationToken);

        foreach (var leftover in leftovers)
        {
            await RemoveAsync(leftover.ID);
        }
    }

    private Task RemoveAsync(string containerId) =>
        docker.Containers.RemoveContainerAsync(
            containerId,
            new ContainerRemoveParameters { Force = true },
            CancellationToken.None);
}

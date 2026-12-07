using System.Collections.Concurrent;
using Anvil.Runner.Sessions;
using k8s.Models;

namespace Anvil.Runner.Kubernetes;

public sealed class PodCheckout(
    SessionPods pods,
    SessionPodSpecification specification,
    ILogger<PodCheckout> logger) : IDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(1);
    private static readonly HashSet<string> StuckReasons =
    [
        "ErrImagePull",
        "ImagePullBackOff",
        "InvalidImageName",
        "CreateContainerConfigError",
        "CreateContainerError",
    ];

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
        var name = SessionNaming.CheckoutName(id);
        await pods.RemoveAndWaitAsync(name, cancellationToken);
        await pods.CreateAsync(specification.DescribeCheckout(id, repository), cancellationToken);
        try
        {
            await WaitForSuccessAsync(name, repository, cancellationToken);
            logger.LogInformation("Checked out {Repository} for session {SessionId}", repository, id);
        }
        finally
        {
            await pods.RemoveAsync(name, CancellationToken.None);
        }
    }

    private async Task WaitForSuccessAsync(string name, RepositoryUrl repository, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);
        try
        {
            while (true)
            {
                var pod = await pods.FindAsync(name, timeout.Token)
                    ?? throw new CheckoutFailedException("The checkout was removed before it finished.");
                if (pod.Status?.Phase == "Succeeded")
                {
                    return;
                }

                if (FailureOf(pod) is { } failure)
                {
                    throw new CheckoutFailedException(failure);
                }

                await Task.Delay(PollInterval, timeout.Token);
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new CheckoutFailedException(
                $"Checking out {repository} took longer than {Timeout.TotalMinutes} minutes.");
        }
    }

    private static string? FailureOf(V1Pod pod)
    {
        var state = pod.Status?.ContainerStatuses?.SingleOrDefault()?.State;
        if (pod.Status?.Phase == "Failed")
        {
            return LastLine(state?.Terminated?.Message) ?? "The repository could not be checked out.";
        }

        return state?.Waiting is { } waiting && StuckReasons.Contains(waiting.Reason)
            ? $"The checkout could not start: {waiting.Reason}."
            : null;
    }

    private static string? LastLine(string? message) =>
        message?.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).LastOrDefault();
}

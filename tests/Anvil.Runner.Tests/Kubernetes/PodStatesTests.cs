using Anvil.Runner.Kubernetes;
using Anvil.Runner.Sessions;
using k8s.Models;

namespace Anvil.Runner.Tests.Kubernetes;

public sealed class PodStatesTests
{
    private static V1Pod Pod(string phase, V1ContainerState? state = null, DateTime? deletedAt = null) => new()
    {
        Metadata = new V1ObjectMeta { DeletionTimestamp = deletedAt },
        Status = new V1PodStatus
        {
            Phase = phase,
            ContainerStatuses = state is null ? null : [new V1ContainerStatus { Name = "agent", State = state }],
        },
    };

    [Fact]
    public void FromPod_IsRunningOnlyWhileTheAgentRuns()
    {
        Assert.Equal(SessionState.Running, PodStates.FromPod(Pod("Running", new V1ContainerState { Running = new V1ContainerStateRunning() })));
        Assert.Equal(SessionState.Starting, PodStates.FromPod(Pod("Running", new V1ContainerState { Waiting = new V1ContainerStateWaiting { Reason = "CrashLoopBackOff" } })));
    }

    [Theory]
    [InlineData("Pending", SessionState.Starting)]
    [InlineData("Succeeded", SessionState.Exited)]
    [InlineData("Failed", SessionState.Exited)]
    [InlineData("Unknown", SessionState.Exited)]
    public void FromPod_MapsThePhase(string phase, SessionState expected)
    {
        Assert.Equal(expected, PodStates.FromPod(Pod(phase)));
    }

    [Theory]
    [InlineData("Succeeded", true)]
    [InlineData("Failed", true)]
    [InlineData("Running", false)]
    [InlineData("Pending", false)]
    public void IsFinished_IsTrueOnceThePodHasEnded(string phase, bool expected)
    {
        Assert.Equal(expected, PodStates.IsFinished(Pod(phase)));
    }

    [Fact]
    public void IsDeleting_FollowsTheDeletionTimestamp()
    {
        Assert.True(PodStates.IsDeleting(Pod("Running", deletedAt: DateTime.UtcNow)));
        Assert.False(PodStates.IsDeleting(Pod("Running")));
    }
}

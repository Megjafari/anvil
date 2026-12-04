namespace Anvil.Api.Sessions;

public sealed class Session
{
    public const int FailureReasonMaxLength = 500;

    private Session(Guid id, Guid repositoryId, DateTimeOffset createdAt)
    {
        Id = id;
        RepositoryId = repositoryId;
        CreatedAt = createdAt;
        State = SessionState.Starting;
    }

    public Guid Id { get; private set; }

    public Guid RepositoryId { get; private set; }

    public SessionState State { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? EndedAt { get; private set; }

    public string? FailureReason { get; private set; }

    public bool IsRunning => State == SessionState.Running;

    public static Session Create(Guid repositoryId, TimeProvider time) =>
        new(Guid.CreateVersion7(), repositoryId, time.GetUtcNow());

    public void MarkRunning()
    {
        EnsureState(SessionState.Starting);
        State = SessionState.Running;
    }

    public void Restart()
    {
        EnsureState(SessionState.Stopped, SessionState.Failed);
        State = SessionState.Starting;
        EndedAt = null;
        FailureReason = null;
    }

    public void Stop(TimeProvider time)
    {
        if (State is SessionState.Stopped or SessionState.Failed)
        {
            return;
        }

        State = SessionState.Stopped;
        EndedAt = time.GetUtcNow();
    }

    public void Fail(string reason, TimeProvider time)
    {
        State = SessionState.Failed;
        EndedAt = time.GetUtcNow();
        FailureReason = reason.Length <= FailureReasonMaxLength ? reason : reason[..FailureReasonMaxLength];
    }

    private void EnsureState(params SessionState[] allowed)
    {
        if (!allowed.Contains(State))
        {
            throw new InvalidOperationException($"Session {Id} is {State} and cannot make this transition.");
        }
    }
}

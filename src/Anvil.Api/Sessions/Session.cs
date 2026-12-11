namespace Anvil.Api.Sessions;

public sealed class Session
{
    public const int FailureReasonMaxLength = 500;
    public const int NameMaxLength = 100;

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

    // Chosen by you, or else taken from the first message to Claude. Null until either.
    public string? Name { get; private set; }

    public SessionActivity? Activity { get; private set; }

    public DateTimeOffset? ActivityChangedAt { get; private set; }

    public bool IsRunning => State == SessionState.Running;

    public static Session Create(Guid repositoryId, TimeProvider time) =>
        new(Guid.CreateVersion7(), repositoryId, time.GetUtcNow());

    public void MarkRunning()
    {
        EnsureState(SessionState.Starting);
        State = SessionState.Running;
    }

    public bool ObserveActivity(SessionActivity? activity, TimeProvider time)
    {
        if (State != SessionState.Running || activity == Activity)
        {
            return false;
        }

        Activity = activity;
        ActivityChangedAt = time.GetUtcNow();
        return true;
    }

    // A name you chose stays; clearing it lets the first message name the session again.
    public bool ObserveTitle(string? title)
    {
        if (Name is not null || string.IsNullOrWhiteSpace(title))
        {
            return false;
        }

        Name = title.Length <= NameMaxLength ? title : title[..NameMaxLength];
        return true;
    }

    public void Rename(string? name) => Name = string.IsNullOrWhiteSpace(name) ? null : name.Trim();

    public bool ResumeAfterRecovery()
    {
        if (State != SessionState.Stopped)
        {
            return false;
        }

        State = SessionState.Running;
        EndedAt = null;
        return true;
    }

    public void Restart()
    {
        EnsureState(SessionState.Stopped, SessionState.Failed);
        State = SessionState.Starting;
        EndedAt = null;
        FailureReason = null;
        ClearActivity();
    }

    public void Stop(TimeProvider time)
    {
        if (State is SessionState.Stopped or SessionState.Failed)
        {
            return;
        }

        State = SessionState.Stopped;
        EndedAt = time.GetUtcNow();
        ClearActivity();
    }

    public void Fail(string reason, TimeProvider time)
    {
        State = SessionState.Failed;
        EndedAt = time.GetUtcNow();
        FailureReason = reason.Length <= FailureReasonMaxLength ? reason : reason[..FailureReasonMaxLength];
        ClearActivity();
    }

    private void ClearActivity()
    {
        Activity = null;
        ActivityChangedAt = null;
    }

    private void EnsureState(params SessionState[] allowed)
    {
        if (!allowed.Contains(State))
        {
            throw new InvalidOperationException($"Session {Id} is {State} and cannot make this transition.");
        }
    }
}

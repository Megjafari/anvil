using System.Text.Json.Serialization;

namespace Anvil.Runner.GitHub;

[JsonConverter(typeof(JsonStringEnumConverter<PullRequestState>))]
public enum PullRequestState
{
    Open,
    Closed,
    Merged,
}

// Unknown when the token may not read the checks.
[JsonConverter(typeof(JsonStringEnumConverter<ChecksState>))]
public enum ChecksState
{
    None,
    Pending,
    Passing,
    Failing,
    Unknown,
}

public sealed record GitHubPullRequest(int Number, string Url, string Title, PullRequestState State, ChecksState Checks);

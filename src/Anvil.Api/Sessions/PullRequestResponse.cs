using Anvil.Api.Runner;

namespace Anvil.Api.Sessions;

// Null when the session's branch has no pull request.
public sealed record PullRequestResponse(RunnerPullRequest? PullRequest);

namespace Anvil.Api.Runner;

// State is Open, Closed or Merged; Checks is None, Pending, Passing, Failing or Unknown.
public sealed record RunnerPullRequest(int Number, string Url, string Title, string State, string Checks);

namespace Anvil.Api.Runner;

public sealed record RunnerGitResult(bool Succeeded, string Output);

public sealed record RunnerPushResult(bool Succeeded, string Branch, string Output);

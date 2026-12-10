namespace Anvil.Api.Runner;

public sealed record RunnerPushResult(bool Succeeded, string Branch, string Output);

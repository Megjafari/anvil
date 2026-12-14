namespace Anvil.Api.Runner;

// Which tokens are set, never their values. IsEditable is false when the runner reads them from its environment.
public sealed record RunnerCredentials(bool IsEditable, bool HasClaudeCode, bool HasGitHub);

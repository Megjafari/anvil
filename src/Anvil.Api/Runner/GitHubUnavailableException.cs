namespace Anvil.Api.Runner;

public sealed class GitHubUnavailableException(string message) : Exception(message);

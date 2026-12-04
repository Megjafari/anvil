namespace Anvil.Api.Runner;

public sealed class SessionStartFailedException(string reason) : Exception(reason);

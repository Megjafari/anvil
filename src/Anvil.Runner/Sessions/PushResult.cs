namespace Anvil.Runner.Sessions;

public sealed record PushResult(bool Succeeded, string Branch, string Output);

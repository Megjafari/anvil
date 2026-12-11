namespace Anvil.Api.Sessions;

// An empty name goes back to the one from the first message to Claude.
public sealed record RenameSessionRequest(string? Name);

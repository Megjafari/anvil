using Anvil.Runner.Sessions;

namespace Anvil.Runner.Api;

public sealed record CommitRequest(string? Message);

public sealed record FilesRequest(FileAction? Action, IReadOnlyList<string>? Paths);

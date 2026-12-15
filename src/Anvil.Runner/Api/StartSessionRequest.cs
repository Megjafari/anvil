using Anvil.Runner.Sessions;

namespace Anvil.Runner.Api;

// The repository's build and test commands, if set, for Claude's run_build and run_test tools in the session.
public sealed record StartSessionRequest(
    string? CloneUrl,
    Toolchain Toolchain = Toolchain.None,
    string? BuildCommand = null,
    string? TestCommand = null,
    SessionLimits? Limits = null);

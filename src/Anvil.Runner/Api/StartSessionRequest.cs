using Anvil.Runner.Sessions;

namespace Anvil.Runner.Api;

public sealed record StartSessionRequest(string? CloneUrl, Toolchain Toolchain = Toolchain.None);

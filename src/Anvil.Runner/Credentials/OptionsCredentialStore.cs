using Anvil.Runner.Docker;
using Microsoft.Extensions.Options;

namespace Anvil.Runner.Credentials;

// shortcut: Docker sessions keep reading their tokens from the runner's environment; make this editable if Compose is
// used again.
public sealed class OptionsCredentialStore(IOptions<SessionContainerOptions> options) : ICredentialStore
{
    public Task<string?> GetAsync(CredentialKind kind, CancellationToken cancellationToken) =>
        Task.FromResult(Blank(kind == CredentialKind.GitHub ? options.Value.GitHubToken : options.Value.ClaudeCodeToken));

    public Task<CredentialStatus> GetStatusAsync(CancellationToken cancellationToken) =>
        Task.FromResult(new CredentialStatus(
            false,
            Blank(options.Value.ClaudeCodeToken) is not null,
            Blank(options.Value.GitHubToken) is not null));

    public Task SetAsync(CredentialKind kind, string value, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("This runner reads its tokens from its environment. Change them there.");

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
}

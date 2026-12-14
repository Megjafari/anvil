namespace Anvil.Runner.Credentials;

public enum CredentialKind
{
    ClaudeCode,
    GitHub,
}

// Which tokens are set; their values never leave the runner. IsEditable is false when the tokens come from the runner's
// environment, as with Docker sessions.
public sealed record CredentialStatus(bool IsEditable, bool HasClaudeCode, bool HasGitHub);

// The Claude Code and GitHub tokens: the sessions get both, and the runner reads GitHub with the same token.
public interface ICredentialStore
{
    Task<string?> GetAsync(CredentialKind kind, CancellationToken cancellationToken);

    Task<CredentialStatus> GetStatusAsync(CancellationToken cancellationToken);

    // Throws InvalidOperationException when the store is not editable. New sessions get the new value.
    Task SetAsync(CredentialKind kind, string value, CancellationToken cancellationToken);
}

namespace Anvil.Runner.Sessions;

// ImageDigest is the image the session runs, as repository@sha256:..., when the runtime can tell.
// shortcut: Docker sessions leave it null; inspect the image's RepoDigests if Compose is used again.
public sealed record Session(
    SessionId Id,
    SessionState State,
    DateTimeOffset CreatedAt,
    SessionActivity? Activity = null,
    string? Title = null,
    string? ImageDigest = null);

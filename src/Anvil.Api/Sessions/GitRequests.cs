namespace Anvil.Api.Sessions;

public enum FileAction
{
    Stage,
    Unstage,
    Discard,
}

public sealed record CommitRequest(string? Message)
{
    public const int MessageMaxLength = 2000;

    public bool IsValid => !string.IsNullOrWhiteSpace(Message) && Message.Length <= MessageMaxLength;
}

public sealed record FilesRequest(FileAction? Action, IReadOnlyList<string>? Paths)
{
    public const int MaximumPaths = 1000;

    public bool IsValid => Action is not null && Paths is { Count: > 0 and <= MaximumPaths } && Paths.All(IsValidPath);

    // Relative and inside the repository. The runner checks the same.
    private static bool IsValidPath(string? path) =>
        !string.IsNullOrWhiteSpace(path)
        && !path.StartsWith('/')
        && !path.Contains('\0', StringComparison.Ordinal)
        && !path.Contains('\n', StringComparison.Ordinal)
        && !path.Split('/').Contains("..");
}

namespace Anvil.Api.Sessions;

public sealed record PushResponse(string Branch, string? PullRequestUrl)
{
    // shortcut: only GitHub gets a pull request link, add other hosts when a repository lives elsewhere.
    public static PushResponse For(string branch, string cloneUrl)
    {
        var url = new Uri(cloneUrl);
        var repository = url.AbsolutePath.Trim('/');
        repository = repository.EndsWith(".git", StringComparison.Ordinal) ? repository[..^4] : repository;
        return new PushResponse(
            branch,
            url.Host == "github.com" ? $"https://github.com/{repository}/compare/{branch}?expand=1" : null);
    }
}

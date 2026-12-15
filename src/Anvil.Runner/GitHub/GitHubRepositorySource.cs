using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Anvil.Runner.Credentials;
using Anvil.Runner.Sessions;

namespace Anvil.Runner.GitHub;

public sealed partial class GitHubRepositorySource(HttpClient http, ICredentialStore credentials)
    : IGitHubRepositorySource
{
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);
    public static readonly Uri FirstPage = new("https://api.github.com/user/repos?per_page=100&sort=pushed");
    public static readonly Uri GraphQl = new("https://api.github.com/graphql");

    private const string ContributionsQuery =
        "query { viewer { contributionsCollection { contributionCalendar { totalContributions " +
        "weeks { contributionDays { date contributionCount contributionLevel } } } } } }";

    private static readonly string[] Levels = ["NONE", "FIRST_QUARTILE", "SECOND_QUARTILE", "THIRD_QUARTILE", "FOURTH_QUARTILE"];

    private const int MaxPages = 10;
    private const int ParallelPushChecks = 6;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    };

    public async Task<GitHubRepositoryList> ListAsync(CancellationToken cancellationToken)
    {
        var token = await credentials.GetAsync(CredentialKind.GitHub, cancellationToken);
        if (string.IsNullOrWhiteSpace(token))
        {
            return GitHubRepositoryList.WithoutToken;
        }

        var listed = await ListReadableAsync(token, cancellationToken);
        var repositories = new GitHubRepository[listed.Count];
        await Parallel.ForEachAsync(
            Enumerable.Range(0, listed.Count),
            new ParallelOptions { MaxDegreeOfParallelism = ParallelPushChecks, CancellationToken = cancellationToken },
            async (index, checkCancellation) =>
            {
                var repository = listed[index];
                repositories[index] = new GitHubRepository(
                    repository.FullName,
                    repository.CloneUrl,
                    repository.Description,
                    repository.Private,
                    await CanPushAsync(token, repository.CloneUrl, checkCancellation),
                    repository.PushedAt);
            });
        return new GitHubRepositoryList(true, repositories);
    }

    public async Task<GitHubContributions> ContributionsAsync(CancellationToken cancellationToken)
    {
        var token = await credentials.GetAsync(CredentialKind.GitHub, cancellationToken);
        if (string.IsNullOrWhiteSpace(token))
        {
            return GitHubContributions.WithoutToken;
        }

        using var request = ApiRequest(GraphQl, token);
        request.Method = HttpMethod.Post;
        request.Content = JsonContent.Create(new { query = ContributionsQuery });
        using var response = await http.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new GitHubUnavailableException(
                $"GitHub answered {(int)response.StatusCode} when reading contributions. Check that the GitHub token is valid.");
        }

        var calendar = (await response.Content.ReadFromJsonAsync<ContributionsAnswer>(Json, cancellationToken))
            ?.Data?.Viewer?.ContributionsCollection?.ContributionCalendar
            ?? throw new GitHubUnavailableException("GitHub sent no contribution calendar.");
        return new GitHubContributions(
            true,
            calendar.TotalContributions,
            [.. (calendar.Weeks ?? []).SelectMany(week => week.ContributionDays ?? []).Select(day => new ContributionDay(
                day.Date,
                day.ContributionCount,
                Math.Max(0, Array.IndexOf(Levels, day.ContributionLevel))))]);
    }

    private async Task<List<ListedRepository>> ListReadableAsync(string token, CancellationToken cancellationToken)
    {
        var repositories = new List<ListedRepository>();
        var page = FirstPage;
        for (var pages = 0; page is not null && pages < MaxPages; pages++)
        {
            using var request = ApiRequest(page, token);
            using var response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                throw new GitHubUnavailableException(
                    $"GitHub answered {(int)response.StatusCode} when listing repositories. Check that the GitHub token is valid.");
            }

            var listed = await response.Content.ReadFromJsonAsync<List<ListedRepository>>(Json, cancellationToken) ?? [];
            repositories.AddRange(listed.Where(repository => RepositoryUrl.TryParse(repository.CloneUrl, out _)));
            page = NextPage(response.Headers);
        }

        return repositories;
    }

    public async Task<GitHubPullRequest?> FindPullRequestAsync(
        RepositoryUrl repository,
        string branch,
        CancellationToken cancellationToken)
    {
        if (repository.Value.Host != "github.com"
            || RepositoryPath().Match(repository.Value.AbsolutePath) is not { Success: true } path
            || path.Groups["name"].Value.Trim('.').Length == 0)
        {
            return null;
        }

        var name = $"{path.Groups["owner"].Value}/{path.Groups["name"].Value}";
        var token = await credentials.GetAsync(CredentialKind.GitHub, cancellationToken);
        using var request = ApiRequest(
            new Uri($"https://api.github.com/repos/{name}/pulls?state=all&per_page=1&head={path.Groups["owner"].Value}:{Uri.EscapeDataString(branch)}"),
            token);
        using var response = await http.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new GitHubUnavailableException(
                $"GitHub answered {(int)response.StatusCode} when looking for the pull request. Check that the GitHub token may read pull requests.");
        }

        var pulls = await response.Content.ReadFromJsonAsync<List<ListedPullRequest>>(Json, cancellationToken) ?? [];
        if (pulls is not [var pull, ..])
        {
            return null;
        }

        var state = pull.MergedAt is not null ? PullRequestState.Merged
            : pull.State == "open" ? PullRequestState.Open
            : PullRequestState.Closed;
        return new GitHubPullRequest(pull.Number, pull.HtmlUrl, pull.Title, state, await ChecksAsync(name, pull.Head.Sha, token, cancellationToken));
    }

    // Check runs cover GitHub Actions and apps, but a fine-grained token cannot be given the Checks permission, so then
    // GitHub Actions' own workflow runs, which Actions (read) allows.
    // shortcut: not the older commit statuses; add those if a repository reports CI through statuses.
    private async Task<ChecksState> ChecksAsync(string name, string sha, string? token, CancellationToken cancellationToken)
    {
        var commit = Uri.EscapeDataString(sha);
        var checkRuns = await GetOrNullAsync<CheckRunList>(
            new Uri($"https://api.github.com/repos/{name}/commits/{commit}/check-runs?per_page=100"), token, cancellationToken);
        if (checkRuns is not null)
        {
            return SummarizeChecks((checkRuns.CheckRuns ?? []).Select(run => (run.Status, run.Conclusion)));
        }

        var workflowRuns = await GetOrNullAsync<WorkflowRunList>(
            new Uri($"https://api.github.com/repos/{name}/actions/runs?head_sha={commit}&per_page=100"), token, cancellationToken);
        return workflowRuns is null
            ? ChecksState.Unknown
            : SummarizeChecks((workflowRuns.WorkflowRuns ?? []).Select(run => (run.Status, run.Conclusion)));
    }

    private async Task<T?> GetOrNullAsync<T>(Uri uri, string? token, CancellationToken cancellationToken)
        where T : class
    {
        using var request = ApiRequest(uri, token);
        using var response = await http.SendAsync(request, cancellationToken);
        return response.IsSuccessStatusCode ? await response.Content.ReadFromJsonAsync<T>(Json, cancellationToken) : null;
    }

    internal static ChecksState SummarizeChecks(IEnumerable<(string Status, string? Conclusion)> runs)
    {
        var list = runs.ToList();
        return list.Count == 0 ? ChecksState.None
            : list.Any(run => run.Conclusion is "failure" or "timed_out" or "cancelled" or "action_required" or "startup_failure") ? ChecksState.Failing
            : list.Any(run => run.Status != "completed") ? ChecksState.Pending
            : ChecksState.Passing;
    }

    // Sends the token when there is one; without it GitHub still answers for public repositories.
    private static HttpRequestMessage ApiRequest(Uri uri, string? token)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, uri);
        if (!string.IsNullOrWhiteSpace(token))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        request.Headers.Add("X-GitHub-Api-Version", "2022-11-28");
        return request;
    }

    private async Task<bool> CanPushAsync(string token, string cloneUrl, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{cloneUrl}/info/refs?service=git-receive-pack");
        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Basic",
            Convert.ToBase64String(Encoding.UTF8.GetBytes($"x-access-token:{token}")));
        request.Headers.UserAgent.ParseAdd("git/anvil-runner");
        try
        {
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            return response.StatusCode == HttpStatusCode.OK;
        }
        catch (HttpRequestException)
        {
            return false;
        }
    }

    private static Uri? NextPage(HttpResponseHeaders headers) =>
        headers.TryGetValues("Link", out var links)
        && NextLink().Match(string.Join(',', links)) is { Success: true } match
            ? new Uri(match.Groups["url"].Value)
            : null;

    [GeneratedRegex("<(?<url>[^>]+)>;\\s*rel=\"next\"")]
    private static partial Regex NextLink();

    [GeneratedRegex(@"^/(?<owner>[A-Za-z0-9-]+)/(?<name>[A-Za-z0-9._-]+?)(?:\.git)?/?$")]
    private static partial Regex RepositoryPath();

    private sealed record ListedRepository(
        string FullName,
        string CloneUrl,
        string? Description,
        bool Private,
        DateTimeOffset? PushedAt);

    private sealed record ListedPullRequest(int Number, string HtmlUrl, string Title, string State, DateTimeOffset? MergedAt, PullRequestHead Head);

    private sealed record PullRequestHead(string Sha);

    private sealed record CheckRunList(List<CheckRun>? CheckRuns);

    private sealed record CheckRun(string Status, string? Conclusion);

    private sealed record WorkflowRunList(List<CheckRun>? WorkflowRuns);

    // GraphQL names its fields in camel case, unlike the REST answers above.
    private sealed record ContributionsAnswer([property: JsonPropertyName("data")] ContributionsData? Data);

    private sealed record ContributionsData([property: JsonPropertyName("viewer")] ContributionsViewer? Viewer);

    private sealed record ContributionsViewer(
        [property: JsonPropertyName("contributionsCollection")] ContributionsCollection? ContributionsCollection);

    private sealed record ContributionsCollection(
        [property: JsonPropertyName("contributionCalendar")] ContributionCalendar? ContributionCalendar);

    private sealed record ContributionCalendar(
        [property: JsonPropertyName("totalContributions")] int TotalContributions,
        [property: JsonPropertyName("weeks")] List<ContributionWeek>? Weeks);

    private sealed record ContributionWeek([property: JsonPropertyName("contributionDays")] List<CalendarDay>? ContributionDays);

    private sealed record CalendarDay(
        [property: JsonPropertyName("date")] DateOnly Date,
        [property: JsonPropertyName("contributionCount")] int ContributionCount,
        [property: JsonPropertyName("contributionLevel")] string? ContributionLevel);
}

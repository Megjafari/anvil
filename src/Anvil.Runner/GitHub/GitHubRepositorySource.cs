using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Anvil.Runner.Docker;
using Anvil.Runner.Sessions;
using Microsoft.Extensions.Options;

namespace Anvil.Runner.GitHub;

public sealed partial class GitHubRepositorySource(HttpClient http, IOptions<SessionContainerOptions> options)
    : IGitHubRepositorySource
{
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);
    public static readonly Uri FirstPage = new("https://api.github.com/user/repos?per_page=100&sort=pushed");

    private const int MaxPages = 10;
    private const int ParallelPushChecks = 6;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    };

    public async Task<GitHubRepositoryList> ListAsync(CancellationToken cancellationToken)
    {
        var token = options.Value.GitHubToken;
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

    private async Task<List<ListedRepository>> ListReadableAsync(string token, CancellationToken cancellationToken)
    {
        var repositories = new List<ListedRepository>();
        var page = FirstPage;
        for (var pages = 0; page is not null && pages < MaxPages; pages++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, page);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            request.Headers.Accept.ParseAdd("application/vnd.github+json");
            request.Headers.Add("X-GitHub-Api-Version", "2022-11-28");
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

    private sealed record ListedRepository(
        string FullName,
        string CloneUrl,
        string? Description,
        bool Private,
        DateTimeOffset? PushedAt);
}

using System.Net;
using System.Net.Http.Json;
using Anvil.Runner.Api;
using Anvil.Runner.Sessions;
using Anvil.Runner.Tests.Sessions;
using Microsoft.Extensions.DependencyInjection;

namespace Anvil.Runner.Tests.Api;

public sealed class CheckpointEndpointsTests : IDisposable
{
    private static readonly CancellationToken Cancellation = TestContext.Current.CancellationToken;

    private readonly RunnerApiFactory _factory = new();
    private readonly ScriptWorkspace _workspace = new();

    public void Dispose()
    {
        _factory.Dispose();
        _workspace.Dispose();
    }

    [Fact]
    public async Task Restore_BringsBackFilesAndStagingAndKeepsCommits()
    {
        var (client, path) = await RunningSessionAsync();
        _workspace.Write("a.txt", "a\nfirst edit\n");
        _workspace.Write("staged.txt", "staged\n");
        _workspace.Git("add", "staged.txt");
        _workspace.Write("node_modules/package.js", "kept\n");
        var saved = await client.PostAsync(path, null, Cancellation);
        var checkpoint = (await saved.Content.ReadFromJsonAsync<CreatedCheckpointResponse>(Cancellation))!.Id;

        _workspace.Write("later.txt", "later\n");
        _workspace.Git("add", "later.txt");
        _workspace.Git("commit", "-q", "-m", "Claude's commit", "--", "later.txt");
        _workspace.Write("a.txt", "rewritten\n");
        var changes = await client.GetFromJsonAsync<CheckpointChanges>($"{path}/{checkpoint}/changes", Cancellation);
        var restored = await client.PostAsync($"{path}/{checkpoint}/restore", null, Cancellation);
        var checkpoints = await client.GetFromJsonAsync<List<SessionCheckpoint>>(path, Cancellation);

        Assert.Equal(1, changes?.CommitsSince);
        Assert.Equal([("M", "a.txt"), ("D", "later.txt")], changes?.Files.Select(file => (file.Status, file.Path)));
        Assert.Equal(HttpStatusCode.NoContent, restored.StatusCode);
        Assert.Equal("a\nfirst edit\n", _workspace.Read("a.txt"));
        Assert.Null(_workspace.Read("later.txt"));
        Assert.Equal("kept\n", _workspace.Read("node_modules/package.js"));
        Assert.Equal("Claude's commit", _workspace.Git("log", "-1", "--format=%s").Trim());
        Assert.Equal(" M a.txt\nD  later.txt\nA  staged.txt\n", _workspace.Git("status", "--short"));
        Assert.Equal(
            $"Before restoring, {WorkspaceCheckpoints.SavedByYou} ({checkpoint})",
            $"{string.Join(", ", checkpoints!.Select(saved => saved.Label))} ({checkpoints![^1].Id})");
        Assert.Equal("rewritten\n", _workspace.Git("show", $"refs/anvil/checkpoints/{checkpoints![0].Id}:a.txt"));
    }

    [Fact]
    public void Prompt_NamesTheCheckpointAfterTheMessageAndSkipsAnUnchangedWorkspace()
    {
        _workspace.Write("a.txt", "changed\n");

        _workspace.Run(["sh", "-c", "anvil-checkpoint prompt"], """{"prompt":"Add dark\n   mode"}""");
        _workspace.Run(["sh", "-c", "anvil-checkpoint prompt"], """{"prompt":"Again"}""");

        Assert.Equal("Before: Add dark mode", Assert.Single(_workspace.Run(["sh", "-c", "anvil-checkpoint list"]).Trim().Split('\n')).Split('\t')[1]);
    }

    [Fact]
    public async Task Checkpoints_ExplainAnOlderImageAndRefuseUnknownIds()
    {
        var (client, path) = await RunningSessionAsync();

        var unknown = await client.GetAsync($"{path}/123/changes", Cancellation);
        var badId = await client.PostAsync($"{path}/..%2F..;rm/restore", null, Cancellation);
        Runtime.CommandOutput = _ => "outdated\n";
        var outdated = await client.GetAsync(path, Cancellation);

        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, badId.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, outdated.StatusCode);
    }

    private InMemorySessionRuntime Runtime => (InMemorySessionRuntime)_factory.Services.GetRequiredService<ISessionRuntime>();

    private async Task<(HttpClient Client, string Path)> RunningSessionAsync()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Anvil-Runner-Key", RunnerApiFactory.ApiKey);
        var id = Guid.NewGuid().ToString("N");
        await client.PutAsJsonAsync($"/sessions/{id}", new StartSessionRequest("https://github.com/example/anvil.git"), Cancellation);
        Runtime.CommandOutput = command => _workspace.Run(command);
        return (client, $"/sessions/{id}/checkpoints");
    }
}

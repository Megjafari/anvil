using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Anvil.Api.Repositories;
using Anvil.Api.Sessions;

namespace Anvil.Api.Tests.Infrastructure;

internal sealed class ApiClient(HttpClient http)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(10);

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public HttpClient Http => http;

    public async Task<RepositoryResponse> RegisterRepositoryAsync(string? name = null)
    {
        var response = await http.PostAsJsonAsync(
            "/api/repositories",
            new RepositoryDefinition(name ?? $"repo-{Guid.NewGuid():N}", "https://github.com/Megjafari/anvil.git"),
            Cancellation);
        response.EnsureSuccessStatusCode();
        return await ReadAsync<RepositoryResponse>(response);
    }

    public async Task<SessionResponse> RequestSessionAsync(Guid repositoryId)
    {
        var response = await http.PostAsJsonAsync("/api/sessions", new StartSessionRequest(repositoryId), Cancellation);
        response.EnsureSuccessStatusCode();
        return await ReadAsync<SessionResponse>(response);
    }

    public async Task<SessionResponse> StartSessionAsync(Guid repositoryId) =>
        await WaitUntilStartedAsync((await RequestSessionAsync(repositoryId)).Id);

    public async Task<SessionResponse> GetSessionAsync(Guid id) =>
        await ReadAsync<SessionResponse>(await http.GetAsync($"/api/sessions/{id}", Cancellation));

    public async Task<SessionResponse> WaitUntilStartedAsync(Guid id)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        timeout.CancelAfter(StartTimeout);
        while (true)
        {
            var session = await GetSessionAsync(id);
            if (session.State != SessionState.Starting)
            {
                return session;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(25), timeout.Token);
        }
    }

    public async Task<SessionResponse> PostSessionAsync(Guid id, string action)
    {
        var response = await http.PostAsync($"/api/sessions/{id}/{action}", content: null, Cancellation);
        response.EnsureSuccessStatusCode();
        return await ReadAsync<SessionResponse>(response);
    }

    public static async Task<T> ReadAsync<T>(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<T>(Json, Cancellation)
        ?? throw new InvalidOperationException("The response had no body.");
}

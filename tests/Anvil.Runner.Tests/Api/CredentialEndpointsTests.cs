using System.Net;
using System.Net.Http.Json;
using Anvil.Runner.Api;
using Anvil.Runner.Credentials;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Anvil.Runner.Tests.Api;

public sealed class CredentialEndpointsTests(RunnerApiFactory factory) : IClassFixture<RunnerApiFactory>
{
    private static readonly CancellationToken Cancellation = TestContext.Current.CancellationToken;

    private HttpClient Client(ICredentialStore? store = null)
    {
        var client = store is null
            ? factory.CreateClient()
            : factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
                services.Replace(ServiceDescriptor.Singleton(store)))).CreateClient();
        client.DefaultRequestHeaders.Add(ApiKeyEndpointFilter.HeaderName, RunnerApiFactory.ApiKey);
        return client;
    }

    [Fact]
    public async Task Credentials_RejectRequestsWithoutApiKey()
    {
        var response = await factory.CreateClient().GetAsync("/credentials", Cancellation);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Credentials_FromTheEnvironment_AreNotEditable()
    {
        var client = Client();

        var status = await client.GetFromJsonAsync<CredentialStatus>("/credentials", Cancellation);
        var response = await client.PutAsJsonAsync("/credentials/GitHub", new CredentialValue("token"), Cancellation);

        Assert.False(status?.IsEditable);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Set_StoresTheTrimmedTokenAndNeverReturnsIt()
    {
        var store = new MemoryCredentialStore();
        var client = Client(store);

        var response = await client.PutAsJsonAsync("/credentials/ClaudeCode", new CredentialValue("  secret-token \n"), Cancellation);
        var body = await client.GetStringAsync("/credentials", Cancellation);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("secret-token", store.Values[CredentialKind.ClaudeCode]);
        Assert.DoesNotContain("secret-token", body);
        Assert.Contains("\"hasClaudeCode\":true", body);
    }

    [Theory]
    [InlineData("/credentials/GitHub", "")]
    [InlineData("/credentials/Nope", "token")]
    public async Task Set_RejectsAnEmptyTokenOrUnknownKind(string path, string value)
    {
        var response = await Client(new MemoryCredentialStore()).PutAsJsonAsync(path, new CredentialValue(value), Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private sealed class MemoryCredentialStore : ICredentialStore
    {
        public Dictionary<CredentialKind, string> Values { get; } = [];

        public Task<string?> GetAsync(CredentialKind kind, CancellationToken cancellationToken) =>
            Task.FromResult(Values.GetValueOrDefault(kind));

        public Task<CredentialStatus> GetStatusAsync(CancellationToken cancellationToken) =>
            Task.FromResult(new CredentialStatus(true, Values.ContainsKey(CredentialKind.ClaudeCode), Values.ContainsKey(CredentialKind.GitHub)));

        public Task SetAsync(CredentialKind kind, string value, CancellationToken cancellationToken)
        {
            Values[kind] = value;
            return Task.CompletedTask;
        }
    }
}

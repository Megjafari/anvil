using System.Net;
using System.Net.Http.Json;
using Anvil.Api.Credentials;
using Anvil.Api.Runner;
using Anvil.Api.Tests.Infrastructure;

namespace Anvil.Api.Tests.Credentials;

public sealed class CredentialEndpointsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private readonly ApiClient _api = new(factory.CreateClient());

    [Fact]
    public async Task Set_PassesTheTrimmedTokenOnAndTheStatusNeverHoldsIt()
    {
        factory.Runner.CredentialsEditable = true;

        var response = await _api.Http.PutAsJsonAsync("/api/credentials/GitHub", new CredentialRequest(" ghp_token \n"), Cancellation);
        var body = await _api.Http.GetStringAsync("/api/credentials", Cancellation);
        var status = await _api.Http.GetFromJsonAsync<RunnerCredentials>("/api/credentials", Cancellation);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("ghp_token", factory.Runner.Credentials[CredentialKind.GitHub]);
        Assert.True(status?.HasGitHub);
        Assert.DoesNotContain("ghp_token", body);
    }

    [Theory]
    [InlineData("")]
    [InlineData("two words")]
    [InlineData("line\nbreak")]
    public async Task Set_RejectsWhatCannotBeAToken(string value)
    {
        var response = await _api.Http.PutAsJsonAsync("/api/credentials/ClaudeCode", new CredentialRequest(value), Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Set_SaysWhenTheRunnerReadsItsTokensFromItsEnvironment()
    {
        factory.Runner.CredentialsEditable = false;
        try
        {
            var response = await _api.Http.PutAsJsonAsync("/api/credentials/ClaudeCode", new CredentialRequest("token"), Cancellation);

            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        }
        finally
        {
            factory.Runner.CredentialsEditable = true;
        }
    }
}

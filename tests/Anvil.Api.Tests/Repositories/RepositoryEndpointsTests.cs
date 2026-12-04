using System.Net;
using System.Net.Http.Json;
using Anvil.Api.Repositories;
using Anvil.Api.Tests.Infrastructure;

namespace Anvil.Api.Tests.Repositories;

public sealed class RepositoryEndpointsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private readonly ApiClient _api = new(factory.CreateClient());

    [Fact]
    public async Task Register_StoresRepositoryAndListsIt()
    {
        var registered = await _api.RegisterRepositoryAsync("anvil-register");

        var listed = await _api.Http.GetFromJsonAsync<List<RepositoryResponse>>("/api/repositories", Cancellation);

        Assert.Equal("anvil-register", registered.Name);
        Assert.Contains(listed ?? [], repository => repository.Id == registered.Id);
    }

    [Fact]
    public async Task Register_RejectsDuplicateNames()
    {
        await _api.RegisterRepositoryAsync("anvil-duplicate");

        var response = await _api.Http.PostAsJsonAsync(
            "/api/repositories",
            new RepositoryDefinition("anvil-duplicate", "https://github.com/Megjafari/anvil.git"),
            Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Register_RejectsCloneUrlWithCredentials()
    {
        var response = await _api.Http.PostAsJsonAsync(
            "/api/repositories",
            new RepositoryDefinition("anvil-credentials", "https://token@github.com/Megjafari/anvil.git"),
            Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Remove_IsRefusedWhileSessionsExist()
    {
        var repository = await _api.RegisterRepositoryAsync();
        await _api.StartSessionAsync(repository.Id);

        var response = await _api.Http.DeleteAsync($"/api/repositories/{repository.Id}", Cancellation);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Remove_DeletesRepositoryWithoutSessions()
    {
        var repository = await _api.RegisterRepositoryAsync();

        var removed = await _api.Http.DeleteAsync($"/api/repositories/{repository.Id}", Cancellation);
        var removedAgain = await _api.Http.DeleteAsync($"/api/repositories/{repository.Id}", Cancellation);

        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, removedAgain.StatusCode);
    }
}

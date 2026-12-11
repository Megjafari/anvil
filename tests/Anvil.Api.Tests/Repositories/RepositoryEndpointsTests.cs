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

        var listed = await _api.Http.GetFromJsonAsync<List<RepositoryResponse>>("/api/repositories", ApiClient.Json, Cancellation);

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
    public async Task Update_RenamesAndChangesTheToolchainButKeepsNamesUnique()
    {
        var repository = await _api.RegisterRepositoryAsync("anvil-old-name");
        await _api.RegisterRepositoryAsync("anvil-taken");
        var path = $"/api/repositories/{repository.Id}";

        var renamed = await _api.Http.PatchAsJsonAsync(path, new { name = "  anvil-new-name  " }, Cancellation);
        var toolchain = await _api.Http.PatchAsJsonAsync(path, new { toolchain = "Full" }, Cancellation);
        var taken = await _api.Http.PatchAsJsonAsync(path, new { name = "anvil-taken" }, Cancellation);
        var empty = await _api.Http.PatchAsJsonAsync(path, new { name = " " }, Cancellation);
        var missing = await _api.Http.PatchAsJsonAsync($"/api/repositories/{Guid.NewGuid()}", new { name = "x" }, Cancellation);
        var listed = await _api.Http.GetFromJsonAsync<List<RepositoryResponse>>("/api/repositories", ApiClient.Json, Cancellation);

        Assert.Equal("anvil-new-name", (await ApiClient.ReadAsync<RepositoryResponse>(renamed)).Name);
        Assert.Equal(Toolchain.Full, (await ApiClient.ReadAsync<RepositoryResponse>(toolchain)).Toolchain);
        Assert.Equal(HttpStatusCode.BadRequest, taken.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Contains(listed ?? [], listed => listed.Id == repository.Id && listed.Name == "anvil-new-name" && listed.Toolchain == Toolchain.Full);
    }

    [Fact]
    public async Task Sessions_StartWithTheRepositorysToolchain()
    {
        var repository = await _api.RegisterRepositoryAsync("anvil-toolchain");
        await _api.Http.PatchAsJsonAsync($"/api/repositories/{repository.Id}", new { toolchain = "DotNet" }, Cancellation);

        var session = await _api.StartSessionAsync(repository.Id);

        Assert.Equal(Toolchain.DotNet, factory.Runner.Toolchains[session.Id]);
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

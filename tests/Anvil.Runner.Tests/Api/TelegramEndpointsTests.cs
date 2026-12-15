using System.Net;
using System.Net.Http.Json;
using Anvil.Runner.Api;
using Anvil.Runner.Telegram;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Anvil.Runner.Tests.Api;

public sealed class TelegramEndpointsTests(RunnerApiFactory factory) : IClassFixture<RunnerApiFactory>
{
    private static readonly CancellationToken Cancellation = TestContext.Current.CancellationToken;

    private HttpClient Client(ITelegramStore? store = null)
    {
        var client = store is null
            ? factory.CreateClient()
            : factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
                services.Replace(ServiceDescriptor.Singleton(store)))).CreateClient();
        client.DefaultRequestHeaders.Add(ApiKeyEndpointFilter.HeaderName, RunnerApiFactory.ApiKey);
        return client;
    }

    [Fact]
    public async Task Telegram_RejectsRequestsWithoutApiKey()
    {
        var response = await factory.CreateClient().GetAsync("/telegram", Cancellation);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Telegram_OnDocker_KeepsNothing()
    {
        var client = Client();

        var settings = await client.GetFromJsonAsync<TelegramSettings>("/telegram", Cancellation);
        var response = await client.PutAsJsonAsync("/telegram", new TelegramSettingsRequest("123:abc", 42), Cancellation);

        Assert.Equal(new TelegramSettings(false, null, null), settings);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Telegram_KeepsTheTrimmedTokenAndTheUserId()
    {
        var store = new MemoryTelegramStore();
        var client = Client(store);

        var response = await client.PutAsJsonAsync("/telegram", new TelegramSettingsRequest(" 123:abc\n", 42), Cancellation);
        var settings = await client.GetFromJsonAsync<TelegramSettings>("/telegram", Cancellation);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(new TelegramSettings(true, "123:abc", 42), settings);
    }

    [Theory]
    [InlineData("", 42L)]
    [InlineData("123:abc", 0L)]
    [InlineData("123:abc", null)]
    public async Task Telegram_NeedsBothTheTokenAndTheUserId(string token, long? userId)
    {
        var response = await Client(new MemoryTelegramStore()).PutAsJsonAsync("/telegram", new TelegramSettingsRequest(token, userId), Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private sealed class MemoryTelegramStore : ITelegramStore
    {
        private TelegramSetup? _setup;

        public bool IsEditable => true;

        public Task<TelegramSetup?> GetAsync(CancellationToken cancellationToken) => Task.FromResult(_setup);

        public Task SetAsync(TelegramSetup setup, CancellationToken cancellationToken)
        {
            _setup = setup;
            return Task.CompletedTask;
        }
    }
}

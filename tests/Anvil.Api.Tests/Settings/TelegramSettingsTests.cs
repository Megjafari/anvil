using System.Net;
using System.Net.Http.Json;
using Anvil.Api.Runner;
using Anvil.Api.Settings;
using Anvil.Api.Tests.Infrastructure;

namespace Anvil.Api.Tests.Settings;

public sealed class TelegramSettingsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private readonly ApiClient _api = new(factory.CreateClient());

    [Fact]
    public async Task Telegram_IsKeptByTheRunnerAndTheTokenNeverComesBack()
    {
        var saved = await _api.Http.PutAsJsonAsync("/api/settings/telegram", new TelegramSettingsRequest(" 123456:ABC-xyz ", 42), Cancellation);
        var body = await _api.Http.GetStringAsync("/api/settings/telegram", Cancellation);
        var settings = await _api.Http.GetFromJsonAsync<TelegramSettingsResponse>("/api/settings/telegram", Cancellation);

        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Equal(new RunnerTelegram(true, "123456:ABC-xyz", 42), factory.Runner.Telegram);
        Assert.Equal(new TelegramSettingsResponse(true, true, 42), settings);
        Assert.DoesNotContain("ABC-xyz", body);

        // An empty token keeps the one that is set.
        await _api.Http.PutAsJsonAsync("/api/settings/telegram", new TelegramSettingsRequest(null, 43), Cancellation);
        Assert.Equal(new RunnerTelegram(true, "123456:ABC-xyz", 43), factory.Runner.Telegram);
    }

    [Theory]
    [InlineData("not a token", 42L)]
    [InlineData("123456:ABC", 0L)]
    public async Task Telegram_RefusesWhatCannotWork(string token, long userId)
    {
        var response = await _api.Http.PutAsJsonAsync("/api/settings/telegram", new TelegramSettingsRequest(token, userId), Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}

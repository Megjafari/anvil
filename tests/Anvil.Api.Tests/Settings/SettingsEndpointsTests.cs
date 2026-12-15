using System.Net;
using System.Net.Http.Json;
using Anvil.Api.Settings;
using Anvil.Api.Tests.Infrastructure;

namespace Anvil.Api.Tests.Settings;

public sealed class SettingsEndpointsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private readonly ApiClient _api = new(factory.CreateClient());

    [Fact]
    public async Task Notifications_AreSavedAndReadBack()
    {
        var chosen = new NotificationSettings(NeedsYou: true, Done: false, Failed: true, DelayMinutes: 10);

        var saved = await _api.Http.PutAsJsonAsync("/api/settings/notifications", chosen, Cancellation);
        var read = await _api.Http.GetFromJsonAsync<NotificationSettings>("/api/settings/notifications", Cancellation);

        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Equal(chosen, read);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(NotificationSettings.DelayMaxMinutes + 1)]
    public async Task Notifications_RefuseAWaitOutOfRange(int minutes)
    {
        var response = await _api.Http.PutAsJsonAsync("/api/settings/notifications", new NotificationSettings(true, true, true, minutes), Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Test_SaysWhenTelegramIsNotSetUp()
    {
        var response = await _api.Http.PostAsync("/api/settings/notifications/test", null, Cancellation);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }
}

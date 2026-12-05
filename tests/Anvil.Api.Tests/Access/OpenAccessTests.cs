using System.Net.Http.Json;
using Anvil.Api.Access;
using Anvil.Api.Tests.Infrastructure;

namespace Anvil.Api.Tests.Access;

public sealed class OpenAccessTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Me_HasNoLoginWithoutTailscale()
    {
        var me = await factory.CreateClient().GetFromJsonAsync<CurrentUserResponse>("/api/me", Cancellation);

        Assert.Null(me?.Login);
    }

    [Fact]
    public async Task Me_ShowsTheTailscaleLoginWhenThereIsOne()
    {
        var http = factory.CreateClient();
        http.DefaultRequestHeaders.Add(TailscaleAuthentication.LoginHeader, "meg@example.com");

        var me = await http.GetFromJsonAsync<CurrentUserResponse>("/api/me", Cancellation);

        Assert.Equal("meg@example.com", me?.Login);
    }
}

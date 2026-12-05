using Microsoft.AspNetCore.Hosting;

namespace Anvil.Api.Tests.Infrastructure;

public sealed class RestrictedApiFactory : ApiFactory
{
    public const string Owner = "meg@example.com";

    protected override void ConfigureAnvil(IWebHostBuilder builder) =>
        builder.UseSetting("Access:AllowedUsers", $"{Owner}, second@example.com");
}

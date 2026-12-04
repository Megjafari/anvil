using Anvil.Runner.Sessions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Anvil.Runner.Tests.Api;

public sealed class RunnerApiFactory : WebApplicationFactory<Program>
{
    public const string ApiKey = "test-api-key-that-is-long-enough-for-validation";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Runner:ApiKey", ApiKey);
        builder.UseSetting("SessionContainers:Image", "anvil-agent:test");
        builder.ConfigureServices(services =>
            services.Replace(ServiceDescriptor.Singleton<ISessionRuntime, InMemorySessionRuntime>()));
    }
}

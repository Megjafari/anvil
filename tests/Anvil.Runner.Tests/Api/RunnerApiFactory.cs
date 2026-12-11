using Anvil.Runner.GitHub;
using Anvil.Runner.Ports;
using Anvil.Runner.Sessions;
using Anvil.Runner.Terminal;
using Anvil.Runner.Tests.Ports;
using Anvil.Runner.Tests.Terminal;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Anvil.Runner.Tests.Api;

public sealed class RunnerApiFactory : WebApplicationFactory<Program>
{
    public const string ApiKey = "test-api-key-that-is-long-enough-for-validation";

    internal EchoTerminalAttacher Terminals { get; } = new();

    internal FakeGitHubRepositorySource GitHub { get; } = new();

    internal EchoPorts Ports { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Runner:ApiKey", ApiKey);
        builder.UseSetting("SessionContainers:Image", "anvil-agent:test");
        builder.UseSetting("SessionContainers:ToolchainImages:DotNet", "anvil-agent-dotnet:test");
        builder.ConfigureServices(services =>
        {
            services.Replace(ServiceDescriptor.Singleton<ISessionRuntime, InMemorySessionRuntime>());
            services.Replace(ServiceDescriptor.Singleton<ITerminalAttacher>(Terminals));
            services.Replace(ServiceDescriptor.Singleton<IGitHubRepositorySource>(GitHub));
            services.Replace(ServiceDescriptor.Singleton<ISessionPorts>(Ports));
        });
    }
}

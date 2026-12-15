using Anvil.Runner.Credentials;
using Anvil.Runner.Ports;
using Anvil.Runner.Sessions;
using Anvil.Runner.Telegram;
using Anvil.Runner.Terminal;
using Docker.DotNet;

namespace Anvil.Runner.Docker;

public static class DockerSessionServices
{
    public static IServiceCollection AddDockerSessions(this IServiceCollection services)
    {
        services.AddSingleton<IDockerClient>(_ => new DockerClientBuilder().Build());
        services.AddSingleton<SessionContainerSpecification>();
        services.AddSingleton<AgentNetwork>();
        services.AddSingleton<AgentImages>();
        services.AddSingleton<WorkspaceCheckout>();
        services.AddSingleton<SessionActivityReader>();
        services.AddSingleton<ISessionRuntime, DockerSessionRuntime>();
        services.AddSingleton<ITerminalAttacher, DockerTerminalAttacher>();
        services.AddSingleton<ISessionPorts, DockerSessionPorts>();
        services.AddSingleton<ICredentialStore, OptionsCredentialStore>();
        services.AddSingleton<ITelegramStore, NoTelegramStore>();
        return services;
    }
}

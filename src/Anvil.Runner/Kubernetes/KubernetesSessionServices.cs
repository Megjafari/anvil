using Anvil.Runner.Credentials;
using Anvil.Runner.Ports;
using Anvil.Runner.Sessions;
using Anvil.Runner.Telegram;
using Anvil.Runner.Terminal;
using k8s;

namespace Anvil.Runner.Kubernetes;

public static class KubernetesSessionServices
{
    public static IServiceCollection AddKubernetesSessions(this IServiceCollection services)
    {
        services.AddOptions<KubernetesSessionOptions>()
            .BindConfiguration(KubernetesSessionOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddSingleton<IKubernetes>(_ => new k8s.Kubernetes(KubernetesClientConfiguration.BuildDefaultConfig()));
        services.AddSingleton<SessionPodSpecification>();
        services.AddSingleton<SessionPods>();
        services.AddSingleton<PodCommand>();
        services.AddSingleton<PodCheckout>();
        services.AddSingleton<PodActivityReader>();
        services.AddSingleton<ISessionRuntime, KubernetesSessionRuntime>();
        services.AddSingleton<ITerminalAttacher, KubernetesTerminalAttacher>();
        services.AddSingleton<ISessionPorts, KubernetesSessionPorts>();
        services.AddSingleton<ICredentialStore, KubernetesCredentialStore>();
        services.AddSingleton<ITelegramStore, KubernetesTelegramStore>();
        return services;
    }
}

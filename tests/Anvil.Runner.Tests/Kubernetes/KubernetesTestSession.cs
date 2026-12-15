using Anvil.Runner.Docker;
using Anvil.Runner.Kubernetes;
using Anvil.Runner.Sessions;
using k8s;
using k8s.Models;
using Microsoft.Extensions.Logging.Abstractions;

namespace Anvil.Runner.Tests.Kubernetes;

internal sealed class KubernetesTestSession : IAsyncDisposable
{
    private const string EnabledVariable = "ANVIL_KUBERNETES_TESTS";
    private const string ContextVariable = "ANVIL_KUBERNETES_CONTEXT";
    private const string ImageVariable = "ANVIL_AGENT_IMAGE";
    private const string MirrorClaim = "anvil-mirrors";
    private const int MaximumOutput = 64 * 1024;

    private readonly PodCommand _command;
    private readonly PodCheckout _checkout;

    private KubernetesTestSession(string context)
    {
        Client = new k8s.Kubernetes(KubernetesClientConfiguration.BuildConfigFromConfigFile(Environment.GetEnvironmentVariable("KUBECONFIG"), currentContext: context));
        Namespace = $"anvil-test-{Id}";
        Specification = new SessionPodSpecification(
            Microsoft.Extensions.Options.Options.Create(new SessionContainerOptions
            {
                Image = Image,
                Network = "unused",
                MirrorVolume = "unused",
                MemoryBytes = 1024L * 1024 * 1024,
                Cpus = 1,
                PidsLimit = 256,
                TmpSizeBytes = 64L * 1024 * 1024,
                GitName = "Anvil Test",
                GitEmail = "test@example.com",
            }),
            Microsoft.Extensions.Options.Options.Create(new KubernetesSessionOptions
            {
                Namespace = Namespace,
                MirrorClaim = MirrorClaim,
                HomeStorageBytes = 1024L * 1024 * 1024,
                WorkspaceStorageBytes = 1024L * 1024 * 1024,
            }));
        Pods = new SessionPods(Client, Specification);
        _command = new PodCommand(Client, Specification);
        _checkout = new PodCheckout(Pods, Specification, NullLogger<PodCheckout>.Instance);
        Runtime = new KubernetesSessionRuntime(
            Client,
            Specification,
            Pods,
            _checkout,
            new PodActivityReader(_command, NullLogger<PodActivityReader>.Instance),
            _command);
        Terminals = new KubernetesTerminalAttacher(Client, Specification, Pods, _command, NullLogger<KubernetesTerminalAttacher>.Instance);
        Ports = new KubernetesSessionPorts(Client, Specification, Pods);
    }

    public SessionId Id { get; } = SessionId.From(Guid.NewGuid());

    public string Image { get; } = Environment.GetEnvironmentVariable(ImageVariable) ?? "anvil-agent:dev";

    public string Namespace { get; }

    public IKubernetes Client { get; }

    public SessionPodSpecification Specification { get; }

    public SessionPods Pods { get; }

    public KubernetesSessionRuntime Runtime { get; }

    public KubernetesTerminalAttacher Terminals { get; }

    public KubernetesSessionPorts Ports { get; }

    public static RepositoryUrl PublicRepository { get; } = Repository("https://github.com/octocat/Hello-World.git");

    public static RepositoryUrl Repository(string text) =>
        RepositoryUrl.TryParse(text, out var url) ? url : throw new ArgumentException(text, nameof(text));

    public static async Task<KubernetesTestSession> CreateOrSkipAsync()
    {
        Assert.SkipUnless(
            Environment.GetEnvironmentVariable(EnabledVariable) == "1",
            $"Set {EnabledVariable}=1 and {ContextVariable} to run tests against a Kubernetes cluster.");
        var context = Environment.GetEnvironmentVariable(ContextVariable);
        if (string.IsNullOrWhiteSpace(context))
        {
            throw new InvalidOperationException($"Set {ContextVariable} to the kubeconfig context of a cluster meant for tests.");
        }

        var session = new KubernetesTestSession(context);
        await session.CreateNamespaceAsync();
        return session;
    }

    public Task<Session> StartAsync() => Runtime.StartAsync(Id, PublicRepository, Image, SessionLimits.Default, TestContext.Current.CancellationToken);

    public async Task<string> ExecuteAsync(params string[] command) =>
        await _command.ReadOutputAsync(
            SessionNaming.SessionName(Id),
            command,
            MaximumOutput,
            TestContext.Current.CancellationToken)
        ?? throw new InvalidOperationException("The command wrote too much output.");

    public async Task<int> ClaimCountAsync()
    {
        var claims = await Client.CoreV1.ListNamespacedPersistentVolumeClaimAsync(
            Namespace,
            labelSelector: $"{SessionNaming.SessionLabel}={Id}",
            cancellationToken: TestContext.Current.CancellationToken);
        return claims.Items.Count(claim => claim.Metadata.DeletionTimestamp is null);
    }

    public async Task<bool> CheckoutPodExistsAsync() =>
        await Pods.FindAsync(SessionNaming.CheckoutName(Id), TestContext.Current.CancellationToken) is not null;

    public async ValueTask DisposeAsync()
    {
        _checkout.Dispose();
        await Client.CoreV1.DeleteNamespaceAsync(Namespace, cancellationToken: CancellationToken.None);
        Client.Dispose();
    }

    private async Task CreateNamespaceAsync()
    {
        var cancellation = TestContext.Current.CancellationToken;
        await Client.CoreV1.CreateNamespaceAsync(
            new V1Namespace
            {
                Metadata = new V1ObjectMeta
                {
                    Name = Namespace,
                    Labels = new Dictionary<string, string> { ["pod-security.kubernetes.io/enforce"] = "restricted" },
                },
            },
            cancellationToken: cancellation);
        await Client.CoreV1.CreateNamespacedPersistentVolumeClaimAsync(
            new V1PersistentVolumeClaim
            {
                Metadata = new V1ObjectMeta { Name = MirrorClaim },
                Spec = new V1PersistentVolumeClaimSpec
                {
                    AccessModes = ["ReadWriteOnce"],
                    Resources = new V1VolumeResourceRequirements
                    {
                        Requests = new Dictionary<string, ResourceQuantity> { ["storage"] = new("1Gi") },
                    },
                },
            },
            Namespace,
            cancellationToken: cancellation);
    }
}

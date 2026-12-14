using System.Globalization;
using Anvil.Runner.Docker;
using Anvil.Runner.Sessions;
using k8s.Models;
using Microsoft.Extensions.Options;

namespace Anvil.Runner.Kubernetes;

public sealed class SessionPodSpecification(
    IOptions<SessionContainerOptions> containerOptions,
    IOptions<KubernetesSessionOptions> kubernetesOptions)
{
    public const string ContainerName = "agent";

    private const long AgentUserId = 1000;
    private const string HomeVolume = "home";
    private const string WorkspaceVolume = "workspace";
    private const string MirrorsVolume = "mirrors";
    private const string TmpVolume = "tmp";
    private const string ClaudeCodeTokenKey = "CLAUDE_CODE_OAUTH_TOKEN";
    private const string GitHubTokenKey = "GITHUB_TOKEN";

    private readonly SessionContainerOptions _container = containerOptions.Value;
    private readonly KubernetesSessionOptions _kubernetes = kubernetesOptions.Value;

    public string Namespace => _kubernetes.Namespace;

    public V1Pod DescribeSession(SessionId id, string? image = null) => new()
    {
        Metadata = new V1ObjectMeta { Name = SessionNaming.SessionName(id), Labels = SessionNaming.Labels(id) },
        Spec = IsolatedPodSpec(
            "OnFailure",
            new V1Container
            {
                Name = ContainerName,
                Image = image ?? _container.Image,
                Env = SessionEnvironment(),
                VolumeMounts =
                [
                    new V1VolumeMount { Name = HomeVolume, MountPath = "/home/agent" },
                    new V1VolumeMount { Name = WorkspaceVolume, MountPath = "/workspace" },
                    new V1VolumeMount { Name = TmpVolume, MountPath = "/tmp" },
                ],
            },
            [
                ClaimVolume(HomeVolume, SessionNaming.HomeVolumeName(id)),
                ClaimVolume(WorkspaceVolume, SessionNaming.WorkspaceVolumeName(id)),
            ]),
    };

    public V1Pod DescribeCheckout(SessionId id, RepositoryUrl repository) => new()
    {
        Metadata = new V1ObjectMeta { Name = SessionNaming.CheckoutName(id), Labels = SessionNaming.CheckoutLabels(id) },
        Spec = IsolatedPodSpec(
            "Never",
            new V1Container
            {
                Name = ContainerName,
                Image = _container.Image,
                Command = ["tini", "--", "anvil-checkout"],
                Args = [repository.ToString(), repository.MirrorName, SessionNaming.BranchName(id)],
                Env = [new V1EnvVar { Name = "HOME", Value = "/tmp" }, .. CredentialVariables(GitHubTokenKey)],
                VolumeMounts =
                [
                    new V1VolumeMount { Name = MirrorsVolume, MountPath = "/mirrors" },
                    new V1VolumeMount { Name = WorkspaceVolume, MountPath = "/workspace" },
                    new V1VolumeMount { Name = TmpVolume, MountPath = "/tmp" },
                ],
            },
            [
                ClaimVolume(MirrorsVolume, _kubernetes.MirrorClaim),
                ClaimVolume(WorkspaceVolume, SessionNaming.WorkspaceVolumeName(id)),
            ]),
    };

    public IReadOnlyList<V1PersistentVolumeClaim> DescribeClaims(SessionId id) =>
    [
        Claim(id, SessionNaming.HomeVolumeName(id), _kubernetes.HomeStorageBytes),
        Claim(id, SessionNaming.WorkspaceVolumeName(id), _kubernetes.WorkspaceStorageBytes),
    ];

    private V1PodSpec IsolatedPodSpec(string restartPolicy, V1Container container, IList<V1Volume> volumes)
    {
        container.Resources = Resources();
        container.SecurityContext = new V1SecurityContext
        {
            AllowPrivilegeEscalation = false,
            ReadOnlyRootFilesystem = true,
            Capabilities = new V1Capabilities { Drop = ["ALL"] },
        };
        container.TerminationMessagePolicy = "FallbackToLogsOnError";

        return new V1PodSpec
        {
            RestartPolicy = restartPolicy,
            AutomountServiceAccountToken = false,
            EnableServiceLinks = false,
            SecurityContext = new V1PodSecurityContext
            {
                RunAsNonRoot = true,
                RunAsUser = AgentUserId,
                RunAsGroup = AgentUserId,
                FsGroup = AgentUserId,
                FsGroupChangePolicy = "OnRootMismatch",
                SeccompProfile = new V1SeccompProfile { Type = "RuntimeDefault" },
            },
            Containers = [container],
            Volumes =
            [
                .. volumes,
                new V1Volume
                {
                    Name = TmpVolume,
                    EmptyDir = new V1EmptyDirVolumeSource { Medium = "Memory", SizeLimit = Bytes(_container.TmpSizeBytes) },
                },
            ],
        };
    }

    private V1ResourceRequirements Resources()
    {
        var memory = Bytes(_container.MemoryBytes);
        return new V1ResourceRequirements
        {
            Requests = new Dictionary<string, ResourceQuantity>
            {
                ["cpu"] = Cpu(Math.Min(_kubernetes.CpuRequest, _container.Cpus)),
                ["memory"] = memory,
            },
            Limits = new Dictionary<string, ResourceQuantity> { ["cpu"] = Cpu(_container.Cpus), ["memory"] = memory },
        };
    }

    private List<V1EnvVar> SessionEnvironment() =>
    [
        .. CredentialVariables(ClaudeCodeTokenKey, GitHubTokenKey),
        .. GitIdentityVariables(),
    ];

    private IEnumerable<V1EnvVar> CredentialVariables(params string[] keys) =>
        string.IsNullOrWhiteSpace(_kubernetes.CredentialsSecret)
            ? []
            : keys.Select(key => new V1EnvVar
            {
                Name = key,
                ValueFrom = new V1EnvVarSource
                {
                    SecretKeyRef = new V1SecretKeySelector { Name = _kubernetes.CredentialsSecret, Key = key, Optional = true },
                },
            });

    private IEnumerable<V1EnvVar> GitIdentityVariables() =>
        _container.HasGitIdentity
            ?
            [
                new V1EnvVar { Name = "GIT_AUTHOR_NAME", Value = _container.GitName },
                new V1EnvVar { Name = "GIT_AUTHOR_EMAIL", Value = _container.GitEmail },
                new V1EnvVar { Name = "GIT_COMMITTER_NAME", Value = _container.GitName },
                new V1EnvVar { Name = "GIT_COMMITTER_EMAIL", Value = _container.GitEmail },
            ]
            : [];

    private V1PersistentVolumeClaim Claim(SessionId id, string name, long bytes) => new()
    {
        Metadata = new V1ObjectMeta { Name = name, Labels = SessionNaming.Labels(id) },
        Spec = new V1PersistentVolumeClaimSpec
        {
            AccessModes = ["ReadWriteOnce"],
            StorageClassName = string.IsNullOrWhiteSpace(_kubernetes.StorageClass) ? null : _kubernetes.StorageClass,
            Resources = new V1VolumeResourceRequirements { Requests = new Dictionary<string, ResourceQuantity> { ["storage"] = Bytes(bytes) } },
        },
    };

    private static V1Volume ClaimVolume(string name, string claimName) => new()
    {
        Name = name,
        PersistentVolumeClaim = new V1PersistentVolumeClaimVolumeSource { ClaimName = claimName },
    };

    private static ResourceQuantity Cpu(double cpus) =>
        new(string.Create(CultureInfo.InvariantCulture, $"{(long)(cpus * 1000)}m"));

    private static ResourceQuantity Bytes(long bytes) => new(bytes.ToString(CultureInfo.InvariantCulture));
}

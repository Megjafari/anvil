using Anvil.Runner.Sessions;
using Docker.DotNet.Models;
using Microsoft.Extensions.Options;

namespace Anvil.Runner.Docker;

public sealed class SessionContainerSpecification(IOptions<SessionContainerOptions> options)
{
    private const long NanoCpusPerCpu = 1_000_000_000;
    private const string MirrorsPath = "/mirrors";
    private const string WorkspacePath = "/workspace";
    private const long RestartAttempts = 5;

    private readonly SessionContainerOptions _options = options.Value;

    public CreateContainerParameters Describe(SessionId id) => new()
    {
        Name = SessionResources.ContainerName(id),
        Image = _options.Image,
        Labels = SessionResources.Labels(id),
        Env = SessionEnvironment(),
        HostConfig = WithRestartAfterFailure(IsolatedHostConfig(
        [
            VolumeMount(SessionResources.HomeVolumeName(id), "/home/agent", SessionResources.Labels(id)),
            VolumeMount(SessionResources.WorkspaceVolumeName(id), WorkspacePath, SessionResources.Labels(id)),
        ])),
    };

    public CreateContainerParameters DescribeCheckout(SessionId id, RepositoryUrl repository) => new()
    {
        Name = SessionResources.CheckoutContainerName(id),
        Image = _options.Image,
        Labels = SessionResources.CheckoutLabels(id),
        Entrypoint = ["tini", "--", "anvil-checkout"],
        Cmd = [repository.ToString(), repository.MirrorName, SessionResources.BranchName(id)],
        Env = ["HOME=/tmp", .. GitHubTokenVariable()],
        HostConfig = IsolatedHostConfig(
        [
            VolumeMount(_options.MirrorVolume, MirrorsPath, SessionResources.MirrorLabels()),
            VolumeMount(SessionResources.WorkspaceVolumeName(id), WorkspacePath, SessionResources.Labels(id)),
        ]),
    };

    private static HostConfig WithRestartAfterFailure(HostConfig host)
    {
        host.RestartPolicy = new RestartPolicy
        {
            Name = RestartPolicyKind.OnFailure,
            MaximumRetryCount = RestartAttempts,
        };
        return host;
    }

    private HostConfig IsolatedHostConfig(IList<Mount> mounts) => new()
    {
        ReadonlyRootfs = true,
        CapDrop = ["ALL"],
        SecurityOpt = ["no-new-privileges"],
        Memory = _options.MemoryBytes,
        NanoCPUs = (long)(_options.Cpus * NanoCpusPerCpu),
        PidsLimit = _options.PidsLimit,
        Tmpfs = new Dictionary<string, string> { ["/tmp"] = $"exec,size={_options.TmpSizeBytes}" },
        Mounts = mounts,
        NetworkMode = _options.Network,
    };

    private List<string> SessionEnvironment() =>
    [
        .. OptionalVariable("CLAUDE_CODE_OAUTH_TOKEN", _options.ClaudeCodeToken),
        .. GitHubTokenVariable(),
        .. GitIdentityVariables(),
    ];

    private IEnumerable<string> GitIdentityVariables() =>
        _options.HasGitIdentity
            ?
            [
                $"GIT_AUTHOR_NAME={_options.GitName}",
                $"GIT_AUTHOR_EMAIL={_options.GitEmail}",
                $"GIT_COMMITTER_NAME={_options.GitName}",
                $"GIT_COMMITTER_EMAIL={_options.GitEmail}",
            ]
            : [];

    private IEnumerable<string> GitHubTokenVariable() => OptionalVariable("GITHUB_TOKEN", _options.GitHubToken);

    private static IEnumerable<string> OptionalVariable(string name, string? value) =>
        string.IsNullOrWhiteSpace(value) ? [] : [$"{name}={value}"];

    private static Mount VolumeMount(string volumeName, string target, IDictionary<string, string> labels) => new()
    {
        Type = "volume",
        Source = volumeName,
        Target = target,
        VolumeOptions = new VolumeOptions { Labels = labels },
    };
}

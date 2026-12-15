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

    // Docker has no disk limit for a session; only CPU and memory of the limits apply here.
    public CreateContainerParameters Describe(SessionId id, string? image = null, SessionLimits? limits = null) => new()
    {
        Name = SessionNaming.SessionName(id),
        Image = image ?? _options.Image,
        Labels = SessionNaming.Labels(id),
        Env = SessionEnvironment(),
        HostConfig = WithRestartAfterFailure(IsolatedHostConfig(
            limits ?? SessionLimits.Default,
        [
            VolumeMount(SessionNaming.HomeVolumeName(id), "/home/agent", SessionNaming.Labels(id)),
            VolumeMount(SessionNaming.WorkspaceVolumeName(id), WorkspacePath, SessionNaming.Labels(id)),
        ])),
    };

    public CreateContainerParameters DescribeCheckout(SessionId id, RepositoryUrl repository) => new()
    {
        Name = SessionNaming.CheckoutName(id),
        Image = _options.Image,
        Labels = SessionNaming.CheckoutLabels(id),
        Entrypoint = ["tini", "--", "anvil-checkout"],
        Cmd = [repository.ToString(), repository.MirrorName, SessionNaming.BranchName(id)],
        Env = ["HOME=/tmp", .. GitHubTokenVariable()],
        HostConfig = IsolatedHostConfig(
            SessionLimits.Default,
        [
            VolumeMount(_options.MirrorVolume, MirrorsPath, SessionNaming.ManagedLabels()),
            VolumeMount(SessionNaming.WorkspaceVolumeName(id), WorkspacePath, SessionNaming.Labels(id)),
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

    private HostConfig IsolatedHostConfig(SessionLimits limits, IList<Mount> mounts) => new()
    {
        ReadonlyRootfs = true,
        CapDrop = ["ALL"],
        SecurityOpt = ["no-new-privileges"],
        Memory = limits.MemoryBytes ?? _options.MemoryBytes,
        NanoCPUs = (long)((limits.Cpus ?? _options.Cpus) * NanoCpusPerCpu),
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

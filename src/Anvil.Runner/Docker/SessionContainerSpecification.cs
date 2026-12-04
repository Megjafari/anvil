using Anvil.Runner.Sessions;
using Docker.DotNet.Models;
using Microsoft.Extensions.Options;

namespace Anvil.Runner.Docker;

public sealed class SessionContainerSpecification(IOptions<SessionContainerOptions> options)
{
    private const long NanoCpusPerCpu = 1_000_000_000;

    private readonly SessionContainerOptions _options = options.Value;

    public CreateContainerParameters Describe(SessionId id) => new()
    {
        Name = SessionResources.ContainerName(id),
        Image = _options.Image,
        Labels = SessionResources.Labels(id),
        Env = EnvironmentVariables(),
        HostConfig = new HostConfig
        {
            ReadonlyRootfs = true,
            CapDrop = ["ALL"],
            SecurityOpt = ["no-new-privileges"],
            Memory = _options.MemoryBytes,
            NanoCPUs = (long)(_options.Cpus * NanoCpusPerCpu),
            PidsLimit = _options.PidsLimit,
            Tmpfs = new Dictionary<string, string> { ["/tmp"] = $"exec,size={_options.TmpSizeBytes}" },
            Mounts =
            [
                VolumeMount(SessionResources.HomeVolumeName(id), "/home/agent", id),
                VolumeMount(SessionResources.WorkspaceVolumeName(id), "/workspace", id),
            ],
            NetworkMode = _options.Network,
        },
    };

    private List<string> EnvironmentVariables() =>
        string.IsNullOrWhiteSpace(_options.ClaudeCodeToken)
            ? []
            : [$"CLAUDE_CODE_OAUTH_TOKEN={_options.ClaudeCodeToken}"];

    private static Mount VolumeMount(string volumeName, string target, SessionId id) => new()
    {
        Type = "volume",
        Source = volumeName,
        Target = target,
        VolumeOptions = new VolumeOptions { Labels = SessionResources.Labels(id) },
    };
}

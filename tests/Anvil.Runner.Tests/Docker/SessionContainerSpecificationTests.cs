using Anvil.Runner.Docker;
using Anvil.Runner.Sessions;
using Docker.DotNet.Models;

namespace Anvil.Runner.Tests.Docker;

public sealed class SessionContainerSpecificationTests
{
    private static readonly SessionId Id = SessionId.From(Guid.NewGuid());

    private static SessionContainerOptions Options(string? claudeCodeToken = null) => new()
    {
        Image = "anvil-agent:test",
        Network = "anvil-agents",
        MemoryBytes = 2L * 1024 * 1024 * 1024,
        Cpus = 1.5,
        PidsLimit = 256,
        TmpSizeBytes = 64L * 1024 * 1024,
        ClaudeCodeToken = claudeCodeToken,
    };

    private static SessionContainerSpecification Specification(SessionContainerOptions options) =>
        new(Microsoft.Extensions.Options.Options.Create(options));

    private static HostConfig HostOf(SessionContainerOptions options)
    {
        var host = Specification(options).Describe(Id).HostConfig;
        Assert.NotNull(host);
        return host;
    }

    [Fact]
    public void Describe_IsolatesTheContainer()
    {
        var host = HostOf(Options());

        Assert.True(host.ReadonlyRootfs);
        Assert.Equal(["ALL"], host.CapDrop);
        Assert.Equal(["no-new-privileges"], host.SecurityOpt);
        Assert.False(host.Privileged);
        Assert.Null(host.Binds);
        Assert.Equal("anvil-agents", host.NetworkMode);
    }

    [Fact]
    public void Describe_AppliesResourceLimits()
    {
        var host = HostOf(Options());

        Assert.Equal(2L * 1024 * 1024 * 1024, host.Memory);
        Assert.Equal(1_500_000_000, host.NanoCPUs);
        Assert.Equal(256, host.PidsLimit);
        Assert.NotNull(host.Tmpfs);
        Assert.Equal($"exec,size={64L * 1024 * 1024}", host.Tmpfs["/tmp"]);
    }

    [Fact]
    public void Describe_MountsOnlyTheSessionsOwnVolumes()
    {
        var mounts = HostOf(Options()).Mounts;
        Assert.NotNull(mounts);

        Assert.All(mounts, mount => Assert.Equal("volume", mount.Type));
        Assert.Collection(
            mounts,
            home =>
            {
                Assert.Equal($"anvil-session-{Id}-home", home.Source);
                Assert.Equal("/home/agent", home.Target);
            },
            workspace =>
            {
                Assert.Equal($"anvil-session-{Id}-workspace", workspace.Source);
                Assert.Equal("/workspace", workspace.Target);
            });
        Assert.All(mounts, mount => Assert.Equal(Id.ToString(), mount.VolumeOptions?.Labels?["anvil.session"]));
    }

    [Fact]
    public void Describe_NamesAndLabelsTheContainer()
    {
        var parameters = Specification(Options()).Describe(Id);

        Assert.Equal($"anvil-session-{Id}", parameters.Name);
        Assert.Equal("anvil-agent:test", parameters.Image);
        Assert.NotNull(parameters.Labels);
        Assert.Equal("true", parameters.Labels["anvil.managed"]);
        Assert.Equal(Id.ToString(), parameters.Labels["anvil.session"]);
    }

    [Fact]
    public void Describe_PassesClaudeCodeTokenOnlyWhenConfigured()
    {
        Assert.Empty(Specification(Options()).Describe(Id).Env ?? []);
        Assert.Equal(
            ["CLAUDE_CODE_OAUTH_TOKEN=secret-token"],
            Specification(Options("secret-token")).Describe(Id).Env);
    }
}

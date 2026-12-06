using Anvil.Runner.Docker;
using Anvil.Runner.Sessions;
using Docker.DotNet.Models;

namespace Anvil.Runner.Tests.Docker;

public sealed class SessionContainerSpecificationTests
{
    private static readonly SessionId Id = SessionId.From(Guid.NewGuid());

    private static readonly RepositoryUrl Repository = ParseRepository("https://github.com/example/anvil.git");

    private static RepositoryUrl ParseRepository(string text) =>
        RepositoryUrl.TryParse(text, out var url) ? url : throw new ArgumentException(text, nameof(text));

    private static SessionContainerOptions Options(
        string? claudeCodeToken = null,
        string? gitHubToken = null,
        string? gitName = null,
        string? gitEmail = null)
    {
        return new SessionContainerOptions
        {
            Image = "anvil-agent:test",
            Network = "anvil-agents",
            MirrorVolume = "anvil-mirrors",
            GitHubToken = gitHubToken,
            MemoryBytes = 2L * 1024 * 1024 * 1024,
            Cpus = 1.5,
            PidsLimit = 256,
            TmpSizeBytes = 64L * 1024 * 1024,
            ClaudeCodeToken = claudeCodeToken,
            GitName = gitName,
            GitEmail = gitEmail,
        };
    }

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
    public void Describe_RestartsTheSessionOnlyAfterAFailure()
    {
        var policy = HostOf(Options()).RestartPolicy;

        Assert.NotNull(policy);
        Assert.Equal(RestartPolicyKind.OnFailure, policy.Name);
        Assert.Equal(5, policy.MaximumRetryCount);
    }

    [Fact]
    public void DescribeCheckout_IsNeverRestarted()
    {
        var checkout = Specification(Options()).DescribeCheckout(Id, Repository).HostConfig;

        Assert.NotNull(checkout);
        Assert.Null(checkout.RestartPolicy);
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
    public void Describe_PassesTokensOnlyWhenConfigured()
    {
        Assert.Empty(Specification(Options()).Describe(Id).Env ?? []);
        Assert.Equal(
            ["CLAUDE_CODE_OAUTH_TOKEN=claude-token", "GITHUB_TOKEN=github-token"],
            Specification(Options("claude-token", "github-token")).Describe(Id).Env);
    }

    [Fact]
    public void DescribeCheckout_RunsTheCheckoutScriptForTheSessionBranch()
    {
        var parameters = Specification(Options()).DescribeCheckout(Id, Repository);

        Assert.Equal($"anvil-checkout-{Id}", parameters.Name);
        Assert.Equal("anvil-agent:test", parameters.Image);
        Assert.Equal(["tini", "--", "anvil-checkout"], parameters.Entrypoint);
        Assert.Equal(["https://github.com/example/anvil.git", Repository.MirrorName, $"anvil/{Id}"], parameters.Cmd);
    }

    [Fact]
    public void DescribeCheckout_IsLabelledApartFromTheSession()
    {
        var labels = Specification(Options()).DescribeCheckout(Id, Repository).Labels;
        Assert.NotNull(labels);

        Assert.Equal("true", labels["anvil.managed"]);
        Assert.Equal(Id.ToString(), labels["anvil.checkout"]);
        Assert.False(labels.ContainsKey("anvil.session"));
    }

    [Fact]
    public void DescribeCheckout_IsIsolatedLikeTheSession()
    {
        var checkout = Specification(Options()).DescribeCheckout(Id, Repository).HostConfig;
        var session = HostOf(Options());
        Assert.NotNull(checkout);

        Assert.True(checkout.ReadonlyRootfs);
        Assert.Equal(session.CapDrop, checkout.CapDrop);
        Assert.Equal(session.SecurityOpt, checkout.SecurityOpt);
        Assert.Equal(session.Memory, checkout.Memory);
        Assert.Equal(session.PidsLimit, checkout.PidsLimit);
        Assert.Equal(session.NetworkMode, checkout.NetworkMode);
        Assert.Null(checkout.Binds);
    }

    [Fact]
    public void DescribeCheckout_MountsTheMirrorsAndTheSessionWorkspace()
    {
        var mounts = Specification(Options()).DescribeCheckout(Id, Repository).HostConfig?.Mounts;
        Assert.NotNull(mounts);

        Assert.Collection(
            mounts,
            mirrors =>
            {
                Assert.Equal("anvil-mirrors", mirrors.Source);
                Assert.Equal("/mirrors", mirrors.Target);
                Assert.False(mirrors.VolumeOptions?.Labels?.ContainsKey("anvil.session"));
            },
            workspace =>
            {
                Assert.Equal($"anvil-session-{Id}-workspace", workspace.Source);
                Assert.Equal("/workspace", workspace.Target);
                Assert.Equal(Id.ToString(), workspace.VolumeOptions?.Labels?["anvil.session"]);
            });
    }

    [Fact]
    public void DescribeCheckout_PassesOnlyTheGitHubToken()
    {
        Assert.Equal(["HOME=/tmp"], Specification(Options("claude-token")).DescribeCheckout(Id, Repository).Env);
        Assert.Equal(
            ["HOME=/tmp", "GITHUB_TOKEN=github-token"],
            Specification(Options("claude-token", "github-token")).DescribeCheckout(Id, Repository).Env);
    }

    [Fact]
    public void Describe_SetsTheGitIdentityWhenConfigured()
    {
        var environment = Specification(Options(gitName: "Meg", gitEmail: "1234+meg@users.noreply.github.com")).Describe(Id).Env;

        Assert.Equal(
            [
                "GIT_AUTHOR_NAME=Meg",
                "GIT_AUTHOR_EMAIL=1234+meg@users.noreply.github.com",
                "GIT_COMMITTER_NAME=Meg",
                "GIT_COMMITTER_EMAIL=1234+meg@users.noreply.github.com",
            ],
            environment);
    }

    [Fact]
    public void DescribeCheckout_LeavesTheGitIdentityToTheSession()
    {
        Assert.Equal(
            ["HOME=/tmp"],
            Specification(Options(gitName: "Meg", gitEmail: "meg@example.com")).DescribeCheckout(Id, Repository).Env);
    }
}

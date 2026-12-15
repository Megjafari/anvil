using Anvil.Runner.Docker;
using Anvil.Runner.Kubernetes;
using Anvil.Runner.Sessions;
using k8s.Models;

namespace Anvil.Runner.Tests.Kubernetes;

public sealed class SessionPodSpecificationTests
{
    private static readonly SessionId Id = SessionId.From(Guid.NewGuid());

    private static readonly RepositoryUrl Repository =
        RepositoryUrl.TryParse("https://github.com/example/anvil.git", out var url) ? url : throw new InvalidOperationException();

    private static SessionPodSpecification Specification(
        string? credentialsSecret = null,
        string? storageClass = null,
        string? gitName = null,
        string? gitEmail = null,
        string? runtimeClass = null,
        string? dockerImage = null) =>
        new(
            Microsoft.Extensions.Options.Options.Create(new SessionContainerOptions
            {
                Image = "anvil-agent:test",
                Network = "anvil-agents",
                MirrorVolume = "anvil-mirrors",
                MemoryBytes = 2L * 1024 * 1024 * 1024,
                Cpus = 1.5,
                PidsLimit = 256,
                TmpSizeBytes = 64L * 1024 * 1024,
                ClaudeCodeToken = "never-used",
                GitHubToken = "never-used",
                GitName = gitName,
                GitEmail = gitEmail,
            }),
            Microsoft.Extensions.Options.Options.Create(new KubernetesSessionOptions
            {
                Namespace = "anvil-sessions",
                MirrorClaim = "anvil-mirrors",
                StorageClass = storageClass,
                HomeStorageBytes = 2L * 1024 * 1024 * 1024,
                WorkspaceStorageBytes = 10L * 1024 * 1024 * 1024,
                CredentialsSecret = credentialsSecret,
                RuntimeClass = runtimeClass,
                DockerImage = dockerImage,
                DockerStorageBytes = 8L * 1024 * 1024 * 1024,
                DockerMemoryBytes = 3L * 1024 * 1024 * 1024,
            }));

    private static SessionPodSpecification WithDocker() =>
        Specification(runtimeClass: "kata", dockerImage: "anvil-docker:test");

    private static V1Container AgentOf(V1Pod pod) => Assert.Single(pod.Spec.Containers);

    [Fact]
    public void DescribeSession_NamesAndLabelsThePod()
    {
        var pod = Specification().DescribeSession(Id);

        Assert.Equal($"anvil-session-{Id}", pod.Metadata.Name);
        Assert.Equal("true", pod.Metadata.Labels["anvil.managed"]);
        Assert.Equal(Id.ToString(), pod.Metadata.Labels["anvil.session"]);
        Assert.Equal("anvil-agent:test", AgentOf(pod).Image);
    }

    [Fact]
    public void DescribeSession_RestartsOnlyAfterAFailure()
    {
        Assert.Equal("OnFailure", Specification().DescribeSession(Id).Spec.RestartPolicy);
    }

    [Fact]
    public void DescribeCheckout_IsNeverRestarted()
    {
        Assert.Equal("Never", Specification().DescribeCheckout(Id, Repository).Spec.RestartPolicy);
    }

    [Theory]
    [MemberData(nameof(BothPods))]
    public void Pods_AreIsolated(string kind)
    {
        var pod = Describe(kind);
        var container = AgentOf(pod).SecurityContext;

        Assert.False(pod.Spec.AutomountServiceAccountToken);
        Assert.False(pod.Spec.EnableServiceLinks);
        Assert.True(pod.Spec.SecurityContext.RunAsNonRoot);
        Assert.Equal(1000, pod.Spec.SecurityContext.RunAsUser);
        Assert.Equal("RuntimeDefault", pod.Spec.SecurityContext.SeccompProfile.Type);
        Assert.False(container.AllowPrivilegeEscalation);
        Assert.True(container.ReadOnlyRootFilesystem);
        Assert.Equal(["ALL"], container.Capabilities.Drop);
        Assert.Null(pod.Spec.HostNetwork);
        Assert.All(pod.Spec.Volumes, volume => Assert.Null(volume.HostPath));
    }

    [Theory]
    [MemberData(nameof(BothPods))]
    public void Pods_HaveFixedResources(string kind)
    {
        var pod = Describe(kind);
        var resources = AgentOf(pod).Resources;
        var tmp = Assert.Single(pod.Spec.Volumes, volume => volume.Name == "tmp").EmptyDir;

        Assert.Equal("1500m", resources.Limits["cpu"].ToString());
        Assert.Equal((2L * 1024 * 1024 * 1024).ToString(), resources.Limits["memory"].ToString());
        Assert.Equal("500m", resources.Requests["cpu"].ToString());
        Assert.Equal(resources.Limits["memory"], resources.Requests["memory"]);
        Assert.Equal("Memory", tmp.Medium);
        Assert.Equal((64L * 1024 * 1024).ToString(), tmp.SizeLimit.ToString());
    }

    [Fact]
    public void DescribeSession_MountsOnlyTheSessionsOwnClaims()
    {
        var pod = Specification().DescribeSession(Id);

        Assert.Equal(
            [$"anvil-session-{Id}-home", $"anvil-session-{Id}-workspace"],
            pod.Spec.Volumes.Where(volume => volume.PersistentVolumeClaim is not null).Select(volume => volume.PersistentVolumeClaim.ClaimName));
        Assert.Equal(
            ["/home/agent", "/workspace", "/tmp"],
            AgentOf(pod).VolumeMounts.Select(mount => mount.MountPath));
    }

    [Fact]
    public void DescribeCheckout_RunsTheCheckoutScriptWithTheMirrorsAndTheWorkspace()
    {
        var pod = Specification().DescribeCheckout(Id, Repository);
        var agent = AgentOf(pod);

        Assert.Equal($"anvil-checkout-{Id}", pod.Metadata.Name);
        Assert.Equal(Id.ToString(), pod.Metadata.Labels["anvil.checkout"]);
        Assert.False(pod.Metadata.Labels.ContainsKey("anvil.session"));
        Assert.Equal(["tini", "--", "anvil-checkout"], agent.Command);
        Assert.Equal(["https://github.com/example/anvil.git", Repository.MirrorName, $"anvil/{Id}"], agent.Args);
        Assert.Equal(
            ["anvil-mirrors", $"anvil-session-{Id}-workspace"],
            pod.Spec.Volumes.Where(volume => volume.PersistentVolumeClaim is not null).Select(volume => volume.PersistentVolumeClaim.ClaimName));
        Assert.Equal("FallbackToLogsOnError", agent.TerminationMessagePolicy);
    }

    [Fact]
    public void Pods_NeverCarryTokenValues()
    {
        var specification = Specification();

        Assert.Empty(AgentOf(specification.DescribeSession(Id)).Env);
        Assert.Equal(["HOME"], AgentOf(specification.DescribeCheckout(Id, Repository)).Env.Select(variable => variable.Name));
    }

    [Fact]
    public void Pods_ReadTokensFromTheCredentialsSecret()
    {
        var specification = Specification(credentialsSecret: "anvil-credentials");

        var session = AgentOf(specification.DescribeSession(Id)).Env;
        var checkout = AgentOf(specification.DescribeCheckout(Id, Repository)).Env;

        Assert.Equal(["CLAUDE_CODE_OAUTH_TOKEN", "GITHUB_TOKEN"], session.Select(variable => variable.Name));
        Assert.All(session, variable =>
        {
            Assert.Null(variable.Value);
            Assert.Equal("anvil-credentials", variable.ValueFrom.SecretKeyRef.Name);
            Assert.Equal(variable.Name, variable.ValueFrom.SecretKeyRef.Key);
            Assert.True(variable.ValueFrom.SecretKeyRef.Optional);
        });
        Assert.Equal(["HOME", "GITHUB_TOKEN"], checkout.Select(variable => variable.Name));
    }

    [Fact]
    public void DescribeSession_SetsTheGitIdentityWhenConfigured()
    {
        var environment = AgentOf(Specification(gitName: "Meg", gitEmail: "meg@example.com").DescribeSession(Id)).Env;

        Assert.Equal(
            ["GIT_AUTHOR_NAME=Meg", "GIT_AUTHOR_EMAIL=meg@example.com", "GIT_COMMITTER_NAME=Meg", "GIT_COMMITTER_EMAIL=meg@example.com"],
            environment.Select(variable => $"{variable.Name}={variable.Value}"));
    }

    [Fact]
    public void DescribeClaims_RequestsTheConfiguredStorage()
    {
        var claims = Specification(storageClass: "nfs-storage").DescribeClaims(Id);

        Assert.Collection(
            claims,
            home =>
            {
                Assert.Equal($"anvil-session-{Id}-home", home.Metadata.Name);
                Assert.Equal((2L * 1024 * 1024 * 1024).ToString(), home.Spec.Resources.Requests["storage"].ToString());
            },
            workspace =>
            {
                Assert.Equal($"anvil-session-{Id}-workspace", workspace.Metadata.Name);
                Assert.Equal((10L * 1024 * 1024 * 1024).ToString(), workspace.Spec.Resources.Requests["storage"].ToString());
            });
        Assert.All(claims, claim =>
        {
            Assert.Equal(["ReadWriteOnce"], claim.Spec.AccessModes);
            Assert.Equal("nfs-storage", claim.Spec.StorageClassName);
            Assert.Equal(Id.ToString(), claim.Metadata.Labels["anvil.session"]);
        });
    }

    [Fact]
    public void DescribeClaims_UsesTheDefaultStorageClassWhenNoneIsSet()
    {
        Assert.All(Specification().DescribeClaims(Id), claim => Assert.Null(claim.Spec.StorageClassName));
    }

    [Fact]
    public void DescribeSession_HasNoDockerAndTheDefaultRuntimeUnlessConfigured()
    {
        var pod = Specification().DescribeSession(Id);

        Assert.Null(pod.Spec.RuntimeClassName);
        Assert.Null(pod.Spec.InitContainers);
        Assert.DoesNotContain(AgentOf(pod).Env, variable => variable.Name == "DOCKER_HOST");
    }

    [Fact]
    public void DescribeSession_UsesTheRuntimeClassOnItsOwn()
    {
        var pod = Specification(runtimeClass: "kata").DescribeSession(Id);

        Assert.Equal("kata", pod.Spec.RuntimeClassName);
        Assert.Null(pod.Spec.InitContainers);
    }

    [Fact]
    public void DescribeSession_RunsDockerAsASidecarTheAgentReachesOverASocket()
    {
        var pod = WithDocker().DescribeSession(Id);
        var agent = AgentOf(pod);
        var docker = Assert.Single(pod.Spec.InitContainers);

        Assert.Equal("kata", pod.Spec.RuntimeClassName);
        Assert.Equal("docker", docker.Name);
        Assert.Equal("anvil-docker:test", docker.Image);
        Assert.Equal("Always", docker.RestartPolicy);
        Assert.Equal(["docker", "info"], docker.StartupProbe.Exec.Command);
        Assert.Contains(agent.Env, variable => variable is { Name: "DOCKER_HOST", Value: "unix:///run/anvil-docker/docker.sock" });
        Assert.Contains(docker.Env, variable => variable is { Name: "DOCKER_HOST", Value: "unix:///run/anvil-docker/docker.sock" });
        Assert.Contains(docker.Env, variable => variable is { Name: "ANVIL_DOCKER_GROUP", Value: "1000" });
        Assert.Contains(agent.VolumeMounts, mount => mount is { Name: "docker-socket", MountPath: "/run/anvil-docker" });
    }

    [Fact]
    public void DescribeSession_GivesDockerTheSessionsFilesAtTheAgentsPaths()
    {
        var pod = WithDocker().DescribeSession(Id);
        var docker = Assert.Single(pod.Spec.InitContainers);

        Assert.Equal(
            ["/home/agent", "/workspace", "/tmp", "/run/anvil-docker", "/var/lib/anvil-docker"],
            docker.VolumeMounts.Select(mount => mount.MountPath));
        Assert.Equal(
            ["/home/agent", "/workspace", "/tmp", "/run/anvil-docker"],
            AgentOf(pod).VolumeMounts.Select(mount => mount.MountPath));
    }

    [Fact]
    public void DescribeSession_OnlyTheDockerSidecarIsPrivileged()
    {
        var pod = WithDocker().DescribeSession(Id);
        var docker = Assert.Single(pod.Spec.InitContainers).SecurityContext;
        var agent = AgentOf(pod).SecurityContext;

        Assert.True(docker.Privileged);
        Assert.Equal(0, docker.RunAsUser);
        Assert.False(docker.RunAsNonRoot);
        Assert.Null(agent.Privileged);
        Assert.False(agent.AllowPrivilegeEscalation);
        Assert.True(agent.ReadOnlyRootFilesystem);
        Assert.Equal(["ALL"], agent.Capabilities.Drop);
        Assert.True(pod.Spec.SecurityContext.RunAsNonRoot);
        Assert.Null(pod.Spec.HostNetwork);
        Assert.All(pod.Spec.Volumes, volume => Assert.Null(volume.HostPath));
    }

    [Fact]
    public void DescribeSession_SizesDockerFromTheOptions()
    {
        var pod = WithDocker().DescribeSession(Id);
        var docker = Assert.Single(pod.Spec.InitContainers);
        var storage = Assert.Single(pod.Spec.Volumes, volume => volume.Name == "docker-storage").EmptyDir;

        Assert.Equal((3L * 1024 * 1024 * 1024).ToString(), docker.Resources.Limits["memory"].ToString());
        Assert.Equal("1500m", docker.Resources.Limits["cpu"].ToString());
        Assert.Equal((8L * 1024 * 1024 * 1024).ToString(), storage.SizeLimit.ToString());
        Assert.Contains(docker.Env, variable => variable is { Name: "ANVIL_DOCKER_STORAGE_BYTES", Value: "8589934592" });
        Assert.Null(storage.Medium);
    }

    [Fact]
    public void DescribeCheckout_StaysOnTheDefaultRuntimeWithoutDocker()
    {
        var pod = WithDocker().DescribeCheckout(Id, Repository);

        Assert.Null(pod.Spec.RuntimeClassName);
        Assert.Null(pod.Spec.InitContainers);
        Assert.DoesNotContain(AgentOf(pod).Env, variable => variable.Name == "DOCKER_HOST");
    }

    public static TheoryData<string> BothPods() => ["session", "checkout"];

    private static V1Pod Describe(string kind) =>
        kind == "session" ? Specification().DescribeSession(Id) : Specification().DescribeCheckout(Id, Repository);

    [Fact]
    public void DescribeSession_LimitsChosenInTheAppWinOverTheOptions()
    {
        var limits = new SessionLimits(Cpus: 3, MemoryBytes: 6L * 1024 * 1024 * 1024, DockerMemoryBytes: 4L * 1024 * 1024 * 1024, DockerStorageBytes: 20L * 1024 * 1024 * 1024);

        var pod = WithDocker().DescribeSession(Id, limits: limits);
        var agent = AgentOf(pod).Resources;
        var docker = Assert.Single(pod.Spec.InitContainers);
        var storage = Assert.Single(pod.Spec.Volumes, volume => volume.Name == "docker-storage").EmptyDir;

        Assert.Equal("3", agent.Limits["cpu"].ToString());
        Assert.Equal((6L * 1024 * 1024 * 1024).ToString(), agent.Limits["memory"].ToString());
        Assert.Equal((4L * 1024 * 1024 * 1024).ToString(), docker.Resources.Limits["memory"].ToString());
        Assert.Equal((20L * 1024 * 1024 * 1024).ToString(), storage.SizeLimit.ToString());
    }

    [Fact]
    public void DescribeSession_KeepsTheOptionsForWhatTheAppLeavesOpen()
    {
        var pod = WithDocker().DescribeSession(Id, limits: new SessionLimits(Cpus: 3));
        var docker = Assert.Single(pod.Spec.InitContainers);

        Assert.Equal((2L * 1024 * 1024 * 1024).ToString(), AgentOf(pod).Resources.Limits["memory"].ToString());
        Assert.Equal((3L * 1024 * 1024 * 1024).ToString(), docker.Resources.Limits["memory"].ToString());
    }
}

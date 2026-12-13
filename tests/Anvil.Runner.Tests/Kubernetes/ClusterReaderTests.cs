using System.Text.Json;
using Anvil.Runner.Kubernetes;
using k8s.Models;

namespace Anvil.Runner.Tests.Kubernetes;

public sealed class ClusterReaderTests
{
    [Fact]
    public void ParseApplications_PutsThoseThatNeedAttentionFirst()
    {
        using var list = JsonDocument.Parse("""
            {"items":[
              {"metadata":{"name":"blog","namespace":"argocd"},"spec":{"project":"default"},"status":{"sync":{"status":"Synced"},"health":{"status":"Healthy"}}},
              {"metadata":{"name":"anvil","namespace":"argocd"},"spec":{"project":"homelab"},"status":{"sync":{"status":"OutOfSync"},"health":{"status":"Degraded"}}},
              {"metadata":{"name":"new","namespace":"argocd"}}
            ]}
            """);

        Assert.Equal(
            [
                new ArgoCdApplication("argocd", "anvil", "homelab", "OutOfSync", "Degraded"),
                new ArgoCdApplication("argocd", "new", null, null, null),
                new ArgoCdApplication("argocd", "blog", "default", "Synced", "Healthy"),
            ],
            ClusterReader.ParseApplications(list.RootElement));
    }

    [Fact]
    public void ParseApplications_IsEmptyWithoutItems()
    {
        using var list = JsonDocument.Parse("{}");

        Assert.Empty(ClusterReader.ParseApplications(list.RootElement));
    }

    [Fact]
    public void ToStatus_ReadsReadyAndDesiredReplicasAndImages()
    {
        var deployment = new V1Deployment
        {
            Metadata = new V1ObjectMeta { Name = "api", NamespaceProperty = "anvil" },
            Spec = new V1DeploymentSpec
            {
                Template = new V1PodTemplateSpec { Spec = new V1PodSpec { Containers = [new V1Container { Name = "api", Image = "ghcr.io/x/api:1" }] } },
            },
            Status = new V1DeploymentStatus(),
        };

        var status = ClusterReader.ToStatus(deployment);

        Assert.Equal(("anvil", "api", 0, 1), (status.Namespace, status.Name, status.Ready, status.Desired));
        Assert.Equal(["ghcr.io/x/api:1"], status.Images);
    }
}

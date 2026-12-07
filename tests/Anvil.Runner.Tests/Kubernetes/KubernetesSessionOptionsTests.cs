using System.ComponentModel.DataAnnotations;
using Anvil.Runner.Kubernetes;

namespace Anvil.Runner.Tests.Kubernetes;

public sealed class KubernetesSessionOptionsTests
{
    private static KubernetesSessionOptions Valid(string @namespace = "anvil-sessions", long homeBytes = 2L * 1024 * 1024 * 1024) => new()
    {
        Namespace = @namespace,
        MirrorClaim = "anvil-mirrors",
        HomeStorageBytes = homeBytes,
        WorkspaceStorageBytes = 10L * 1024 * 1024 * 1024,
    };

    private static bool IsValid(KubernetesSessionOptions options) =>
        Validator.TryValidateObject(options, new ValidationContext(options), [], validateAllProperties: true);

    [Fact]
    public void AcceptsACompleteConfiguration()
    {
        Assert.True(IsValid(Valid()));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Anvil")]
    [InlineData("anvil_sessions")]
    [InlineData("-anvil")]
    public void RejectsANamespaceKubernetesWouldRefuse(string @namespace)
    {
        Assert.False(IsValid(Valid(@namespace)));
    }

    [Fact]
    public void RejectsVolumesSmallerThanOneGibibyte()
    {
        Assert.False(IsValid(Valid(homeBytes: 512L * 1024 * 1024)));
    }
}

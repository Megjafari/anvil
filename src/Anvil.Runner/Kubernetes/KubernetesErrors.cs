using System.Net;
using k8s.Autorest;

namespace Anvil.Runner.Kubernetes;

internal static class KubernetesErrors
{
    public static bool IsNotFound(HttpOperationException exception) =>
        exception.Response?.StatusCode == HttpStatusCode.NotFound;

}

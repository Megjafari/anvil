using System.Net;
using System.Net.Http.Headers;
using System.Text.Json.Serialization;

namespace Anvil.Runner.Server;

// Asks a registry which digest a tag points to now, the way a pull would resolve it. Public images need no account:
// the registry answers 401 with where to get an anonymous token.
public sealed class RegistryDigests(HttpClient http)
{
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    private static readonly string[] ManifestTypes =
    [
        "application/vnd.oci.image.index.v1+json",
        "application/vnd.docker.distribution.manifest.list.v2+json",
        "application/vnd.oci.image.manifest.v1+json",
        "application/vnd.docker.distribution.manifest.v2+json",
    ];

    public async Task<string?> LatestAsync(ImageReference image, CancellationToken cancellationToken)
    {
        var manifest = new Uri($"https://{image.Registry}/v2/{image.Repository}/manifests/{image.Tag}");
        using var first = await http.SendAsync(Head(manifest, token: null), cancellationToken);
        if (first.StatusCode != HttpStatusCode.Unauthorized)
        {
            return DigestOf(first);
        }

        var token = await TokenAsync(first.Headers.WwwAuthenticate.FirstOrDefault(), cancellationToken);
        using var second = await http.SendAsync(Head(manifest, token), cancellationToken);
        return DigestOf(second);
    }

    private async Task<string?> TokenAsync(AuthenticationHeaderValue? challenge, CancellationToken cancellationToken)
    {
        if (challenge is not { Scheme: "Bearer", Parameter: { } parameter })
        {
            return null;
        }

        var values = parameter.Split(',')
            .Select(part => part.Split('=', 2))
            .Where(pair => pair.Length == 2)
            .ToDictionary(pair => pair[0].Trim(), pair => pair[1].Trim().Trim('"'));
        if (!values.TryGetValue("realm", out var realm) || !Uri.TryCreate(realm, UriKind.Absolute, out var realmUri) || realmUri.Scheme != Uri.UriSchemeHttps)
        {
            return null;
        }

        var query = string.Join('&', values.Where(entry => entry.Key is "service" or "scope")
            .Select(entry => $"{entry.Key}={Uri.EscapeDataString(entry.Value)}"));
        var answer = await http.GetFromJsonAsync<TokenAnswer>($"{realm}?{query}", cancellationToken);
        return answer?.Token;
    }

    private static HttpRequestMessage Head(Uri manifest, string? token)
    {
        var request = new HttpRequestMessage(HttpMethod.Head, manifest);
        foreach (var type in ManifestTypes)
        {
            request.Headers.Accept.ParseAdd(type);
        }

        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return request;
    }

    private static string? DigestOf(HttpResponseMessage response) =>
        response.IsSuccessStatusCode && response.Headers.TryGetValues("Docker-Content-Digest", out var digests)
            ? digests.FirstOrDefault()
            : null;

    private sealed record TokenAnswer([property: JsonPropertyName("token")] string? Token);
}

// registry/repository:tag, such as ghcr.io/megjafari/anvil-agent:main. The first part is a registry the way Docker
// tells: it has a dot or a port, or is localhost. Docker Hub names without one are not asked about.
public sealed record ImageReference(string Registry, string Repository, string Tag)
{
    public string Name => $"{Registry}/{Repository}";

    public static ImageReference? Parse(string image)
    {
        var slash = image.IndexOf('/', StringComparison.Ordinal);
        var registry = slash > 0 ? image[..slash] : "";
        var isRegistry = registry.Contains('.', StringComparison.Ordinal) || registry.Contains(':', StringComparison.Ordinal) || registry == "localhost";
        if (!isRegistry || image.Contains('@', StringComparison.Ordinal))
        {
            return null;
        }

        var rest = image[(slash + 1)..];
        var colon = rest.LastIndexOf(':');
        return colon < 0 ? new ImageReference(registry, rest, "latest") : new ImageReference(registry, rest[..colon], rest[(colon + 1)..]);
    }
}

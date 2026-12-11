namespace Anvil.Api.Preview;

public sealed class PreviewOptions
{
    public const string SectionName = "Preview";

    // The API's own port for previews. Tailscale publishes it on its own address, apart from Anvil.
    public int Port { get; init; } = 8081;

    // Where the browser opens a preview, such as https://anvil.example.ts.net:8443.
    public string? Url { get; init; }

    public bool HasValidUrl =>
        string.IsNullOrEmpty(Url)
        || (Uri.TryCreate(Url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp));
}

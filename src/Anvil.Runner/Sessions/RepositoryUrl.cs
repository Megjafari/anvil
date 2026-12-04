using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;

namespace Anvil.Runner.Sessions;

public sealed record RepositoryUrl
{
    private const int MirrorNameLength = 32;

    private RepositoryUrl(Uri value) => Value = value;

    public Uri Value { get; }

    public string MirrorName =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Value.AbsoluteUri)))[..MirrorNameLength];

    public static bool TryParse(string? text, [NotNullWhen(true)] out RepositoryUrl? repositoryUrl)
    {
        repositoryUrl = Uri.TryCreate(text?.Trim(), UriKind.Absolute, out var uri) && IsPlainHttps(uri)
            ? new RepositoryUrl(uri)
            : null;
        return repositoryUrl is not null;
    }

    public override string ToString() => Value.AbsoluteUri;

    private static bool IsPlainHttps(Uri uri) =>
        uri.Scheme == Uri.UriSchemeHttps
        && uri.UserInfo.Length == 0
        && uri.Query.Length == 0
        && uri.Fragment.Length == 0;
}

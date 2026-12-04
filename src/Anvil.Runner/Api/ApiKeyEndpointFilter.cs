using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;

namespace Anvil.Runner.Api;

public sealed class ApiKeyEndpointFilter(IOptions<RunnerApiOptions> options) : IEndpointFilter
{
    public const string HeaderName = "X-Anvil-Runner-Key";

    private readonly byte[] _expectedKeyHash = Hash(options.Value.ApiKey);

    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next) =>
        HasValidKey(context.HttpContext.Request)
            ? await next(context)
            : TypedResults.Unauthorized();

    private bool HasValidKey(HttpRequest request) =>
        request.Headers.TryGetValue(HeaderName, out var presented)
        && presented.Count == 1
        && CryptographicOperations.FixedTimeEquals(Hash(presented[0] ?? string.Empty), _expectedKeyHash);

    private static byte[] Hash(string key) => SHA256.HashData(Encoding.UTF8.GetBytes(key));
}

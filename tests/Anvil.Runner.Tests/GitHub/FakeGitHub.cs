using System.Collections.Concurrent;
using System.Net;
using System.Text;

namespace Anvil.Runner.Tests.GitHub;

internal sealed class FakeGitHub : HttpMessageHandler
{
    public ConcurrentQueue<HttpRequestMessage> Requests { get; } = new();

    public Dictionary<string, string> Pages { get; } = [];

    public Dictionary<string, string> NextPages { get; } = [];

    public HashSet<string> Pushable { get; } = [];

    public HttpStatusCode ListingStatus { get; set; } = HttpStatusCode.OK;

    // Pages that answer with this status instead, such as check runs a token may not read.
    public Dictionary<string, HttpStatusCode> Refused { get; } = [];

    public static string Repository(string fullName, bool isPrivate = false) =>
        $$"""{"full_name":"{{fullName}}","clone_url":"https://github.com/{{fullName}}.git","description":"About {{fullName}}","private":{{(isPrivate ? "true" : "false")}},"pushed_at":"2026-12-04T10:00:00Z"}""";

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Enqueue(request);
        var uri = request.RequestUri ?? throw new InvalidOperationException("The request has no address.");
        return Task.FromResult(uri.Host == "api.github.com" ? Listing(uri) : PushCheck(uri));
    }

    private HttpResponseMessage Listing(Uri uri)
    {
        if (ListingStatus != HttpStatusCode.OK)
        {
            return new HttpResponseMessage(ListingStatus);
        }

        if (Refused.TryGetValue(uri.AbsoluteUri, out var refused))
        {
            return new HttpResponseMessage(refused);
        }

        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(Pages.GetValueOrDefault(uri.AbsoluteUri, "[]"), Encoding.UTF8, "application/json"),
        };
        if (NextPages.TryGetValue(uri.AbsoluteUri, out var next))
        {
            response.Headers.Add("Link", $"<{next}>; rel=\"next\", <{next}>; rel=\"last\"");
        }

        return response;
    }

    private HttpResponseMessage PushCheck(Uri uri) =>
        new(Pushable.Contains(uri.AbsolutePath.Replace(".git/info/refs", "", StringComparison.Ordinal).TrimStart('/'))
            ? HttpStatusCode.OK
            : HttpStatusCode.Forbidden);
}

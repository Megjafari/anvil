using System.Net;
using System.Net.Http.Headers;
using Anvil.Runner.Docker;
using Anvil.Runner.Server;
using Anvil.Runner.Sessions;
using Anvil.Runner.Tests.Api;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Anvil.Runner.Tests.Server;

public sealed class AgentImageCheckTests
{
    private const string Latest = "sha256:new";
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private readonly InMemorySessionRuntime _runtime = new();
    private readonly Ghcr _ghcr = new();

    private AgentImageCheck Check() => new(
        _runtime,
        new RegistryDigests(new HttpClient(_ghcr)),
        Options.Create(new SessionContainerOptions
        {
            Image = "ghcr.io/megjafari/anvil-agent:main",
            ToolchainImages = new ToolchainImageOptions { DotNet = "ghcr.io/megjafari/anvil-agent-dotnet:main" },
        }),
        NullLogger<AgentImageCheck>.Instance);

    private void Running(string imageDigest, SessionState state = SessionState.Running) =>
        _runtime.Add(new Session(SessionId.From(Guid.NewGuid()), state, DateTimeOffset.UtcNow, ImageDigest: imageDigest));

    [Fact]
    public async Task ASessionOnAnOlderBuild_MeansTheServerShouldPull()
    {
        Running("ghcr.io/megjafari/anvil-agent@sha256:old");
        Running("ghcr.io/megjafari/anvil-agent-dotnet@" + Latest);

        var images = await Check().CheckAsync(Cancellation);

        Assert.Equal(
            [
                new AgentImageStatus("ghcr.io/megjafari/anvil-agent:main", Latest, ["sha256:old"], IsBehind: true),
                new AgentImageStatus("ghcr.io/megjafari/anvil-agent-dotnet:main", Latest, [Latest], IsBehind: false),
            ],
            images,
            new StatusComparer());
        Assert.Equal("Bearer anonymous", _ghcr.LastAuthorization);
    }

    [Fact]
    public async Task WithoutARunningSession_NothingIsBehind()
    {
        Running("ghcr.io/megjafari/anvil-agent@sha256:old", SessionState.Exited);

        var images = await Check().CheckAsync(Cancellation);

        Assert.All(images, image =>
        {
            Assert.Empty(image.RunningDigests);
            Assert.False(image.IsBehind);
        });
    }

    [Theory]
    [InlineData("ghcr.io/megjafari/anvil-agent:main", "ghcr.io", "megjafari/anvil-agent", "main")]
    [InlineData("localhost:5000/anvil-agent", "localhost:5000", "anvil-agent", "latest")]
    public void ImageReference_SplitsRegistryRepositoryAndTag(string image, string registry, string repository, string tag)
    {
        Assert.Equal(new ImageReference(registry, repository, tag), ImageReference.Parse(image));
    }

    [Theory]
    [InlineData("anvil-agent:test")]
    [InlineData("ghcr.io/megjafari/anvil-agent@sha256:abc")]
    public void ImageReference_LeavesOutWhatItCannotAsk(string image)
    {
        Assert.Null(ImageReference.Parse(image));
    }

    private sealed class StatusComparer : IEqualityComparer<AgentImageStatus>
    {
        public bool Equals(AgentImageStatus? x, AgentImageStatus? y) =>
            x is not null && y is not null && x.Image == y.Image && x.LatestDigest == y.LatestDigest && x.IsBehind == y.IsBehind
            && x.RunningDigests.SequenceEqual(y.RunningDigests);

        public int GetHashCode(AgentImageStatus obj) => obj.Image.GetHashCode(StringComparison.Ordinal);
    }

    // Answers like ghcr.io: 401 with a token realm, then the digest once a token comes along.
    private sealed class Ghcr : HttpMessageHandler
    {
        public string? LastAuthorization { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.AbsolutePath == "/token")
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("""{"token":"anonymous"}""") });
            }

            LastAuthorization = request.Headers.Authorization?.ToString();
            if (request.Headers.Authorization is null)
            {
                var refused = new HttpResponseMessage(HttpStatusCode.Unauthorized);
                refused.Headers.WwwAuthenticate.Add(new AuthenticationHeaderValue(
                    "Bearer",
                    """realm="https://ghcr.io/token",service="ghcr.io",scope="repository:megjafari/anvil-agent:pull" """.Trim()));
                return Task.FromResult(refused);
            }

            var found = new HttpResponseMessage(HttpStatusCode.OK);
            found.Headers.Add("Docker-Content-Digest", Latest);
            return Task.FromResult(found);
        }
    }
}

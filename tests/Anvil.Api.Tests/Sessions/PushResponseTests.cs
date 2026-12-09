using Anvil.Api.Sessions;

namespace Anvil.Api.Tests.Sessions;

public sealed class PushResponseTests
{
    [Theory]
    [InlineData("https://github.com/meg/api.git", "https://github.com/meg/api/compare/anvil/1?expand=1")]
    [InlineData("https://github.com/meg/api", "https://github.com/meg/api/compare/anvil/1?expand=1")]
    [InlineData("https://gitlab.com/meg/api.git", null)]
    public void For_LinksToAPullRequestOnlyOnGitHub(string cloneUrl, string? expected)
    {
        Assert.Equal(expected, PushResponse.For("anvil/1", cloneUrl).PullRequestUrl);
    }
}

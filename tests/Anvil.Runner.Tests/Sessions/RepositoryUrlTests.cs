using Anvil.Runner.Sessions;

namespace Anvil.Runner.Tests.Sessions;

public sealed class RepositoryUrlTests
{
    [Theory]
    [InlineData("https://github.com/example/anvil.git")]
    [InlineData("  https://github.com/example/anvil  ")]
    public void TryParse_AcceptsPlainHttpsUrls(string text)
    {
        Assert.True(RepositoryUrl.TryParse(text, out var url));
        Assert.Equal(text.Trim(), url.ToString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("github.com/example/anvil.git")]
    [InlineData("http://github.com/example/anvil.git")]
    [InlineData("git@github.com:example/anvil.git")]
    [InlineData("file:///etc/passwd")]
    [InlineData("https://token@github.com/example/anvil.git")]
    [InlineData("https://github.com/example/anvil.git?ref=main")]
    [InlineData("https://github.com/example/anvil.git#main")]
    public void TryParse_RejectsEverythingElse(string? text)
    {
        Assert.False(RepositoryUrl.TryParse(text, out _));
    }

    [Fact]
    public void MirrorName_IsStablePerUrlAndSafeAsAPath()
    {
        Assert.True(RepositoryUrl.TryParse("https://github.com/example/anvil.git", out var first));
        Assert.True(RepositoryUrl.TryParse("https://github.com/example/anvil.git", out var same));
        Assert.True(RepositoryUrl.TryParse("https://github.com/example/other.git", out var other));

        Assert.Equal(first.MirrorName, same.MirrorName);
        Assert.NotEqual(first.MirrorName, other.MirrorName);
        Assert.Matches("^[0-9a-f]{32}$", first.MirrorName);
    }
}

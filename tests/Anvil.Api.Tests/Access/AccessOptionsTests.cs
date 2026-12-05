using Anvil.Api.Access;

namespace Anvil.Api.Tests.Access;

public sealed class AccessOptionsTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" , ")]
    public void NoUsers_LeavesAccessOpen(string? allowedUsers)
    {
        Assert.False(new AccessOptions { AllowedUsers = allowedUsers }.IsRestricted);
    }

    [Fact]
    public void Users_AreSplitTrimmedAndCaseInsensitive()
    {
        var options = new AccessOptions { AllowedUsers = " meg@example.com ,Megjafari@github " };

        Assert.True(options.IsRestricted);
        Assert.Equal(2, options.AllowedLogins.Count);
        Assert.Contains("MEG@EXAMPLE.COM", options.AllowedLogins);
        Assert.Contains("megjafari@github", options.AllowedLogins);
    }
}

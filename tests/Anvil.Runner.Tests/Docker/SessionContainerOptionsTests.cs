using System.ComponentModel.DataAnnotations;
using Anvil.Runner.Docker;

namespace Anvil.Runner.Tests.Docker;

public sealed class SessionContainerOptionsTests
{
    private static IReadOnlyList<ValidationResult> Validate(string? gitName, string? gitEmail)
    {
        var options = new SessionContainerOptions
        {
            Image = "anvil-agent:test",
            Network = "anvil-agents",
            MirrorVolume = "anvil-mirrors",
            MemoryBytes = 2L * 1024 * 1024 * 1024,
            Cpus = 1,
            PidsLimit = 256,
            TmpSizeBytes = 64L * 1024 * 1024,
            GitName = gitName,
            GitEmail = gitEmail,
        };
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(options, new ValidationContext(options), results, validateAllProperties: true);
        return results;
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", "")]
    [InlineData("Meg", "1234+meg@users.noreply.github.com")]
    public void GitIdentity_IsValidWhenCompleteOrLeftOut(string? gitName, string? gitEmail)
    {
        Assert.Empty(Validate(gitName, gitEmail));
    }

    [Theory]
    [InlineData("Meg", "")]
    [InlineData("", "meg@example.com")]
    public void GitIdentity_NeedsBothNameAndEmail(string? gitName, string? gitEmail)
    {
        Assert.Contains(Validate(gitName, gitEmail), result => result.ErrorMessage == "Set both the git name and the git email, or neither.");
    }

    [Fact]
    public void GitEmail_MustBeAnEmailAddress()
    {
        Assert.Contains(Validate("Meg", "not-an-email"), result => result.ErrorMessage == "The git email is not an email address.");
    }
}

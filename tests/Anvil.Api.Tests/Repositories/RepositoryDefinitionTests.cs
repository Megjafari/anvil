using Anvil.Api.Repositories;

namespace Anvil.Api.Tests.Repositories;

public sealed class RepositoryDefinitionTests
{
    [Fact]
    public void Validate_AcceptsHttpsCloneUrl()
    {
        Assert.Empty(new RepositoryDefinition("anvil", "https://github.com/Megjafari/anvil.git").Validate());
    }

    [Theory]
    [InlineData("http://github.com/Megjafari/anvil.git")]
    [InlineData("git@github.com:Megjafari/anvil.git")]
    [InlineData("https://token@github.com/Megjafari/anvil.git")]
    [InlineData("https://user:secret@github.com/Megjafari/anvil.git")]
    [InlineData("not a url")]
    [InlineData("")]
    public void Validate_RejectsCloneUrlsThatAreNotPlainHttps(string cloneUrl)
    {
        Assert.Contains(nameof(RepositoryDefinition.CloneUrl), new RepositoryDefinition("anvil", cloneUrl).Validate().Keys);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_RequiresName(string name)
    {
        Assert.Contains(nameof(RepositoryDefinition.Name), new RepositoryDefinition(name, "https://github.com/a/b").Validate().Keys);
    }

    [Fact]
    public void Validate_RejectsNamesThatAreTooLong()
    {
        var definition = new RepositoryDefinition(new string('a', Repository.NameMaxLength + 1), "https://github.com/a/b");

        Assert.Contains(nameof(RepositoryDefinition.Name), definition.Validate().Keys);
    }
}

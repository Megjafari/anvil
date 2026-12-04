namespace Anvil.Api.Repositories;

public sealed class Repository
{
    public const int NameMaxLength = 100;
    public const int CloneUrlMaxLength = 500;

    private Repository(Guid id, string name, string cloneUrl, DateTimeOffset createdAt)
    {
        Id = id;
        Name = name;
        CloneUrl = cloneUrl;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }

    public string Name { get; private set; }

    public string CloneUrl { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static Repository Register(RepositoryDefinition definition, TimeProvider time) =>
        definition.Validate().Count > 0
            ? throw new ArgumentException("The repository definition is not valid.", nameof(definition))
            : new Repository(Guid.CreateVersion7(), definition.Name.Trim(), definition.CloneUrl.Trim(), time.GetUtcNow());
}

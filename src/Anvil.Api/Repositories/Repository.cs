namespace Anvil.Api.Repositories;

public sealed class Repository
{
    public const int NameMaxLength = 100;
    public const int CloneUrlMaxLength = 500;

    private Repository(Guid id, string name, string cloneUrl, Toolchain toolchain, DateTimeOffset createdAt)
    {
        Id = id;
        Name = name;
        CloneUrl = cloneUrl;
        Toolchain = toolchain;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }

    public string Name { get; private set; }

    public string CloneUrl { get; private set; }

    public Toolchain Toolchain { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static Repository Register(RepositoryDefinition definition, TimeProvider time) =>
        definition.Validate().Count > 0
            ? throw new ArgumentException("The repository definition is not valid.", nameof(definition))
            : new Repository(
                Guid.CreateVersion7(),
                definition.Name.Trim(),
                definition.CloneUrl.Trim(),
                definition.Toolchain,
                time.GetUtcNow());

    public void Apply(RepositoryChanges changes)
    {
        if (changes.Validate().Count > 0)
        {
            throw new ArgumentException("The repository changes are not valid.", nameof(changes));
        }

        Name = changes.Name?.Trim() ?? Name;
        Toolchain = changes.Toolchain ?? Toolchain;
    }
}

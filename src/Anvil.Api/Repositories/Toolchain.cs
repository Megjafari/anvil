namespace Anvil.Api.Repositories;

// What a repository's sessions can build and test with. The runner maps each to an agent image.
public enum Toolchain
{
    None,
    DotNet,
    Node,
    Full,
}

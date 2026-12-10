using System.Text.Json.Serialization;

namespace Anvil.Runner.Sessions;

// What a session can build and test with, beyond git and Claude Code.
[JsonConverter(typeof(JsonStringEnumConverter<Toolchain>))]
public enum Toolchain
{
    None,
    DotNet,
    Node,
    Full,
}

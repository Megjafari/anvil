using Anvil.Runner.Sessions;

namespace Anvil.Runner.Docker;

internal static class SessionResources
{
    public const string ManagedLabel = "anvil.managed";
    public const string SessionLabel = "anvil.session";

    public static string ContainerName(SessionId id) => $"anvil-session-{id}";

    public static string HomeVolumeName(SessionId id) => $"anvil-session-{id}-home";

    public static string WorkspaceVolumeName(SessionId id) => $"anvil-session-{id}-workspace";

    public static Dictionary<string, string> Labels(SessionId id) => new()
    {
        [ManagedLabel] = "true",
        [SessionLabel] = id.ToString(),
    };

    public static Dictionary<string, IDictionary<string, bool>> SessionFilter(SessionId id) =>
        LabelFilter($"{SessionLabel}={id}");

    public static Dictionary<string, IDictionary<string, bool>> ManagedFilter() =>
        LabelFilter($"{ManagedLabel}=true");

    private static Dictionary<string, IDictionary<string, bool>> LabelFilter(string label) => new()
    {
        ["label"] = new Dictionary<string, bool> { [label] = true },
    };
}

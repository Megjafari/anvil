using Anvil.Runner.Sessions;

namespace Anvil.Runner.Docker;

internal static class SessionResources
{
    public const string ManagedLabel = "anvil.managed";
    public const string SessionLabel = "anvil.session";
    public const string CheckoutLabel = "anvil.checkout";

    public static string ContainerName(SessionId id) => $"anvil-session-{id}";

    public static string CheckoutContainerName(SessionId id) => $"anvil-checkout-{id}";

    public static string BranchName(SessionId id) => $"anvil/{id}";

    public static string HomeVolumeName(SessionId id) => $"anvil-session-{id}-home";

    public static string WorkspaceVolumeName(SessionId id) => $"anvil-session-{id}-workspace";

    public static Dictionary<string, string> Labels(SessionId id) => new()
    {
        [ManagedLabel] = "true",
        [SessionLabel] = id.ToString(),
    };

    public static Dictionary<string, IDictionary<string, bool>> SessionFilter(SessionId id) =>
        LabelFilter($"{SessionLabel}={id}");

    public static Dictionary<string, string> CheckoutLabels(SessionId id) => new()
    {
        [ManagedLabel] = "true",
        [CheckoutLabel] = id.ToString(),
    };

    public static Dictionary<string, string> MirrorLabels() => new() { [ManagedLabel] = "true" };

    public static Dictionary<string, IDictionary<string, bool>> AllSessionsFilter() => LabelFilter(SessionLabel);

    public static Dictionary<string, IDictionary<string, bool>> CheckoutFilter(SessionId id) =>
        LabelFilter($"{CheckoutLabel}={id}");

    private static Dictionary<string, IDictionary<string, bool>> LabelFilter(string label) => new()
    {
        ["label"] = new Dictionary<string, bool> { [label] = true },
    };
}

using Anvil.Runner.Sessions;

namespace Anvil.Runner.Docker;

internal static class SessionResources
{
    public static Dictionary<string, IDictionary<string, bool>> SessionFilter(SessionId id) =>
        LabelFilter($"{SessionNaming.SessionLabel}={id}");

    public static Dictionary<string, IDictionary<string, bool>> AllSessionsFilter() =>
        LabelFilter(SessionNaming.SessionLabel);

    public static Dictionary<string, IDictionary<string, bool>> CheckoutFilter(SessionId id) =>
        LabelFilter($"{SessionNaming.CheckoutLabel}={id}");

    private static Dictionary<string, IDictionary<string, bool>> LabelFilter(string label) => new()
    {
        ["label"] = new Dictionary<string, bool> { [label] = true },
    };
}

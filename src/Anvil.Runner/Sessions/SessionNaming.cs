namespace Anvil.Runner.Sessions;

public static class SessionNaming
{
    public const string ManagedLabel = "anvil.managed";
    public const string SessionLabel = "anvil.session";
    public const string CheckoutLabel = "anvil.checkout";

    public static string SessionName(SessionId id) => $"anvil-session-{id}";

    public static string CheckoutName(SessionId id) => $"anvil-checkout-{id}";

    public static string BranchName(SessionId id) => $"anvil/{id}";

    public static string HomeVolumeName(SessionId id) => $"anvil-session-{id}-home";

    public static string WorkspaceVolumeName(SessionId id) => $"anvil-session-{id}-workspace";

    public static Dictionary<string, string> Labels(SessionId id) => new()
    {
        [ManagedLabel] = "true",
        [SessionLabel] = id.ToString(),
    };

    public static Dictionary<string, string> CheckoutLabels(SessionId id) => new()
    {
        [ManagedLabel] = "true",
        [CheckoutLabel] = id.ToString(),
    };

    public static Dictionary<string, string> ManagedLabels() => new() { [ManagedLabel] = "true" };
}

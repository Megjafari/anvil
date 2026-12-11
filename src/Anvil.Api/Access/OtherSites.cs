namespace Anvil.Api.Access;

// Tailscale signs in the device, not the page, so any page open in the browser could call the API or open a terminal as
// the user. Browsers say which site a request comes from, WebSockets included, and only Anvil's own pages get through.
public static class OtherSites
{
    private const string FetchSiteHeader = "Sec-Fetch-Site";

    public static IApplicationBuilder RefuseOtherSites(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            var headers = context.Request.Headers;
            if (IsAllowed(headers[FetchSiteHeader], headers.Origin, context.Request.Host))
            {
                await next(context);
                return;
            }

            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsync("Anvil only answers its own pages.", context.RequestAborted);
        });

    // "none" is an address the user opened themselves. A browser without the header still sends Origin with everything
    // that can do harm, and a request with neither, such as from curl, does not come from a page.
    public static bool IsAllowed(string? fetchSite, string? origin, HostString host) =>
        string.IsNullOrEmpty(fetchSite)
            ? string.IsNullOrEmpty(origin) || IsSameHost(origin, host)
            : fetchSite is "same-origin" or "none";

    // The port counts: another port on the same machine is another site. The scheme does not, since HTTPS ends at Tailscale.
    private static bool IsSameHost(string origin, HostString host) =>
        Uri.TryCreate(origin, UriKind.Absolute, out var uri)
        && string.Equals(uri.Authority, host.Value, StringComparison.OrdinalIgnoreCase);
}

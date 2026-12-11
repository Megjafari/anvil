using Yarp.ReverseProxy.Forwarder;

namespace Anvil.Api.Preview;

public static class PreviewProxy
{
    private static readonly HttpTransformer Transformer = new WithoutTailscaleHeaders();

    // Everything that arrives on the preview port goes to the app in the session, never to Anvil's own API.
    public static void UseSessionPreview(this WebApplication app, int port) =>
        app.MapWhen(context => context.Connection.LocalPort == port, preview =>
        {
            preview.UseAuthentication();
            preview.UseAuthorization();
            preview.Run(ForwardAsync);
        });

    private static async Task ForwardAsync(HttpContext context)
    {
        // Pages on other sites must not reach the app with the user's Tailscale login.
        if (context.Request.Headers["Sec-Fetch-Site"] == "cross-site")
        {
            await WriteAsync(context, StatusCodes.Status403Forbidden, "The preview only answers its own pages and Anvil.");
            return;
        }

        if (context.RequestServices.GetRequiredService<SessionPreview>().Target is not { } target)
        {
            await WriteAsync(context, StatusCodes.Status404NotFound, "No preview is open. Choose a port on a running session in Anvil.");
            return;
        }

        var forwarder = context.RequestServices.GetRequiredService<IHttpForwarder>();
        var error = await forwarder.SendAsync(
            context,
            $"http://localhost:{target.Port}",
            target.Client,
            ForwarderRequestConfig.Empty,
            Transformer);

        if (error != ForwarderError.None && !context.Response.HasStarted)
        {
            await WriteAsync(
                context,
                StatusCodes.Status502BadGateway,
                $"Nothing answers on port {target.Port} in the session. Start the app there, or check that the session is running.");
        }
    }

    private static Task WriteAsync(HttpContext context, int status, string message)
    {
        context.Response.StatusCode = status;
        context.Response.ContentType = "text/plain; charset=utf-8";
        return context.Response.WriteAsync(message);
    }

    // The app in the session has no need for the user's login, name or picture, nor for Anvil's address.
    private sealed class WithoutTailscaleHeaders : HttpTransformer
    {
        public override async ValueTask TransformRequestAsync(
            HttpContext httpContext,
            HttpRequestMessage proxyRequest,
            string destinationPrefix,
            CancellationToken cancellationToken)
        {
            await base.TransformRequestAsync(httpContext, proxyRequest, destinationPrefix, cancellationToken);

            // localhost:<port>, as dev servers such as Vite only answer their own host names.
            proxyRequest.Headers.Host = null;
            var tailscale = proxyRequest.Headers
                .Select(header => header.Key)
                .Where(name => name.StartsWith("Tailscale-", StringComparison.OrdinalIgnoreCase))
                .ToList();
            foreach (var name in tailscale)
            {
                proxyRequest.Headers.Remove(name);
            }
        }
    }
}

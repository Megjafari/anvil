using Microsoft.AspNetCore.SignalR;

namespace Anvil.Api.Live;

public sealed class SessionHub : Hub<ISessionClient>
{
    public const string Path = "/api/hubs/sessions";
}

using Anvil.Api.Sessions;
using Microsoft.AspNetCore.SignalR;

namespace Anvil.Api.Live;

public sealed class SignalRSessionObserver(IHubContext<SessionHub, ISessionClient> hub) : ISessionObserver
{
    public Task SessionChangedAsync(SessionResponse session, CancellationToken cancellationToken) =>
        hub.Clients.All.SessionChanged(session);

    public Task SessionDeletedAsync(Guid sessionId, CancellationToken cancellationToken) =>
        hub.Clients.All.SessionDeleted(sessionId);
}

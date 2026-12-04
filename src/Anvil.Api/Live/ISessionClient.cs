using Anvil.Api.Sessions;

namespace Anvil.Api.Live;

public interface ISessionClient
{
    Task SessionChanged(SessionResponse session);

    Task SessionDeleted(Guid sessionId);
}

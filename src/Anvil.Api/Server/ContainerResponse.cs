namespace Anvil.Api.Server;

// A container or pod the runner keeps for a session. IsKnown is false when Anvil has no such session, which happens
// when its database was reset or a session was deleted while the runner could not be reached.
public sealed record ContainerResponse(Guid SessionId, string State, DateTimeOffset? CreatedAt, bool IsKnown);

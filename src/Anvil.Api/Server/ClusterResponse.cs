using Anvil.Api.Runner;

namespace Anvil.Api.Server;

// Null when the runner runs sessions with Docker and so has no cluster to show.
public sealed record ClusterResponse(RunnerCluster? Cluster);

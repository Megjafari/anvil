namespace Anvil.Api.Runner;

public sealed record RunnerCluster(bool HasArgoCd, IReadOnlyList<RunnerArgoCdApplication> Applications, IReadOnlyList<RunnerDeployment> Deployments);

public sealed record RunnerArgoCdApplication(string Namespace, string Name, string? Project, string? Sync, string? Health);

public sealed record RunnerDeployment(string Namespace, string Name, int Ready, int Desired, IReadOnlyList<string> Images);

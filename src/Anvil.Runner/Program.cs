using Anvil.Runner.Api;
using Anvil.Runner.Docker;
using Anvil.Runner.GitHub;
using Anvil.Runner.Kubernetes;
using Anvil.Runner.Ports;
using Anvil.Runner.Server;
using Anvil.Runner.Sessions;
using Anvil.Runner.Terminal;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOptions<RunnerApiOptions>()
    .BindConfiguration(RunnerApiOptions.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddOptions<SessionContainerOptions>()
    .BindConfiguration(SessionContainerOptions.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();

var runtime = builder.Configuration.GetSection(RunnerApiOptions.SectionName).Get<RunnerApiOptions>()?.Runtime
    ?? SessionRuntimeKind.Docker;
if (runtime == SessionRuntimeKind.Kubernetes)
{
    builder.Services.AddKubernetesSessions();
}
else
{
    builder.Services.AddDockerSessions();
}

builder.Services.AddSingleton<TerminalBridge>();
builder.Services.AddHttpClient<RegistryDigests>(http => http.Timeout = RegistryDigests.Timeout);
builder.Services.AddSingleton<AgentImageCheck>();
builder.Services.AddHttpClient<IGitHubRepositorySource, GitHubRepositorySource>(http =>
{
    http.Timeout = GitHubRepositorySource.Timeout;
    http.DefaultRequestHeaders.UserAgent.ParseAdd("anvil-runner");
});

var app = builder.Build();

app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(30) });

app.MapGet("/healthz", () => TypedResults.Ok());
app.MapGroup("/sessions")
    .AddEndpointFilter<ApiKeyEndpointFilter>()
    .MapSessionEndpoints()
    .MapRunEndpoints()
    .MapCheckpointEndpoints()
    .MapTerminalEndpoints()
    .MapPortEndpoints();
app.MapGroup("/github")
    .AddEndpointFilter<ApiKeyEndpointFilter>()
    .MapGitHubEndpoints();
app.MapGroup("/credentials")
    .AddEndpointFilter<ApiKeyEndpointFilter>()
    .MapCredentialEndpoints();
app.MapGroup("/telegram")
    .AddEndpointFilter<ApiKeyEndpointFilter>()
    .MapTelegramEndpoints();
app.MapGroup("/server")
    .AddEndpointFilter<ApiKeyEndpointFilter>()
    .MapServerEndpoints();

app.Run();

public partial class Program;

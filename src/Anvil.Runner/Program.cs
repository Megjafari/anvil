using Anvil.Runner.Api;
using Anvil.Runner.Docker;
using Anvil.Runner.Sessions;
using Anvil.Runner.Terminal;
using Docker.DotNet;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOptions<RunnerApiOptions>()
    .BindConfiguration(RunnerApiOptions.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddOptions<SessionContainerOptions>()
    .BindConfiguration(SessionContainerOptions.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddSingleton<IDockerClient>(_ => new DockerClientBuilder().Build());
builder.Services.AddSingleton<SessionContainerSpecification>();
builder.Services.AddSingleton<AgentNetwork>();
builder.Services.AddSingleton<WorkspaceCheckout>();
builder.Services.AddSingleton<SessionActivityReader>();
builder.Services.AddSingleton<ISessionRuntime, DockerSessionRuntime>();
builder.Services.AddSingleton<ITerminalAttacher, DockerTerminalAttacher>();
builder.Services.AddSingleton<TerminalBridge>();

var app = builder.Build();

app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(30) });

app.MapGet("/healthz", () => TypedResults.Ok());
app.MapGroup("/sessions")
    .AddEndpointFilter<ApiKeyEndpointFilter>()
    .MapSessionEndpoints()
    .MapTerminalEndpoints();

app.Run();

public partial class Program;
